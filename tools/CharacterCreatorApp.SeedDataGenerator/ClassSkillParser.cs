using System.Text.RegularExpressions;

using CharacterCreatorApp.Domain.DomainModels.Classes;

namespace CharacterCreatorApp.SeedDataGenerator;

/// <summary>
/// Reads the skills a class feature adds to the class's own pick from its text, since 5etools
/// records them nowhere else: a 2024 barbarian's Primal Knowledge, "proficiency in another skill
/// of your choice from the skill list available to Barbarians at level 1". A subclass's are read
/// by SubclassProficiencyParser. ClassSeedDataTests pins what every class gives.
/// </summary>
internal static partial class ClassSkillParser
{
    /// <returns>What the feature gives from this level, or null when its text adds no skill from the class's list.</returns>
    public static ClassSkillGrant? Parse(int level, string featureText)
    {
        var pick = SkillPick().Match(featureText);

        if (!pick.Success)
        {
            return null;
        }

        return new ClassSkillGrant
        {
            Level = level,
            Count = pick.Groups["count"].Value.Equals("two", StringComparison.OrdinalIgnoreCase) ? 2 : 1,
        };
    }

    // The SRD 5.2 sentence: "proficiency in another skill of your choice from the skill list available
    // to Barbarians at level 1". The 2014 optional feature is a variant, which ClassImporter skips.
    [GeneratedRegex(
        @"\bproficiency in (?<count>another|one|two) skills? of your choice from the skill list available to \w+ at level 1\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex SkillPick();
}
