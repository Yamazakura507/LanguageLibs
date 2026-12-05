# LanguageLibs

.NET 10 libraries for loading JSON language packs and applying translations to application UI at runtime.

## Projects

- **Language.Core** — platform-independent loading, JSON parsing, key lookup, reload support, change notifications and observable translation references.
- **Language.Maui** — attached properties that bind a translation key directly to a MAUI control's text-related bindable property.

Both projects are included in `BaseLibsForClients.slnx`. The `TestMauiApp` project references `Language.Maui` and contains sample English and Russian packs under `Resources/Raw/Languages`.

## JSON format

Nested JSON objects are flattened into case-sensitive dotted keys. String values are returned as-is; numbers, booleans and arrays are represented by their JSON text. Null values are ignored.

```json
{
  "Home": {
    "Title": "Language packs demo",
    "Welcome": "Welcome!"
  },
  "Actions": {
    "Save": "Save"
  }
}
```

The keys are `Home.Title`, `Home.Welcome` and `Actions.Save`.

## Language.Core

### Create and load a pack

```csharp
using Language.Core;

var languages = new LanguagePackService();

// HTTP or HTTPS resource:
await languages.LoadFromUriAsync(
    new Uri("https://example.com/i18n/en.json"),
    packName: "English");

// Local file. File changes are watched and reloaded automatically by default:
await languages.LoadFromFileAsync("Languages/en.json");

// Existing stream. The stream remains open by default:
await using Stream stream = File.OpenRead("Languages/en.json");
await languages.LoadFromStreamAsync(stream, packName: "English");

// UTF-8 bytes or a JSON string:
await languages.LoadFromBytesAsync(jsonBytes, packName: "English");
await languages.LoadFromJsonAsync(jsonText, packName: "English");

string title = languages.GetString("Home.Title");
bool exists = languages.TryGetString("Home.Welcome", out string welcome);
```

The provider keeps the active pack in memory. A successful load replaces the complete dictionary atomically and raises `PackChanged`. Failed loads leave the previous pack active.

### Reload and refresh

- `ReloadAsync()` reads the last source again. URI and file sources are requested/read again; stream and byte sources are replayed from the copy retained during the original load.
- A file loaded through `LoadFromFileAsync` is watched by default. Set `watchForChanges: false` to disable the watcher.
- Use `StartAutoRefresh(TimeSpan)` for a remote source that must be checked periodically. Dispose the returned handle to stop refreshing.
- Stream and byte-array inputs are snapshots. To apply changed contents, call the corresponding load method again, or call `ReloadAsync` to reapply the retained snapshot.

Listen to `LoadFailed` to observe exceptions raised by automatic file-watch or timer reloads. Direct load methods propagate failures to their caller.

### Observable translation reference

A `LocalizedText` exposes a bindable `Value` and a settable `Key`. It raises `PropertyChanged` when the pack or key changes:

```csharp
using Language.Core;

using LocalizedText heading = languages.CreateText("Home.Title");
heading.PropertyChanged += (_, args) =>
{
    if (args.PropertyName == nameof(LocalizedText.Value))
        Console.WriteLine(heading.Value);
};

heading.Key = "Home.Welcome";
```

In a UI, bind a text property to `LocalizedText.Value` using the framework's normal `INotifyPropertyChanged` binding support. Dispose the reference when it is no longer needed.

## Language.Maui

Set the default provider once before creating pages:

```csharp
using Language.Core;
using Language.Maui;

var languageService = new LanguagePackService();
LanguageBinding.DefaultService = languageService;
```

Then use attached properties in XAML:

```xml
<ContentPage
    xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
    xmlns:language="clr-namespace:Language.Maui;assembly=Language.Maui">

    <VerticalStackLayout>
        <Label language:LanguageBinding.Key="Home.Title" />
        <Button language:LanguageBinding.Key="Actions.Save" />
        <Entry
            language:LanguageBinding.Key="Inputs.Name"
            language:LanguageBinding.TargetProperty="{x:Static Entry.PlaceholderProperty}" />
    </VerticalStackLayout>
</ContentPage>
```

By default, the library resolves the target property for `Label.Text`, `Button.Text`, `Entry.Placeholder`, `Editor.Placeholder`, `SearchBar.Placeholder`, `Picker.Title`, `ToolbarItem.Text`, `MenuItem.Text`, `Page.Title` and `Span.Text`. For another control or property, set `LanguageBinding.TargetProperty` to the required `BindableProperty`.

The key can also be changed at runtime:

```csharp
LanguageBinding.SetKey(titleLabel, "Home.Welcome");
```

Every subscribed control is updated when the active provider raises `PackChanged`. Updates triggered away from the UI thread are dispatched to the MAUI UI thread. You can override the default provider for a particular control with `LanguageBinding.Service`.

## TestMauiApp demonstration

Run `TestMauiApp` from `BaseLibsForClients.slnx`. Its main page demonstrates:

1. Loading the packaged `en.json` asset through `FileSystem.OpenAppPackageFileAsync` and a `Stream`.
2. Switching between English and Russian packs while the page remains open.
3. Changing the key on an existing `Label` without recreating it.
4. Replacing the JSON document at runtime and observing all subscribed controls update.
5. Restoring the original packaged resource.

## Behavior and constraints

- Keys are case-sensitive and use dots to separate nested JSON object names.
- Missing keys return the supplied fallback, or the key itself when no fallback is supplied.
- A pack is activated only after its complete JSON document has been read and parsed successfully.
- The provider does not implement plural rules, interpolation, culture negotiation, or fallback chains between multiple packs. These can be layered on top of the provider if an application needs them.
- Remote sources are not polled automatically unless `StartAutoRefresh` is enabled.
- `LanguagePackService` owns and disposes its internally created `HttpClient`; an injected client remains owned by the caller.

## Build

From the repository solution directory:

```powershell
dotnet build .\BaseLibsForClients.slnx
```

The core project targets `net10.0`. The MAUI adapter targets Android and Windows on Windows build hosts.
