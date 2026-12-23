using System.Text.RegularExpressions;

using CharacterCreatorApp.Domain.DomainModels.Classes;

namespace CharacterCreatorApp.SeedDataGenerator;

/// <summary>
/// Reads the languages a class or subclass feature gives from its text, since 5etools records them
/// nowhere else: "You know Druidic", "one other language of your choice", "speak, read, and write
/// Sylvan", and a 2014 ranger's later favored enemies, each with "an associated language".
/// ClassSeedDataTests pins what every class and subclass gives.
/// </summary>
internal static partial class ClassLanguageParser
{
    // The languages only a class teaches, as Languages.json names them
    private static readonly string[] ClassLanguages = ["Druidic", "Thieves' Cant"];

    private static readonly string[] Numbers = ["one", "two", "three"];

    /// <returns>What the feature gives from this level, or null when its text gives no language.</returns>
    public static ClassLanguageGrant? Parse(int level, string featureText)
    {
        // A Cavalier's or Samurai's language in place of its skill is the skill's grant's
        // (SubclassProficiencyParser, SubclassProficiencyGrant.LanguagesInstead)
        featureText = Alternative().Replace(featureText, string.Empty);

        var named = ClassLanguages
            .Where(l => featureText.Contains($"you know {l}", StringComparison.OrdinalIgnoreCase)
                || featureText.Contains($"you learn {l}", StringComparison.OrdinalIgnoreCase)
                || featureText.Contains($"you learned {l}", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var spoken = SpokenLanguage().Match(featureText);
        var isReplacedWhenKnown = spoken.Groups["known"].Success;

        // "Draconic or one other language of your choice" is a pick of any language, which the
        // count below takes from the same words
        if (spoken.Success && (isReplacedWhenKnown || !spoken.Groups["or"].Success))
        {
            named.Add(spoken.Groups["name"].Value);
            featureText = featureText.Replace(spoken.Value, string.Empty, StringComparison.Ordinal);
        }

        var choices = LanguagePicks().Matches(featureText)
            .Sum(m => m.Groups["count"] is { Success: true } count ? Array.IndexOf(Numbers, count.Value.ToLowerInvariant()) + 1 : 1);

        return named.Count == 0 && choices == 0
            ? null
            : new ClassLanguageGrant { Level = level, Languages = named, ChoiceCount = choices, ReplacedWhenKnown = isReplacedWhenKnown };
    }

    // The sentence ends at "associated language" only where the pick is made: the level 1 feature
    // also says when the later ones come ("an associated language, at 6th and 14th level")
    [GeneratedRegex(@"\b(?:(?<count>one|two|three)(?: other)? languages? (?:of your choice|from the language tables)\b|an associated language\.)", RegexOptions.IgnoreCase)]
    private static partial Regex LanguagePicks();

    [GeneratedRegex(@"\bspeak, read, and write (?<name>[A-Z]\w+)(?<or> or one other language of your choice(?<known> if you already know \k<name>)?)?")]
    private static partial Regex SpokenLanguage();

    [GeneratedRegex(@"\bAlternatively, you learn [^.]+\.")]
    private static partial Regex Alternative();
}
