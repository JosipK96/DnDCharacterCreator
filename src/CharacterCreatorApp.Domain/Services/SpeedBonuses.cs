namespace CharacterCreatorApp.Domain.Services;

/// <summary>
/// The class features and feats that add to walking speed. The ids are the seed data's, and
/// SeedDataIntegrityTests checks they still exist there and that nothing of those names is
/// missing here. Their conditions (no armour, no heavy armour) hold on a sheet that assumes no
/// armour, as its armour class does.
/// </summary>
public static class SpeedBonuses
{
    /// <summary>Unarmored Movement: the monk's table gives +10 feet from level 2, then 5 more at 6, 10, 14 and 18. The data only says "as shown in the Monk table", so the steps are here.</summary>
    public static readonly IReadOnlyList<string> UnarmoredMovementFeatureIds = ["monk-2-unarmored-movement", "monk-2024-2-unarmored-movement"];

    /// <summary>Fast Movement, Roving, Superior Mobility and an Oath of Glory paladin's Aura of Alacrity: +10 feet.</summary>
    public static readonly IReadOnlyList<string> TenFeetFeatureIds =
    [
        "barbarian-5-fast-movement",
        "barbarian-2024-5-fast-movement",
        "ranger-2024-6-roving",
        "scout-9-superior-mobility",
        "glory-7-aura-of-alacrity",
        "glory-2024-7-aura-of-alacrity",
    ];

    /// <summary>Feats and the feet each adds.</summary>
    public static readonly IReadOnlyDictionary<string, int> FeatFeet = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["mobile"] = 10,
        ["speedy"] = 10,
        ["squat_nimbleness"] = 5,
        ["mark_of_passage"] = 5,
        ["transmuted_anatomy"] = 5,
        ["boon_of_speed"] = 30,
    };

    /// <summary>The feet the character's class features at its level and its feats add to its speed.</summary>
    public static int For(int level, IEnumerable<string> featureIds, IEnumerable<string> featIds)
    {
        ArgumentNullException.ThrowIfNull(featureIds);
        ArgumentNullException.ThrowIfNull(featIds);

        var features = featureIds.ToList();
        var feet = 0;

        if (features.Exists(UnarmoredMovementFeatureIds.Contains))
        {
            feet += UnarmoredMovementFeet(level);
        }

        feet += TenFeetFeatureIds.Count(features.Contains) * 10;

        return feet + featIds.Distinct().Sum(id => FeatFeet.GetValueOrDefault(id));
    }

    private static int UnarmoredMovementFeet(int level) => level switch
    {
        >= 18 => 30,
        >= 14 => 25,
        >= 10 => 20,
        >= 6 => 15,
        >= 2 => 10,
        _ => 0,
    };
}
