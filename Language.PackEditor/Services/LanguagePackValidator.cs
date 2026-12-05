using Language.PackEditor.Models;

namespace Language.PackEditor.Services;

/// <summary>
/// Validates language-pack metadata, resource keys, values and optional UI target declarations.
/// </summary>
public static class LanguagePackValidator
{
    /// <summary>
    /// Validates a language-pack document without modifying it.
    /// </summary>
    /// <param name="document">The document to validate.</param>
    /// <returns>A result containing every validation issue.</returns>
    public static LanguagePackValidationResult Validate(LanguagePackDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        List<LanguagePackValidationIssue> issues = new();

        if (string.IsNullOrWhiteSpace(document.Language.Code)) issues.Add(new("LANG001", "Language code must not be empty."));
        if (string.IsNullOrWhiteSpace(document.Language.Name)) issues.Add(new("LANG002", "Language display name must not be empty."));
        if (!string.Equals(document.Schema, LanguagePackDocument.CurrentSchema, StringComparison.Ordinal))
            issues.Add(new("LANG003", $"Unsupported schema '{document.Schema}'."));
        if (document.Resources.Count == 0) issues.Add(new("RES001", "The language pack contains no resources."));

        foreach ((string key, LanguagePackResourceDefinition resource) in document.Resources)
        {
            if (string.IsNullOrWhiteSpace(key)) issues.Add(new("RES002", "Resource key must not be empty."));
            if (resource is null)
            {
                issues.Add(new("RES003", "Resource definition must not be null.", key));

                continue;
            }
            if (resource.Value is null) issues.Add(new("RES004", "Resource value must not be null.", key));

            if (resource.Target is not null)
            {
                if (string.IsNullOrWhiteSpace(resource.Target.Type)) issues.Add(new("TGT001", "Target type must not be empty.", key));
                if (string.IsNullOrWhiteSpace(resource.Target.Property)) issues.Add(new("TGT002", "Target property must not be empty.", key));
            }
        }

        return new LanguagePackValidationResult(issues);
    }
}
