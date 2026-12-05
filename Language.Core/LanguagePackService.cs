using Language.Core.Events;
using Language.Core.Interfaces;
using Language.Core.Models;
using System.Text;
using System.Text.Json;

namespace Language.Core;

/// <summary>
/// Loads JSON language packs from HTTP resources, files, streams, byte arrays, or JSON strings.
/// Active translations are replaced atomically, and observers are notified after every successful load.
/// </summary>
public sealed class LanguagePackService : ILanguagePackProvider, IDisposable
{
    private readonly HttpClient httpClient;
    private readonly bool ownsHttpClient;
    private readonly SemaphoreSlim loadGate = new(1, 1);
    private readonly object sync = new();
    private IReadOnlyDictionary<string, LanguageResource> resources = new Dictionary<string, LanguageResource>(StringComparer.Ordinal);
    private string currentPackName = string.Empty;
    private PackSource? source;
    private FileSystemWatcher? fileWatcher;
    private CancellationTokenSource? fileReloadCts;
    private CancellationTokenSource? autoRefreshCts;
    private bool disposed;

    /// <inheritdoc />
    public event EventHandler<LanguagePackChangedEventArgs>? PackChanged;

    /// <summary>
    /// Occurs when an automatic file-watch or timed reload fails. Direct load calls propagate their exceptions to the caller.
    /// </summary>
    public event EventHandler<LanguagePackLoadFailedEventArgs>? LoadFailed;

    /// <inheritdoc />
    public string CurrentPackName
    {
        get
        {
            lock (sync)
            {
                return currentPackName;
            }
        }
    }

    /// <summary>
    /// Initializes a new language-pack service.
    /// </summary>
    /// <param name="httpClient">An optional reusable HTTP client. When omitted, the service creates and owns one.</param>
    public LanguagePackService(HttpClient? httpClient = null)
    {
        this.httpClient = httpClient ?? new HttpClient();
        ownsHttpClient = httpClient is null;
    }

    /// <inheritdoc />
    public string GetString(string key, string? fallback = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        lock (sync)
        {
            return resources.TryGetValue(key, out LanguageResource? resource) ? resource.Value : fallback ?? key;
        }
    }

    /// <inheritdoc />
    public bool TryGetString(string key, out string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        lock (sync)
        {
            if (resources.TryGetValue(key, out LanguageResource? resource))
            {
                value = resource.Value;

                return true;
            }

            value = string.Empty;

            return false;
        }
    }

