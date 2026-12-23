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

    /// <summary>The 2024 Jack of All Trades only counts for a check that uses a skill, and initiative uses none; the 2014 one counts for any check.</summary>
    public static readonly IReadOnlyList<string> JackOfAllTradesSkillOnlyFeatureIds = ["bard-2024-2-jack-of-all-trades"];

    /// <summary>Alert, 2014: +5 initiative.</summary>
    public static readonly IReadOnlyList<string> Alert2014FeatIds = ["alert_2014"];

    /// <summary>Alert, 2024: the proficiency bonus on initiative.</summary>
    public static readonly IReadOnlyList<string> Alert2024FeatIds = ["alert_2024"];

    /// <summary>Features that add the proficiency bonus to initiative: a Watchers paladin's Aura of the Sentinel.</summary>
    public static readonly IReadOnlyList<string> ProficiencyInitiativeFeatureIds = ["watchers-7-aura-of-the-sentinel"];

    /// <summary>Races whose Hare-Trigger adds the proficiency bonus to initiative: both harengon.</summary>
    public static readonly IReadOnlyList<string> ProficiencyInitiativeRaceIds = ["harengon_mpmm", "harengon_wbtw"];

    /// <summary>Features that add an ability's modifier to initiative, and the ability: Dread Ambusher, Rakish Audacity, Tactical Wit and Temporal Awareness.</summary>
    public static readonly IReadOnlyDictionary<string, string> InitiativeAbilityFeatures = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["gloom-stalker-3-dread-ambusher"] = "WIS",
        ["gloom-stalker-2024-3-dread-ambusher"] = "WIS",
        ["swashbuckler-3-rakish-audacity"] = "CHA",
        ["war-2-tactical-wit"] = "INT",
        ["chronurgy-2-temporal-awareness"] = "INT",
    };

    /// <summary>Otherworldly Glamour: a Fey Wanderer adds the Wisdom modifier, at least +1, to Charisma checks.</summary>
    public static readonly IReadOnlyList<string> OtherworldlyGlamourFeatureIds = ["fey-wanderer-3-otherworldly-glamour", "fey-wanderer-2024-3-otherworldly-glamour"];

    /// <summary>Elegant Courtier: a Samurai adds the Wisdom modifier to Persuasion checks.</summary>
    public static readonly IReadOnlyList<string> ElegantCourtierFeatureIds = ["samurai-7-elegant-courtier"];

    /// <summary>Observant, 2014: +5 to passive Wisdom (Perception). The 2024 one gives no number.</summary>
    public static readonly IReadOnlyList<string> Observant2014FeatIds = ["observant_2014"];

    /// <summary>What Observant adds to passive Perception.</summary>
    public static int ForPassivePerception(IEnumerable<string> featIds)
    {
        ArgumentNullException.ThrowIfNull(featIds);

        return featIds.Any(Observant2014FeatIds.Contains) ? 5 : 0;
    }

    /// <summary>
    /// What a feature adds to a skill check, proficient or not, on top of the ability modifier:
    /// a Fey Wanderer's Wisdom modifier (at least +1) to a Charisma skill, a Samurai's to Persuasion.
    /// <paramref name="modifiers"/> is keyed by canonical ability id.
    /// </summary>
    public static int ForSkill(string skillId, string abilityId, IReadOnlyDictionary<string, int> modifiers, IEnumerable<string> featureIds)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        ArgumentNullException.ThrowIfNull(featureIds);

        var ids = featureIds.ToList();
        var wisdom = modifiers.GetValueOrDefault(AbilityScore.WIS.Id);
        var bonus = 0;

        if (abilityId == AbilityScore.CHA.Id && ids.Exists(OtherworldlyGlamourFeatureIds.Contains))
        {
            bonus += Math.Max(1, wisdom);
        }

        if (skillId == Skill.Persuasion.Id && ids.Exists(ElegantCourtierFeatureIds.Contains))
        {
            bonus += wisdom;
        }

        return bonus;
    }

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

    /// <summary>
    /// What is added to initiative, a Dexterity check, on top of the modifier. The proficiency
    /// bonus is added once, whichever of Alert (2024), Aura of the Sentinel or Hare-Trigger gives it,
    /// and then Jack of All Trades and Remarkable Athlete add nothing on top.
    /// <paramref name="modifiers"/> is keyed by canonical ability id.
    /// </summary>
    public static int ForInitiative(int proficiencyBonus, IReadOnlyDictionary<string, int> modifiers, string raceId, IEnumerable<string> featureIds, IEnumerable<string> featIds)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        ArgumentNullException.ThrowIfNull(featureIds);
        ArgumentNullException.ThrowIfNull(featIds);

        var features = featureIds.ToList();
        var feats = featIds.ToList();

        var alert2014 = feats.Exists(Alert2014FeatIds.Contains) ? 5 : 0;
        var abilities = features.Where(InitiativeAbilityFeatures.ContainsKey).Sum(id => modifiers.GetValueOrDefault(InitiativeAbilityFeatures[id]));
        var addsProficiencyBonus = feats.Exists(Alert2024FeatIds.Contains) || features.Exists(ProficiencyInitiativeFeatureIds.Contains) || ProficiencyInitiativeRaceIds.Contains(raceId);

        // The 2024 Jack of All Trades is for skill checks only, so it is not among them
        var checkFeatures = features.Where(id => !JackOfAllTradesSkillOnlyFeatureIds.Contains(id));

        return alert2014 + abilities + (addsProficiencyBonus ? proficiencyBonus : ForUnproficientCheck(AbilityScore.DEX.Id, proficiencyBonus, checkFeatures));
    }
}
