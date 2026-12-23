using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;

namespace CharacterCreatorApp.Domain.Services;

/// <summary>
/// What a character needs to supply for its derived numbers to be worked out. Hit die, saving
/// throws and speed come from the chosen class and race, which the character stores only by id.
/// Race, subrace, subclass and feats are here for the hit points they add (see HitPointBonuses),
/// and the class and subclass feature ids for the check bonuses they give (see CheckBonuses); speed is the race's with its subrace's change (Race.SpeedWith), to which the calculator adds what SpeedBonuses gives. The unarmoured armour
/// classes are the race's, class's and subclass's (Class.UnarmoredArmorClassesWith), the armour class bonus the race's, and the spell slots
/// the class's or subclass's table row for the level (Class.SpellSlotsAt). The hit die results
/// are the levels a level-up rolled for, or took the fixed value of (Character.HitDieResults).
/// The expertise ids are the proficiencies that count the proficiency bonus twice (Character.ExpertiseIds).
/// The spellcasting sources are what the character casts spells with, the class's first
/// (Class.SpellcastingAt), then its race's and feats' spell picks. The attack cantrips are the
/// character's damaging cantrips, each with the ability it is cast with. Nothing has a default, so a caller cannot leave a part out without the compiler saying so.
/// </summary>
public sealed record CharacterStatsInput(
    int Level,
    IReadOnlyDictionary<string, int> AbilityScores,
    IReadOnlyCollection<string> ProficiencyIds,
    IReadOnlyCollection<string> ExpertiseIds,
    string HitDie,
    IReadOnlyDictionary<int, int> HitDieResults,
    IReadOnlyCollection<string> SavingThrowAbilityIds,
    int Speed,
    string RaceId,
    string? SubraceId,
    string? SubclassId,
    IReadOnlyCollection<string> FeatIds,
    IReadOnlyCollection<string> FeatureIds,
    IReadOnlyCollection<UnarmoredArmorClass> UnarmoredArmorClasses,
    int ArmorClassBonus,
    SpellSlots SpellSlots,
    IReadOnlyList<SpellcastingSource> SpellcastingSources,
    IReadOnlyList<AttackCantrip> AttackCantrips)
{
    /// <summary>
    /// The input for a character at its level: the class's saving throws joined with the ones
    /// feats add, the race's speed with its subrace's change, and the class's and subclass's
    /// armour classes and spell slots, and the class's spellcasting before the race's and feats'
    /// (bonusSpellcasting, from the caller, which knows the spell picks). The review step and the saved sheet both come here, so
    /// they cannot work the same character out differently.
    /// </summary>
    public static CharacterStatsInput For(
        int level,
        IReadOnlyDictionary<string, int> abilityScores,
        IReadOnlyCollection<string> proficiencyIds,
        IReadOnlyCollection<string> expertiseIds,
        IReadOnlyDictionary<int, int> hitDieResults,
        IReadOnlyCollection<string> featIds,
        IEnumerable<string> featSavingThrowAbilityIds,
        Race race,
        Subrace? subrace,
        Class @class,
        Subclass? subclass,
        IEnumerable<SpellcastingSource> bonusSpellcasting,
        IEnumerable<AttackCantrip> attackCantrips) =>
        new(
            Level: level,
            AbilityScores: abilityScores,
            ProficiencyIds: proficiencyIds,
            ExpertiseIds: expertiseIds,
            HitDie: @class.HitDie,
            HitDieResults: hitDieResults,
            SavingThrowAbilityIds: @class.SavingThrowAbilityIds.Concat(featSavingThrowAbilityIds).Distinct().ToList(),
            Speed: race.SpeedWith(subrace),
            RaceId: race.Id,
            SubraceId: subrace?.Id,
            SubclassId: subclass?.Id,
            FeatIds: featIds,
            FeatureIds: CharacterFeatures.ClassFeaturesFor(@class, subclass, level).Select(f => f.Id).ToList(),
            UnarmoredArmorClasses: new[] { race.UnarmoredArmorClass }.OfType<UnarmoredArmorClass>().Concat(@class.UnarmoredArmorClassesWith(subclass)).Concat(ArmorClassSources.For(featIds)).ToList(),
            ArmorClassBonus: race.ArmorClassBonus,
            SpellSlots: @class.SpellSlotsAt(level, subclass),
            SpellcastingSources: new[] { @class.SpellcastingAt(level, subclass) }.OfType<SpellcastingSource>().Concat(bonusSpellcasting).ToList(),
            AttackCantrips: attackCantrips.ToList());
}