    /// <inheritdoc />
    public bool TryGetResource(string key, out LanguageResource resource)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        lock (sync)
        {
            return resources.TryGetValue(key, out resource!);
        }
    }

    /// <summary>
    /// Creates an observable translation reference for use with standard UI data binding.
    /// </summary>
    /// <param name="key">The initial case-sensitive translation key.</param>
    /// <param name="fallback">The value returned when the key is missing.</param>
    /// <returns>A disposable object whose <see cref="LocalizedText.Value"/> follows pack and key changes.</returns>
    public LocalizedText CreateText(string key, string? fallback = null) => new(this, key, fallback);

    /// <summary>
    /// Loads a JSON language pack from an absolute HTTP or HTTPS URI.
    /// </summary>
    /// <param name="uri">The location of the JSON document.</param>
    /// <param name="packName">An optional display name. The URI is used when omitted.</param>
    /// <param name="cancellationToken">A token used to cancel the request and document read.</param>
    public async Task LoadFromUriAsync(Uri uri, string? packName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uri);

        if (!uri.IsAbsoluteUri || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Only absolute HTTP and HTTPS URIs are supported.", nameof(uri));

        ThrowIfDisposed();

        await loadGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await using Stream stream = await httpClient.GetStreamAsync(uri, cancellationToken).ConfigureAwait(false);
            Dictionary<string, LanguageResource> loaded = await ParseAsync(stream, cancellationToken).ConfigureAwait(false);

            ApplyPack(loaded, packName ?? uri.ToString(), new PackSource(uri, null, null, null, false));
            ReplaceFileWatcher(null);
        }
        finally
        {
            loadGate.Release();
        }
    }

    /// <summary>
    /// Loads a JSON language pack from a local file.
    /// The file is watched for changes by default and is reloaded automatically after it has been written.
    /// </summary>
    /// <param name="path">The path to the JSON file.</param>
    /// <param name="watchForChanges">Whether to watch the file and reload it when its contents change.</param>
    /// <param name="cancellationToken">A token used to cancel the file read.</param>
    public async Task LoadFromFileAsync(string path, bool watchForChanges = true, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string fullPath = Path.GetFullPath(path);

        ThrowIfDisposed();

        await loadGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await using var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 81920,
                options: FileOptions.Asynchronous | FileOptions.SequentialScan);

            Dictionary<string, LanguageResource> loaded = await ParseAsync(stream, cancellationToken).ConfigureAwait(false);
            FileSystemWatcher? watcher = watchForChanges ? CreateFileWatcher(fullPath) : null;

            ApplyPack(loaded, Path.GetFileNameWithoutExtension(fullPath),
                new PackSource(null, fullPath, null, Path.GetFileNameWithoutExtension(fullPath), watchForChanges));
            ReplaceFileWatcher(watcher);
        }
        finally
        {
            loadGate.Release();
        }
    }

    /// <summary>
    /// Loads a JSON language pack from a readable stream.
    /// The stream is copied into memory so <see cref="ReloadAsync"/> can replay the original document.
    /// </summary>
    /// <param name="stream">The stream containing a JSON object.</param>
    /// <param name="packName">An optional display name for the pack.</param>
    /// <param name="leaveOpen">Whether the input stream should remain open after loading.</param>
    /// <param name="cancellationToken">A token used to cancel the copy and parse operations.</param>
    public async Task LoadFromStreamAsync(Stream stream, string? packName = null, bool leaveOpen = true, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (!stream.CanRead) throw new ArgumentException("The stream must be readable.", nameof(stream));

        try
        {
            using MemoryStream buffer = new();

            await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            await LoadFromBytesAsync(buffer.ToArray(), packName, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (!leaveOpen) await stream.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Loads a JSON language pack from a UTF-8 byte sequence.
    /// A copy is retained as the reload source.
    /// </summary>
    /// <param name="json">The UTF-8 encoded JSON document.</param>
    /// <param name="packName">An optional display name for the pack.</param>
    /// <param name="cancellationToken">A token used to cancel parsing.</param>
    /// <returns>A value task that completes when the in-memory pack is activated.</returns>
    public async ValueTask LoadFromBytesAsync(ReadOnlyMemory<byte> json, string? packName = null, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        byte[] copy = json.ToArray();

        await loadGate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            Dictionary<string, LanguageResource> loaded = Parse(copy);
            string name = packName ?? "Memory";

            ApplyPack(loaded, name, new PackSource(null, null, copy, name, false));
            ReplaceFileWatcher(null);
        }
        finally
        {
            loadGate.Release();
        }
    }

    /// <summary>
    /// Loads a language pack from a JSON string.
    /// </summary>
    /// <param name="json">The JSON object containing the translations.</param>
    /// <param name="packName">An optional display name for the pack.</param>
    /// <param name="cancellationToken">A token used to cancel parsing.</param>
    /// <returns>A value task that completes when the in-memory pack is activated.</returns>
    public ValueTask LoadFromJsonAsync(string json, string? packName = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(json);

        return LoadFromBytesAsync(Encoding.UTF8.GetBytes(json), packName, cancellationToken);
    }

    /// <summary>
    /// Reloads the last successfully loaded source. A URI is requested again, a file is read again,
    /// and in-memory sources are replayed from the retained byte array.
    /// </summary>
    /// <param name="cancellationToken">A token used to cancel the reload.</param>
    /// <returns>A value task representing the reload operation.</returns>
    public ValueTask ReloadAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        PackSource source;

        lock (sync)
        {
            source = this.source ?? throw new InvalidOperationException("No language pack has been loaded yet.");
        }

        if (source.Uri is not null)
            return new ValueTask(LoadFromUriAsync(source.Uri, source.PackName, cancellationToken));

        if (source.FilePath is not null)
            return new ValueTask(LoadFromFileAsync(source.FilePath, source.WatchFileChanges, cancellationToken));

        if (source.Bytes is not null)
            return LoadFromBytesAsync(source.Bytes, source.PackName, cancellationToken);

        throw new InvalidOperationException("The previous language-pack source is unavailable.");
    }

    /// <summary>
    /// Starts periodically reloading the active source. This is useful for remote JSON resources that may change.
    /// Starting a new timer replaces the previous timer.
    /// </summary>
    /// <param name="interval">The interval between reload attempts. Must be greater than zero.</param>
    /// <returns>A handle that stops the periodic reload when disposed.</returns>
    public IDisposable StartAutoRefresh(TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(interval), "The interval must be greater than zero.");

        ThrowIfDisposed();

        CancellationTokenSource cts = new();
        CancellationTokenSource? previous;

        lock (sync)
        {
            previous = autoRefreshCts;
            autoRefreshCts = cts;
        }

        previous?.Cancel();
        previous?.Dispose();

        _ = RunAutoRefreshAsync(interval, cts);

        return new RefreshHandle(() => StopAutoRefresh(cts));
    }

    /// <summary>
    /// Releases the HTTP client when owned by this service and stops background reload activity.
    /// </summary>
    public void Dispose()
    {
        if (disposed) return;

        disposed = true;

        ReplaceFileWatcher(null);

        lock (sync)
        {
            fileReloadCts?.Cancel();
            fileReloadCts?.Dispose();

            fileReloadCts = null;

            autoRefreshCts?.Cancel();
            autoRefreshCts?.Dispose();

            autoRefreshCts = null;
        }

        if (ownsHttpClient) httpClient.Dispose();

        GC.SuppressFinalize(this);
    }

    private static readonly JsonDocumentOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip
    };

    private static async Task<Dictionary<string, LanguageResource>> ParseAsync(Stream stream, CancellationToken cancellationToken)
    {
        using JsonDocument document = await JsonDocument.ParseAsync(stream, JsonOptions, cancellationToken).ConfigureAwait(false);

        return ParseDocument(document.RootElement);
    }

    private static Dictionary<string, LanguageResource> Parse(ReadOnlyMemory<byte> json)
    {
        using JsonDocument document = JsonDocument.Parse(json, JsonOptions);

        return ParseDocument(document.RootElement);
    }

    private static Dictionary<string, LanguageResource> ParseDocument(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException("A language pack must have a JSON object at its root.");

        Dictionary<string, LanguageResource> result = new(StringComparer.Ordinal);

        if (root.TryGetProperty("resources", out JsonElement resourceRoot))
        {
            if (resourceRoot.ValueKind != JsonValueKind.Object) throw new JsonException("The 'resources' member must be a JSON object.");

            FlattenResources(resourceRoot, string.Empty, result);
        }
        else
        {
            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (property.Name is "$schema" or "language" or "$language" or "$displayName" or "metadata") continue;

                AddResource(property.Value, property.Name, result);
            }
        }

        return result;
    }

    private static void FlattenResources(JsonElement element, string prefix, IDictionary<string, LanguageResource> resources)
    {
        foreach (JsonProperty property in element.EnumerateObject())
        {
            string key = string.IsNullOrEmpty(prefix) ? property.Name : $"{prefix}.{property.Name}";

            AddResource(property.Value, key, resources);
        }
    }

    private static void AddResource(JsonElement value, string key, IDictionary<string, LanguageResource> resources)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                if (value.TryGetProperty("value", out JsonElement textValue))
                {
                    if (textValue.ValueKind is not (JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False))
                        throw new JsonException($"Resource '{key}' must have a scalar 'value'.");

                    string text = textValue.ValueKind == JsonValueKind.String ? textValue.GetString() ?? string.Empty : textValue.GetRawText();
                    string? targetType = null;
                    string? targetProperty = null;

                    if (value.TryGetProperty("target", out JsonElement target))
                    {
                        if (target.ValueKind != JsonValueKind.Object) throw new JsonException($"Resource '{key}' has an invalid 'target' declaration.");
                        if (target.TryGetProperty("type", out JsonElement typeElement)) targetType = typeElement.GetString();
                        if (target.TryGetProperty("property", out JsonElement propertyElement)) targetProperty = propertyElement.GetString();
                    }
                    else
                    {
                        if (value.TryGetProperty("targetType", out JsonElement typeElement)) targetType = typeElement.GetString();
                        if (value.TryGetProperty("targetProperty", out JsonElement propertyElement)) targetProperty = propertyElement.GetString();
                    }

                    try
                    {
                        resources[key] = new LanguageResource(text, targetType, targetProperty);
                    }
                    catch (ArgumentException exception)
                    {
                        throw new JsonException($"Resource '{key}' has invalid target metadata.", exception);
                    }
                }
                else
                {
                    FlattenResources(value, key, resources);
                }

                break;
            case JsonValueKind.String:
                resources[key] = new LanguageResource(value.GetString() ?? string.Empty);
                break;
            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
            case JsonValueKind.Array:
                resources[key] = new LanguageResource(value.GetRawText());
                break;
            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                break;
        }
    }

    private void ApplyPack(Dictionary<string, LanguageResource> resources, string packName, PackSource source)
    {
        lock (sync)
        {
            ThrowIfDisposed();

            this.resources = resources;
            currentPackName = packName;
            this.source = source;
        }

        PackChanged?.Invoke(this, new LanguagePackChangedEventArgs(packName, resources.Count));
    }

    private FileSystemWatcher? CreateFileWatcher(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        string fileName = Path.GetFileName(path);

        if (string.IsNullOrEmpty(directory)) return null;

        try
        {
            FileSystemWatcher watcher = new(directory, fileName)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                IncludeSubdirectories = false,
                EnableRaisingEvents = false
            };

            watcher.Changed += OnWatchedFileChanged;
            watcher.Created += OnWatchedFileChanged;
            watcher.Renamed += OnWatchedFileRenamed;

            return watcher;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            LoadFailed?.Invoke(this, new LanguagePackLoadFailedEventArgs(exception));

            return null;
        }
    }

    private void ReplaceFileWatcher(FileSystemWatcher? watcher)
    {
        FileSystemWatcher? previous = Interlocked.Exchange(ref fileWatcher, watcher);

        if (previous is not null)
        {
            previous.EnableRaisingEvents = false;

            previous.Changed -= OnWatchedFileChanged;
            previous.Created -= OnWatchedFileChanged;
            previous.Renamed -= OnWatchedFileRenamed;

            previous.Dispose();
        }

        if (watcher is not null) watcher.EnableRaisingEvents = true;
    }

    private void OnWatchedFileChanged(object sender, FileSystemEventArgs args) => ScheduleFileReload();

    private void OnWatchedFileRenamed(object sender, RenamedEventArgs args) => ScheduleFileReload();

    private void ScheduleFileReload()
    {
        CancellationTokenSource next = new();
        CancellationTokenSource? previous = Interlocked.Exchange(ref fileReloadCts, next);

        previous?.Cancel();
        previous?.Dispose();

        _ = ReloadAfterFileChangeAsync(next);
    }

    private async Task ReloadAfterFileChangeAsync(CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), cts.Token).ConfigureAwait(false);
            await ReloadAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            LoadFailed?.Invoke(this, new LanguagePackLoadFailedEventArgs(exception));
        }
        finally
        {
            Interlocked.CompareExchange(ref fileReloadCts, null, cts);
            cts.Dispose();
        }
    }

    private async Task RunAutoRefreshAsync(TimeSpan interval, CancellationTokenSource cts)
    {
        try
        {
            using PeriodicTimer timer = new(interval);

            while (await timer.WaitForNextTickAsync(cts.Token).ConfigureAwait(false))
            {
                try
                {
                    await ReloadAsync(cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    LoadFailed?.Invoke(this, new LanguagePackLoadFailedEventArgs(exception));
                }
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
    }

    private void StopAutoRefresh(CancellationTokenSource cts)
    {
        lock (sync)
        {
            if (ReferenceEquals(autoRefreshCts, cts)) autoRefreshCts = null;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        cts.Dispose();
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(disposed, this);

    private sealed class RefreshHandle(Action stop) : IDisposable
    {
        private Action? stopAction = stop;

        public void Dispose() => Interlocked.Exchange(ref stopAction, null)?.Invoke();
    }
}
