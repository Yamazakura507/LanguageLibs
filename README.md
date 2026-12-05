# LanguageLibs

.NET 10 libraries for creating, editing, loading and applying JSON language packs at runtime.

## Projects

| Project | Purpose | Dependencies |
|---|---|---|
| **Language.Core** | JSON loading, key lookup, metadata, notifications and observable translation references | .NET 10 |
| **Language.Maui** | MAUI attached-property bindings that resolve the target control and bindable property from each resource | Language.Core + MAUI |
| **Language.PackEditor** | Optional language-pack creation, editing, validation and serialization | .NET 10 |

The editor is a separate project. Applications that only consume packs do not need to reference `Language.PackEditor`.

All three projects are included in `BaseLibsForClients.slnx`. The independent MAUI sample is located at `TestProjects/TestLanguageMaui` and references all three libraries.

## JSON format (v1)

A language pack has optional language metadata and a `resources` object. Each resource contains a `value` and may declare the MAUI target type and target property.

```json
{
  "$schema": "language-pack/v1",
  "language": {
    "code": "en-US",
    "name": "English"
  },
  "resources": {
    "Home.Title": {
      "value": "Welcome",
      "target": {
        "type": "Label",
        "property": "Text"
      }
    },
    "Inputs.NamePlaceholder": {
      "value": "Enter your name",
      "target": {
        "type": "Entry",
        "property": "Placeholder"
      }
    },
    "Inputs.DefaultText": {
      "value": "Initial value",
      "target": {
        "type": "Entry",
        "property": "Text"
      }
    }
  }
}
```

The same control type can have multiple resources with different targets. For example, `Entry.Placeholder` and `Entry.Text` are distinct declarations. A resource's target metadata belongs to the resource, not to the control type as a whole.

Resource keys are case-sensitive. They can be dotted names such as `Home.Title`; in v1, the `resources` object uses these keys directly.

### Legacy format

The previous nested string format remains supported by `Language.Core`:

```json
{
  "Home": {
    "Title": "Welcome",
    "Description": "Legacy nested JSON"
  }
}
```

Legacy entries do not contain target metadata. A MAUI consumer of such an entry must set `LanguageBinding.TargetProperty` explicitly. The MAUI binding no longer guesses a default property from the control type.

## Language.Core

### Load a pack from any supported source

```csharp
using Language.Core;

var languages = new LanguagePackService();

// HTTP or HTTPS:
await languages.LoadFromUriAsync(
    new Uri("https://example.com/i18n/en.json"),
    packName: "English");

// Local file (watched for changes by default):
await languages.LoadFromFileAsync("Languages/en.json");

// Existing stream:
await using Stream stream = File.OpenRead("Languages/en.json");
await languages.LoadFromStreamAsync(stream, packName: "English");

// UTF-8 bytes or a JSON string:
await languages.LoadFromBytesAsync(jsonBytes, packName: "English");
await languages.LoadFromJsonAsync(jsonText, packName: "English");
```

Query translated values and metadata:

```csharp
string title = languages.GetString("Home.Title");

if (languages.TryGetResource("Inputs.NamePlaceholder", out var resource))
{
    string value = resource.Value;              // "Enter your name"
    string? type = resource.TargetType;         // "Entry"
    string? property = resource.TargetProperty; // "Placeholder"
}
```

A successful load replaces the active resource dictionary atomically and raises `PackChanged`. Failed loads leave the previous pack active.

`LoadFromBytesAsync`, `LoadFromJsonAsync` and `ReloadAsync` return `ValueTask`. In-memory JSON is parsed directly from bytes without wrapping it in an asynchronous `MemoryStream` read, allowing the common uncontended path to complete synchronously without allocating a `Task`. `ReloadAsync` also forwards this value task for retained in-memory sources. The other asynchronous APIs retain `Task` because they perform general stream, file or HTTP I/O, where the operation is expected to suspend; wrapping those tasks in `ValueTask` would not remove the underlying task allocation.

### Reloading

- `ReloadAsync()` reloads the last successful source.
- `LoadFromFileAsync` watches the file by default and reloads after writes. Pass `watchForChanges: false` to disable the watcher.
- `StartAutoRefresh(TimeSpan)` enables periodic reloads, suitable for remote sources. Dispose the returned handle to stop it.
- Streams and byte arrays are snapshots retained by the service. Call their load methods again to supply changed bytes; `ReloadAsync` replays the retained snapshot.
- Subscribe to `LoadFailed` to observe errors from automatic reloads. Direct load methods propagate exceptions to their caller.

### Observable translation reference

`LocalizedText` exposes an observable `Value` and a settable `Key`. It raises `PropertyChanged` when either the key or active pack changes:

