using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.Domain.Services;

/// <summary>
/// Works out the parts of a character sheet that follow from the character's own numbers.
/// Armour and shields are not modelled yet, so armour class is the unarmoured one: 10 + DEX, or
/// what the class or subclass gives instead (a barbarian's Unarmored Defense) when that is higher.
/// Spell slots come from the class's or subclass's spell table, a warlock's Pact Magic apart, and
/// a spell save DC and attack bonus for each ability the character casts spells with, and an
/// attacks table row for each damaging cantrip. A skill with expertise adds the proficiency bonus
/// twice; skills without proficiency and initiative add what <see cref="CheckBonuses"/> gives.
/// </summary>
public static class CharacterStatsCalculator
{
    public static CharacterStats Calculate(CharacterStatsInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var scores = NormalizeScores(input.AbilityScores);
        var proficiencyBonus = GetProficiencyBonus(input.Level);

        var proficientSkillIds = input.ProficiencyIds
            .Where(Skill.IsSkill)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var expertIds = input.ExpertiseIds.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var proficientSaves = input.SavingThrowAbilityIds
            .Select(id => AbilityScore.TryNormalize(id, out var normalized) ? normalized : null)
            .Where(id => id is not null)
            .Select(id => id!)
            .ToHashSet(StringComparer.Ordinal);

        var abilities = AbilityScore.All
            .Select(ability => new AbilityStat(ability.Id, GetScore(scores, ability.Id), GetModifier(scores, ability.Id)))
            .ToList();

        var savingThrows = AbilityScore.All
            .Select(ability =>
            {
                var isProficient = proficientSaves.Contains(ability.Id);
                var modifier = GetModifier(scores, ability.Id) + (isProficient ? proficiencyBonus : 0);

                return new SavingThrowStat(ability.Id, modifier, isProficient);
            })
            .ToList();

        var modifiers = abilities.ToDictionary(a => a.AbilityId, a => a.Modifier, StringComparer.Ordinal);

        var skills = Skill.All
            .Select(skill =>
            {
                var isProficient = proficientSkillIds.Contains(skill.Id);

                // Expertise doubles the bonus of a proficiency; without one there is nothing to double
                var hasExpertise = isProficient && expertIds.Contains(skill.Id);
                var bonus = (isProficient
                    ? proficiencyBonus * (hasExpertise ? 2 : 1)
                    : CheckBonuses.ForUnproficientCheck(skill.AbilityId, proficiencyBonus, input.FeatureIds))
                    + CheckBonuses.ForSkill(skill.Id, skill.AbilityId, modifiers, input.FeatureIds);

                return new SkillStat(skill.Id, skill.Name, skill.AbilityId, GetModifier(scores, skill.AbilityId) + bonus, isProficient, hasExpertise);
            })
            .ToList();

        var dexterityModifier = GetModifier(scores, AbilityScore.DEX.Id);
        var perception = skills.First(s => s.SkillId == Skill.Perception.Id);

        return new CharacterStats(
            ProficiencyBonus: proficiencyBonus,
            MaxHitPoints: GetMaxHitPoints(input, GetModifier(scores, AbilityScore.CON.Id)),
            ArmorClass: GetArmorClass(input.UnarmoredArmorClasses, abilities, dexterityModifier) + input.ArmorClassBonus,
            Initiative: dexterityModifier + CheckBonuses.ForInitiative(proficiencyBonus, modifiers, input.RaceId, input.FeatureIds, input.FeatIds),
            Speed: input.Speed + SpeedBonuses.For(input.Level, input.FeatureIds, input.FeatIds),
            HitDice: $"{input.Level}{NormalizeHitDie(input.HitDie)}",
            PassivePerception: 10 + perception.Modifier + CheckBonuses.ForPassivePerception(input.FeatIds),
            Abilities: abilities,
            SavingThrows: savingThrows,
            Skills: skills,
            SpellSlots: GetSpellSlots(input.SpellSlots),
            PactMagic: GetPactMagic(input.SpellSlots),
            Spellcasting: GetSpellcasting(input.SpellcastingSources, scores, proficiencyBonus),
            Attacks: GetAttacks(input.AttackCantrips, scores, proficiencyBonus, input.Level));
    }

    /// <summary>
    /// A row per damaging cantrip, by name: the attack bonus (proficiency bonus + modifier) for a
    /// spell attack, the save DC (8 + both) for a saving throw, each with the ability the cantrip is
    /// cast with, and the damage dice at the character's level.
    /// </summary>
    private static List<SpellAttackStat> GetAttacks(
        IReadOnlyList<AttackCantrip> cantrips, Dictionary<string, int> scores, int proficiencyBonus, int level)
    {
        var attacks = new List<SpellAttackStat>();

        foreach (var cantrip in cantrips.OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            if (!AbilityScore.TryNormalize(cantrip.AbilityId, out var abilityId) || CantripDamage.DiceAt(cantrip.DamageDice, level) is not { } dice)
            {
                continue;
            }

            var modifier = GetModifier(scores, abilityId);
            var hasSave = cantrip.SaveAbilityId != null;

            attacks.Add(new SpellAttackStat(
                cantrip.Name,
                AttackBonus: cantrip.AttackType != null ? proficiencyBonus + modifier : null,
                SaveDc: hasSave ? 8 + proficiencyBonus + modifier : null,
                SaveAbilityId: hasSave && AbilityScore.TryNormalize(cantrip.SaveAbilityId!, out var saveAbilityId) ? saveAbilityId : null,
                Damage: dice,
                DamageType: cantrip.DamageType));
        }

        return attacks;
    }

