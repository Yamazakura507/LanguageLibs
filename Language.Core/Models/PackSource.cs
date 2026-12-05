namespace Language.Core.Models
{
    internal sealed record PackSource(Uri? Uri, string? FilePath, byte[]? Bytes, string? PackName, bool WatchFileChanges);
}
