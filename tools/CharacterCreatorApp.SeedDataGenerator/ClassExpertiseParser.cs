using System.Text.RegularExpressions;

using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.SeedDataGenerator;

/// <summary>
/// Reads the expertise a class feature lets the player pick from its text, since 5etools records
/// it nowhere else: "choose two of your skill proficiencies. Your proficiency bonus is doubled",
/// "You gain Expertise in two of your skill proficiencies", or a 2024 wizard's one "of the following
/// skills". ClassSeedDataTests pins what every class gives.
/// </summary>
internal static partial class ClassExpertiseParser
{
    // As Proficiencies.json names them
    private const string ThievesTools = "thieves-tools";

    /// <returns>What the feature gives from this level, or null when its text gives no expertise.</returns>
    public static ClassExpertiseGrant? Parse(int level, string featureText)
    {
        // The first pick is the feature's own: the one at a lower level also says what the later one gives
        var pick = ExpertisePick().Match(featureText);

        if (!pick.Success || !GivesExpertise().IsMatch(featureText))
        {
            return null;
        }

        var options = Skill.All
            .Where(s => !pick.Groups["skills"].Success || pick.Groups["skills"].Value.Contains(s.Name, StringComparison.OrdinalIgnoreCase))
            .Select(s => s.Id)
            .ToList();

        if (featureText.Contains("thieves' tools", StringComparison.OrdinalIgnoreCase))
        {
            options.Add(ThievesTools);
        }

        return new ClassExpertiseGrant
        {
            Level = level,
            Count = pick.Groups["count"].Value.Equals("one", StringComparison.OrdinalIgnoreCase) ? 1 : 2,
            Options = options,
        };
    }

    // "choose another two skill proficiencies", "choose two more of your proficiencies (in skills...",
    // "You gain Expertise in two of your skill proficiencies", "Choose one of the following skills in
    // which you have proficiency: Arcana, ... or Religion."
    [GeneratedRegex(
        @"\b(?:choose|you gain expertise in) (?:another )?(?<count>one|two)(?: more)? (?:(?:of your )?(?:skill )?proficiencies\b|of the following skills in which you have proficiency: (?<skills>[^.]+)\.)",
        RegexOptions.IgnoreCase)]
    private static partial Regex ExpertisePick();

    [GeneratedRegex(@"\bexpertise\b|\bproficiency bonus is doubled\b", RegexOptions.IgnoreCase)]
    private static partial Regex GivesExpertise();
}