    /// <summary>
    /// One save DC (8 + proficiency bonus + modifier) and attack bonus (proficiency bonus +
    /// modifier) per ability the character casts with, in the sources' order, so the class's comes
    /// first; a later source with the same ability adds nothing. Magic items are not modelled.
    /// </summary>
    private static List<SpellcastingStat> GetSpellcasting(
        IReadOnlyList<SpellcastingSource> sources, Dictionary<string, int> scores, int proficiencyBonus)
    {
        var stats = new List<SpellcastingStat>();

        foreach (var source in sources)
        {
            if (!AbilityScore.TryNormalize(source.AbilityId, out var abilityId) || stats.Exists(s => s.AbilityId == abilityId))
            {
                continue;
            }

            var modifier = GetModifier(scores, abilityId);
            stats.Add(new SpellcastingStat(source.Label, abilityId, 8 + proficiencyBonus + modifier, proficiencyBonus + modifier));
        }

        return stats;
    }

    private static PactMagicStat? GetPactMagic(SpellSlots spellSlots) =>
        spellSlots.PactMagic is { Slots: > 0 } pactMagic ? new PactMagicStat(pactMagic.SlotLevel, pactMagic.Slots) : null;

    /// <summary>A row per spell level the character has slots of; a table's empty columns are left out.</summary>
    private static List<SpellSlotStat> GetSpellSlots(SpellSlots spellSlots) =>
        spellSlots.PerSpellLevel
            .Select((slots, index) => new SpellSlotStat(SpellLevel: index + 1, Slots: slots))
            .Where(s => s.Slots > 0)
            .ToList();

    /// <summary>+2 at levels 1-4, rising by one every four levels to +6 at level 17.</summary>
    public static int GetProficiencyBonus(int level) => 2 + ((Math.Clamp(level, 1, 20) - 1) / 4);

    /// <summary>The usual 5E modifier: (score - 10) halved, rounding down including below 10.</summary>
    public static int GetAbilityModifier(int score) =>
        (int)Math.Floor((score - 10) / 2.0);

    /// <summary>
    /// Maximum hit die at level 1, then for each level after what a level-up rolled for it, or
    /// the die's fixed value (its average rounded up), with the constitution modifier added every
    /// level, so a CON raised later raises them all. A level always adds at least 1, plus
    /// whatever <see cref="HitPointBonuses"/> the character's race, subrace, subclass and feats give.
    /// </summary>
    private static int GetMaxHitPoints(CharacterStatsInput input, int constitutionModifier)
    {
        var dieSize = HitDieNotation.SizeOf(input.HitDie);
        var clampedLevel = Math.Clamp(input.Level, 1, 20);
        var fixedValue = (dieSize / 2) + 1;

        var total = Math.Max(1, dieSize + constitutionModifier);

        for (var level = 2; level <= clampedLevel; level++)
        {
            var dieResult = input.HitDieResults.TryGetValue(level, out var result) ? result : fixedValue;
            total += Math.Max(1, dieResult + constitutionModifier);
        }

        var bonusPerLevel = HitPointBonuses.PerLevel(input.RaceId, input.SubraceId, input.SubclassId, input.FeatIds);

        return total + (clampedLevel * bonusPerLevel) + HitPointBonuses.Flat(input.FeatIds);
    }

    /// <summary>
    /// The best of the ways the character has to work out armour class without armour: both rule
    /// books let a character with more than one pick which, so a barbarian with CON 8 keeps 10 + DEX.
    /// A bonus (a warforged's +1) is not another way: it is added to the best one.
    /// </summary>
    private static int GetArmorClass(
        IReadOnlyCollection<UnarmoredArmorClass> unarmoredArmorClasses, List<AbilityStat> abilities, int dexterityModifier)
    {
        var modifiers = abilities.ToDictionary(a => a.AbilityId, a => a.Modifier, StringComparer.Ordinal);

        return unarmoredArmorClasses
            .Select(armorClass => armorClass.ArmorClassFor(modifiers))
            .Append(10 + dexterityModifier)
            .Max();
    }

    /// <summary>"1d10" and "d10" both describe a d10, so hit dice read as "5d10" either way.</summary>
    private static string NormalizeHitDie(string hitDie) => $"d{HitDieNotation.SizeOf(hitDie)}";

    private static Dictionary<string, int> NormalizeScores(IReadOnlyDictionary<string, int> scores)
    {
        var normalized = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var (key, value) in scores)
        {
            if (AbilityScore.TryNormalize(key, out var id))
            {
                normalized[id] = value;
            }
        }

        return normalized;
    }

    private static int GetScore(Dictionary<string, int> scores, string abilityId) =>
        scores.TryGetValue(abilityId, out var score) ? score : 10;

    private static int GetModifier(Dictionary<string, int> scores, string abilityId) =>
        GetAbilityModifier(GetScore(scores, abilityId));
}
