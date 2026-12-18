using System.Text.RegularExpressions;

using CharacterCreatorApp.Domain.DomainModels.Classes;

namespace CharacterCreatorApp.SeedDataGenerator;

/// <summary>
/// Reads the languages a class feature gives from its text, since 5etools records them nowhere
/// else: "You know Druidic", "one other language of your choice", and a 2014 ranger's later
/// favored enemies, each with "an associated language". ClassSeedDataTests pins what every class gives.
/// </summary>
internal static partial class ClassLanguageParser
{
    // The languages only a class teaches, as Languages.json names them
    private static readonly string[] ClassLanguages = ["Druidic", "Thieves' Cant"];

    private static readonly string[] Numbers = ["one", "two", "three"];

    /// <returns>What the feature gives from this level, or null when its text gives no language.</returns>
    public static ClassLanguageGrant? Parse(int level, string featureText)
    {
        var named = ClassLanguages
            .Where(l => featureText.Contains($"you know {l}", StringComparison.OrdinalIgnoreCase)
                || featureText.Contains($"you learned {l}", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var choices = LanguagePicks().Matches(featureText)
            .Sum(m => m.Groups["count"] is { Success: true } count ? Array.IndexOf(Numbers, count.Value.ToLowerInvariant()) + 1 : 1);

        return named.Count == 0 && choices == 0 ? null : new ClassLanguageGrant { Level = level, Languages = named, ChoiceCount = choices };
    }

    // The sentence ends at "associated language" only where the pick is made: the level 1 feature
    // also says when the later ones come ("an associated language, at 6th and 14th level")
    [GeneratedRegex(@"\b(?:(?<count>one|two|three)(?: other)? languages? of your choice\b|an associated language\.)", RegexOptions.IgnoreCase)]
    private static partial Regex LanguagePicks();
}