```csharp
using Language.Core.Models;

using LocalizedText heading = languages.CreateText("Home.Title");
heading.PropertyChanged += (_, args) =>
{
    if (args.PropertyName == nameof(LocalizedText.Value))
        Console.WriteLine(heading.Value);
};

heading.Key = "Home.Description";
```

Dispose the reference when it is no longer needed.

## Language.Maui

Set the default provider once before creating pages:

```csharp
using Language.Maui;

LanguageBinding.DefaultService = languages;
```

Bind a key directly in XAML:

```xml
<ContentPage
    xmlns="http://schemas.microsoft.com/dotnet/2021/maui"
    xmlns:language="clr-namespace:Language.Maui;assembly=Language.Maui">

    <VerticalStackLayout>
        <Label language:LanguageBinding.Key="Home.Title" />
        <Entry language:LanguageBinding.Key="Inputs.NamePlaceholder" />
        <Entry language:LanguageBinding.Key="Inputs.DefaultText" />
    </VerticalStackLayout>
</ContentPage>
```

The package supplies these mappings:

- `Home.Title` → `Label.Text`
- `Inputs.NamePlaceholder` → `Entry.Placeholder`
- `Inputs.DefaultText` → `Entry.Text`

This is intentional: the control type alone does not determine which text property should be updated.

### Explicit target override

An explicit target property takes precedence over metadata:

```xml
<Entry
    language:LanguageBinding.Key="Legacy.InputPlaceholder"
    language:LanguageBinding.TargetProperty="{x:Static Entry.PlaceholderProperty}" />
```

The explicit target is useful for legacy resources without metadata or for reusing a translation in a different UI context.

### Runtime key changes

```csharp
LanguageBinding.SetKey(titleLabel, "Home.Description");
```

When a new pack is loaded, all subscribed controls resolve their current key again. Updates are dispatched to the MAUI UI thread. Metadata resolution checks that the declared target type is in the control's inheritance chain, resolves the named public static MAUI bindable property, and requires a string property. Invalid or incompatible target declarations are ignored and written to the debug output.

## Language.PackEditor (optional)

This project is deliberately separate from `Language.Core` and `Language.Maui`. It is only required by applications that create or modify language packs.

### Create a new pack

```csharp
using Language.PackEditor.Services;

var builder = new LanguagePackBuilder("en-US", "English")
    .SetResource("Home.Title", "Welcome", "Label", "Text")
    .SetResource("Inputs.NamePlaceholder", "Enter your name", "Entry", "Placeholder")
    .SetResource("Inputs.DefaultText", "Initial value", "Entry", "Text");

var validation = LanguagePackValidator.Validate(builder.Build());
if (!validation.IsValid)
    throw new InvalidOperationException(string.Join(Environment.NewLine, validation.Issues));

string json = builder.ToJson();
await builder.SaveAsync("Languages/en.json");
```

### Edit an existing pack

```csharp
var editor = LanguagePackEditor.FromJson(existingJson);

editor.SetResource("Home.Title", "Hello", "Label", "Text");
editor.RenameResource("Home.Title", "Home.Heading");
editor.RemoveResource("Unused.Key");

var validation = editor.Validate();
if (validation.IsValid)
    await editor.SaveAsync("Languages/en.json");
```

The editor reads modern v1 documents as well as legacy nested string dictionaries. Saving emits the modern v1 format.

## TestLanguageMaui

Run `TestLanguageMaui` from `BaseLibsForClients.slnx`. This is a standalone MAUI app that does not reference the unrelated theme libraries.

The main page demonstrates:

1. Loading the packaged `en.json` and `ru.json` assets through `Stream`.
2. Switching languages while the page remains open.
3. Changing the key on an existing `Label`.
4. Applying separate `Entry.Placeholder` and `Entry.Text` resource targets.
5. Editing a pack with `LanguagePackEditor` and validating it.
6. Creating a pack with `LanguagePackBuilder` and loading it immediately.

The project targets Android and Windows, matching the current target frameworks of `Language.Maui`.

## Build

From the `BaseLibsForClients` solution directory, build the standalone sample for Windows or Android:

```powershell
dotnet build .\TestProjects\TestLanguageMaui\TestLanguageMaui.csproj -f net10.0-windows10.0.19041.0
dotnet build .\TestProjects\TestLanguageMaui\TestLanguageMaui.csproj -f net10.0-android
```

The platform-independent projects can be built directly:

```powershell
dotnet build ..\..\LanguageLibs\Language.Core\Language.Core.csproj
dotnet build ..\..\LanguageLibs\Language.PackEditor\Language.PackEditor.csproj
```

`Language.Core` and `Language.PackEditor` target plain `net10.0`. `Language.Maui` and `TestLanguageMaui` target Android and Windows.
