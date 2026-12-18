using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.Domain.Services;

/// <summary>
/// The class features and feats that add to ability checks and initiative. The ids are the seed
/// data's, and SeedDataIntegrityTests checks they still exist there and that nothing of those
/// names is missing here.
/// </summary>
public static class CheckBonuses
{
    /// <summary>Jack of All Trades: half the proficiency bonus, rounded down, on every check without proficiency.</summary>
    public static readonly IReadOnlyList<string> JackOfAllTradesFeatureIds = ["bard-2-jack-of-all-trades", "bard-2024-2-jack-of-all-trades"];

    /// <summary>Remarkable Athlete, 2014: half the proficiency bonus, rounded up, on STR, DEX and CON checks without proficiency. The 2024 one gives advantage, not a number.</summary>
    public static readonly IReadOnlyList<string> RemarkableAthleteFeatureIds = ["champion-7-remarkable-athlete"];

    /// <summary>Alert, 2014: +5 initiative.</summary>
    public static readonly IReadOnlyList<string> Alert2014FeatIds = ["alert_2014"];

    /// <summary>Alert, 2024: the proficiency bonus on initiative.</summary>
    public static readonly IReadOnlyList<string> Alert2024FeatIds = ["alert_2024"];

    /// <summary>What is added to a check of the ability the character has no proficiency in.</summary>
    public static int ForUnproficientCheck(string abilityId, int proficiencyBonus, IEnumerable<string> featureIds)
    {
        ArgumentNullException.ThrowIfNull(featureIds);

        var ids = featureIds.ToList();

        // The two features don't stack: a character takes the better of them.
        var jack = ids.Exists(JackOfAllTradesFeatureIds.Contains) ? proficiencyBonus / 2 : 0;
        var athlete = ids.Exists(RemarkableAthleteFeatureIds.Contains) && (abilityId == AbilityScore.STR.Id || abilityId == AbilityScore.DEX.Id || abilityId == AbilityScore.CON.Id)
            ? (proficiencyBonus + 1) / 2
            : 0;

        return Math.Max(jack, athlete);
    }

    /// <summary>What is added to initiative, a Dexterity check, on top of the modifier.</summary>
    public static int ForInitiative(int proficiencyBonus, IEnumerable<string> featureIds, IEnumerable<string> featIds)
    {
        ArgumentNullException.ThrowIfNull(featIds);

        var alert = featIds.ToList() switch
        {
            var ids when ids.Exists(Alert2014FeatIds.Contains) => 5,
            var ids when ids.Exists(Alert2024FeatIds.Contains) => proficiencyBonus,
            _ => 0,
        };

        return alert + ForUnproficientCheck(AbilityScore.DEX.Id, proficiencyBonus, featureIds);
    }
}
