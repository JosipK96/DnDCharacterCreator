using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.Services;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

namespace CharacterCreatorApp.Domain.UnitTests;

public class CharacterStatsCalculatorTests
{
    [Theory]
    [InlineData(1, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(8, 3)]
    [InlineData(9, 4)]
    [InlineData(12, 4)]
    [InlineData(13, 5)]
    [InlineData(16, 5)]
    [InlineData(17, 6)]
    [InlineData(20, 6)]
    public void GetProficiencyBonus_FollowsTheLevelTable(int level, int expected)
    {
        CharacterStatsCalculator.GetProficiencyBonus(level).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, -5)]
    [InlineData(3, -4)]
    [InlineData(8, -1)]
    [InlineData(9, -1)]
    [InlineData(10, 0)]
    [InlineData(11, 0)]
    [InlineData(12, 1)]
    [InlineData(15, 2)]
    [InlineData(20, 5)]
    [InlineData(30, 10)]
    public void GetAbilityModifier_RoundsDownIncludingBelowTen(int score, int expected)
    {
        CharacterStatsCalculator.GetAbilityModifier(score).Should().Be(expected);
    }

    [Fact]
    public void Calculate_AtLevelOne_GivesMaxHitDiePlusConstitution()
    {
        // Arrange - d10 hit die, CON 14 (+2)
        var input = Input(level: 1, hitDie: "1d10");

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.MaxHitPoints.Should().Be(12);
        stats.HitDice.Should().Be("1d10");
    }

    [Fact]
    public void Calculate_AboveLevelOne_AddsTheDieAverageRoundedUpPerLevel()
    {
        // Arrange - d10 and CON 14 (+2): 12 at level 1, then 6+2 = 8 per level
        var input = Input(level: 5, hitDie: "1d10");

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.MaxHitPoints.Should().Be(12 + (4 * 8));
        stats.HitDice.Should().Be("5d10");
    }

    [Fact]
    public void Calculate_WithHitDieResults_AddsEachLevelsResultAndTheFixedValueForTheOthers()
    {
        // Arrange - d10 and CON 14 (+2): 12 at level 1, a 9 rolled at 3 and a 1 at 4, the fixed 6 at 2 and 5
        var input = Input(level: 5, hitDie: "1d10", hitDieResults: new() { [3] = 9, [4] = 1 });

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.MaxHitPoints.Should().Be(12 + (6 + 2) + (9 + 2) + (1 + 2) + (6 + 2));
    }

    [Fact]
    public void Calculate_WithARolledOneAndAPunishingConstitution_StillGivesThatLevelOneHitPoint()
    {
        // Arrange - CON 6 (-2): a d8's 1 rolled at level 2 would add -1
        var input = Input(level: 2, hitDie: "1d8", scores: Scores(constitution: 6), hitDieResults: new() { [2] = 1 });

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert - 8 - 2 at level 1, then 1
        stats.MaxHitPoints.Should().Be(7);
    }

    [Fact]
    public void Calculate_WithAHitDieItCannotRead_Throws()
    {
        // Arrange - a typo in the class data must not become a d8
        var input = Input(hitDie: "1dx");

        // Act
        var act = () => CharacterStatsCalculator.Calculate(input);

        // Assert
        act.Should().Throw<FormatException>();
    }

    [Theory]
    [InlineData("1d6", 8)]
    [InlineData("d6", 8)]
    [InlineData("6", 8)]
    [InlineData("1d12", 14)]
    public void Calculate_ReadsTheDieSizeWhicheverWayItIsWritten(string hitDie, int expectedHitPoints)
    {
        // Arrange - CON 14 (+2) at level 1
        var input = Input(level: 1, hitDie: hitDie);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.MaxHitPoints.Should().Be(expectedHitPoints);
    }

    [Theory]
    [InlineData("dwarf", "hill_dwarf", null, new string[0], 31)]
    [InlineData("dwarf_2024", null, null, new string[0], 31)]
    [InlineData("dwarf_kaladesh_psk", null, null, new string[0], 31)]
    [InlineData("human", null, "draconic", new string[0], 31)]
    [InlineData("human_2024", null, "draconic-2024", new string[0], 31)]
    [InlineData("human", null, null, new[] { "tough_2014" }, 34)]
    [InlineData("human_2024", null, null, new[] { "tough_2024" }, 34)]
    [InlineData("dwarf", "hill_dwarf", "draconic", new[] { "tough_2014" }, 40)]
    [InlineData("dwarf_2024", null, "draconic-2024", new[] { "tough_2024" }, 40)]
    [InlineData("dwarf", "mountain_dwarf", "champion", new[] { "alert_2014" }, 28)]
    public void Calculate_WithChoicesThatAddHitPointsEveryLevel_AddsThemForEachLevel(
        string raceId, string? subraceId, string? subclassId, string[] featIds, int expectedHitPoints)
    {
        // Arrange - level 3, d10 and CON 14 (+2) is 28 on its own; Dwarven Toughness (a 2014
        // hill dwarf's, every 2024 dwarf's) and Draconic Resilience add 1 a level, Tough 2
        var input = Input(level: 3, hitDie: "1d10", raceId: raceId, subraceId: subraceId, subclassId: subclassId, feats: featIds);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.MaxHitPoints.Should().Be(expectedHitPoints);
    }

    [Theory]
    [InlineData(new string[0], 28)]
    [InlineData(new[] { "boon_of_fortitude" }, 68)]
    [InlineData(new[] { "boon_of_fortitude", "tough_2024" }, 74)]
    public void Calculate_WithBoonOfFortitude_AddsFortyHitPointsOnceWhateverTheLevel(string[] featIds, int expectedHitPoints)
    {
        // Arrange - level 3, d10 and CON 14 (+2) is 28 on its own; the boon adds 40 once, not per
        // level, and Tough's 2 a level (6 here) stacks with it
        var input = Input(level: 3, hitDie: "1d10", raceId: "human_2024", feats: featIds);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.MaxHitPoints.Should().Be(expectedHitPoints);
    }

    [Fact]
    public void Calculate_WithAPunishingConstitution_StillGivesAtLeastOneHitPointPerLevel()
    {
        // Arrange - CON 1 is a -5 modifier, worse than a d6's average
        var input = Input(level: 3, hitDie: "1d6", scores: Scores(constitution: 1));

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert - 1 at level 1, then 1 for each level after
        stats.MaxHitPoints.Should().Be(3);
    }

    [Fact]
    public void Calculate_UnarmoredArmorClassAndInitiativeComeFromDexterity()
    {
        // Arrange - DEX 16 (+3)
        var input = Input(level: 1, scores: Scores(dexterity: 16));

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(13);
        stats.Initiative.Should().Be(3);
    }

    // DEX 14 (+2), CON 16 (+3), WIS 15 (+2), CHA 17 (+3) in every row
    [Theory]
    [InlineData("barbarian and barbarian-2024: Unarmored Defense", 10, "CON", true, 10 + 2 + 3)]
    [InlineData("monk and monk-2024: Unarmored Defense", 10, "WIS", false, 10 + 2 + 2)]
    [InlineData("draconic: Draconic Resilience", 13, null, true, 13 + 2)]
    [InlineData("draconic-2024: Draconic Resilience", 10, "CHA", true, 10 + 2 + 3)]
    [InlineData("dance-2024: Unarmored Defense", 10, "CHA", false, 10 + 2 + 3)]
    public void Calculate_WithAnUnarmoredArmorClass_UsesItsFormula(
        string feature, int @base, string? abilityId, bool allowsShield, int expected)
    {
        // Arrange
        var unarmored = new UnarmoredArmorClass { Base = @base, AbilityId = abilityId, AllowsShield = allowsShield };
        var input = Input(
            scores: Scores(dexterity: 14, constitution: 16, wisdom: 15, charisma: 17),
            unarmoredArmorClasses: [unarmored]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(expected, feature);
        stats.Initiative.Should().Be(2);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    public void Calculate_WithATortlesShell_IsSeventeenWhateverTheDexterity(int dexterity)
    {
        // Arrange - the shell is a flat 17: the tortle's "Dexterity modifier doesn't affect this number"
        var shell = new UnarmoredArmorClass { Base = 17, AddsDexterity = false, AllowsShield = true };
        var input = Input(scores: Scores(dexterity: dexterity), unarmoredArmorClasses: [shell]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(17);
    }

    [Fact]
    public void Calculate_WithALoxodonsNaturalArmor_AddsConstitutionAndNotDexterity()
    {
        // Arrange - 12 + CON 16 (+3) = 15; DEX 14 (+2) is not added
        var hide = new UnarmoredArmorClass { Base = 12, AbilityId = "CON", AddsDexterity = false, AllowsShield = true };
        var input = Input(scores: Scores(dexterity: 14, constitution: 16), unarmoredArmorClasses: [hide]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(15);
    }

    [Fact]
    public void Calculate_WithALizardfolkBarbarian_UsesTheHigherOfNaturalArmorAndUnarmoredDefense()
    {
        // Arrange - DEX 14 (+2)
        var scales = new UnarmoredArmorClass { Base = 13, AllowsShield = true };
        var defense = new UnarmoredArmorClass { Base = 10, AbilityId = "CON", AllowsShield = true };

        // Act
        var lowCon = CharacterStatsCalculator.Calculate(Input(scores: Scores(dexterity: 14, constitution: 12), unarmoredArmorClasses: [scales, defense]));
        var highCon = CharacterStatsCalculator.Calculate(Input(scores: Scores(dexterity: 14, constitution: 18), unarmoredArmorClasses: [scales, defense]));

        // Assert - CON 12 (+1): 13 + 2 = 15 beats 10 + 2 + 1 = 13; CON 18 (+4): 10 + 2 + 4 = 16 beats 15
        lowCon.ArmorClass.Should().Be(15);
        highCon.ArmorClass.Should().Be(16);
    }

    [Fact]
    public void Calculate_WithAWarforgedsBonus_AddsOneToWhicheverWayApplies()
    {
        // Arrange - DEX 14 (+2): 10 + 2 = 12; and a barbarian with CON 16 (+3): 10 + 2 + 3 = 15
        var defense = new UnarmoredArmorClass { Base = 10, AbilityId = "CON", AllowsShield = true };
        var plain = Input(scores: Scores(dexterity: 14), armorClassBonus: 1);
        var barbarian = Input(scores: Scores(dexterity: 14, constitution: 16), unarmoredArmorClasses: [defense], armorClassBonus: 1);

        // Act
        var plainStats = CharacterStatsCalculator.Calculate(plain);
        var barbarianStats = CharacterStatsCalculator.Calculate(barbarian);

        // Assert
        plainStats.ArmorClass.Should().Be(13);
        barbarianStats.ArmorClass.Should().Be(16);
    }

    [Fact]
    public void Calculate_WithoutAnUnarmoredArmorClass_IsTenPlusDexterity()
    {
        // Arrange - a fighter or a sorcerer of another subclass: DEX 14 (+2), CON 16 (+3)
        var input = Input(scores: Scores(dexterity: 14, constitution: 16), unarmoredArmorClasses: []);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(12);
    }

    [Fact]
    public void Calculate_WithANegativeAddedModifier_KeepsTenPlusDexterity()
    {
        // Arrange - a barbarian with DEX 14 (+2) and CON 8 (-1): 10 + DEX + CON would be 11, and
        // both rule books let a character with two ways to work out AC pick the better one
        var barbarian = new UnarmoredArmorClass { Base = 10, AbilityId = "CON", AllowsShield = true };
        var input = Input(scores: Scores(dexterity: 14, constitution: 8), unarmoredArmorClasses: [barbarian]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(12);
    }

    [Fact]
    public void Calculate_WithANegativeDexterityModifier_SubtractsItFromTheFormula()
    {
        // Arrange - a monk with DEX 8 (-1) and WIS 16 (+3)
        var monk = new UnarmoredArmorClass { Base = 10, AbilityId = "WIS", AllowsShield = false };
        var input = Input(scores: Scores(dexterity: 8, wisdom: 16), unarmoredArmorClasses: [monk]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(10 - 1 + 3);
    }

    [Fact]
    public void Calculate_WithTwoUnarmoredArmorClasses_UsesTheHigher()
    {
        // Arrange - DEX 14 (+2), CON 12 (+1), CHA 18 (+4)
        var lower = new UnarmoredArmorClass { Base = 10, AbilityId = "CON", AllowsShield = true };
        var higher = new UnarmoredArmorClass { Base = 10, AbilityId = "CHA", AllowsShield = true };
        var input = Input(
            scores: Scores(dexterity: 14, constitution: 12, charisma: 18),
            unarmoredArmorClasses: [lower, higher]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(16);
    }

    [Fact]
    public void Calculate_WithAnAbilityIdInAnotherSpelling_NormalizesIt()
    {
        // Arrange - CON 16 (+3), DEX 12 (+1)
        var barbarian = new UnarmoredArmorClass { Base = 10, AbilityId = "constitution", AllowsShield = true };
        var input = Input(scores: Scores(constitution: 16), unarmoredArmorClasses: [barbarian]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(14);
    }

    [Fact]
    public void ArmorClassFor_WithOneAbilityInTwoSpellings_DoesNotThrow()
    {
        // Arrange - DEX +2, and CON as both "CON" and "constitution"
        var barbarian = new UnarmoredArmorClass { Base = 10, AbilityId = "CON", AllowsShield = true };
        var modifiers = new Dictionary<string, int> { ["DEX"] = 2, ["CON"] = 3, ["constitution"] = 3 };

        // Act
        var armorClass = barbarian.ArmorClassFor(modifiers);

        // Assert
        armorClass.Should().Be(15);
    }

    [Fact]
    public void Calculate_AddsProficiencyBonusToProficientSavingThrows()
    {
        // Arrange - a level 5 fighter (+3 bonus) proficient in STR and CON saves
        var input = Input(level: 5, savingThrows: ["STR", "CON"]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert - STR 15 (+2) proficient, DEX 12 (+1) not
        var strength = stats.SavingThrows.First(s => s.AbilityId == "STR");
        strength.IsProficient.Should().BeTrue();
        strength.Modifier.Should().Be(2 + 3);

        var dexterity = stats.SavingThrows.First(s => s.AbilityId == "DEX");
        dexterity.IsProficient.Should().BeFalse();
        dexterity.Modifier.Should().Be(1);
    }

    [Fact]
    public void Calculate_AddsProficiencyBonusToProficientSkills()
    {
        // Arrange - level 5 (+3 bonus), proficient in athletics only
        var input = Input(level: 5, proficiencies: ["athletics", "light-armor"]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert - athletics is STR 15 (+2)
        var athletics = stats.Skills.First(s => s.SkillId == "athletics");
        athletics.IsProficient.Should().BeTrue();
        athletics.Modifier.Should().Be(2 + 3);

        // Stealth is DEX 12 (+1) and not proficient
        var stealth = stats.Skills.First(s => s.SkillId == "stealth");
        stealth.IsProficient.Should().BeFalse();
        stealth.Modifier.Should().Be(1);
    }

    [Fact]
    public void Calculate_ReturnsAllEighteenSkillsAndAllSixSaves()
    {
        // Act
        var stats = CharacterStatsCalculator.Calculate(Input());

        // Assert
        stats.Skills.Should().HaveCount(18);
        stats.SavingThrows.Should().HaveCount(6);
        stats.Abilities.Should().HaveCount(6);
    }

    [Fact]
    public void Calculate_PassivePerceptionIsTenPlusThePerceptionSkill()
    {
        // Arrange - level 5 (+3), WIS 13 (+1), proficient in perception
        var input = Input(level: 5, proficiencies: ["perception"]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.PassivePerception.Should().Be(10 + 1 + 3);
    }

    [Fact]
    public void Calculate_AcceptsAbilityKeysInAnySpelling()
    {
        // Arrange - the same scores written three different ways
        var input = Input(scores: new Dictionary<string, int>
        {
            ["strength"] = 15,
            ["DEX"] = 12,
            ["Con"] = 14,
            ["intelligence"] = 10,
            ["WIS"] = 13,
            ["cha"] = 8
        });

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Abilities.First(a => a.AbilityId == "STR").Modifier.Should().Be(2);
        stats.Abilities.First(a => a.AbilityId == "CON").Modifier.Should().Be(2);
        stats.Abilities.First(a => a.AbilityId == "CHA").Modifier.Should().Be(-1);
    }

    [Fact]
    public void Calculate_WithAMissingAbility_TreatsItAsTen()
    {
        // Arrange
        var input = Input(scores: new Dictionary<string, int> { ["STR"] = 15 });

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        var charisma = stats.Abilities.First(a => a.AbilityId == AbilityScore.CHA.Id);
        charisma.Score.Should().Be(10);
        charisma.Modifier.Should().Be(0);
    }

    [Fact]
    public void Calculate_AFullCaster_ReturnsARowPerSpellLevel()
    {
        // Arrange - a level 5 wizard: four 1st, three 2nd and two 3rd-level slots
        var input = Input(level: 5, spellSlots: new SpellSlots([4, 3, 2], PactMagic: null));

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.SpellSlots.Should().Equal(new SpellSlotStat(1, 4), new SpellSlotStat(2, 3), new SpellSlotStat(3, 2));
        stats.PactMagic.Should().BeNull();
    }

    [Fact]
    public void Calculate_AHalfCaster_ReturnsARowPerSpellLevel()
    {
        // Arrange - a level 5 paladin (2014): four 1st and two 2nd-level slots
        var input = Input(level: 5, spellSlots: new SpellSlots([4, 2], PactMagic: null));

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.SpellSlots.Should().Equal(new SpellSlotStat(1, 4), new SpellSlotStat(2, 2));
        stats.PactMagic.Should().BeNull();
    }

    [Fact]
    public void Calculate_AThirdCaster_ReturnsARowPerSpellLevel()
    {
        // Arrange - a level 13 Eldritch Knight, whose slots come from its subclass's table
        var input = Input(level: 13, spellSlots: new SpellSlots([4, 3, 2], PactMagic: null));

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.SpellSlots.Should().Equal(new SpellSlotStat(1, 4), new SpellSlotStat(2, 3), new SpellSlotStat(3, 2));
        stats.PactMagic.Should().BeNull();
    }

    [Fact]
    public void Calculate_ASpellLevelWithNoSlots_IsLeftOut()
    {
        // Arrange - a table's column the character has not reached yet
        var input = Input(spellSlots: new SpellSlots([2, 0, 0], PactMagic: null));

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.SpellSlots.Should().Equal(new SpellSlotStat(1, 2));
    }

    [Fact]
    public void Calculate_AWarlock_ReturnsPactMagicApartFromSpellSlots()
    {
        // Arrange - a level 11 warlock has three Pact Magic slots, all of 5th level
        var input = Input(level: 11, spellSlots: new SpellSlots([], new PactMagicSlots(Slots: 3, SlotLevel: 5)));

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.PactMagic.Should().Be(new PactMagicStat(SlotLevel: 5, Slots: 3));
        stats.SpellSlots.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_ANonCaster_HasNoSpellSlots()
    {
        // Act
        var stats = CharacterStatsCalculator.Calculate(Input(spellSlots: SpellSlots.None));

        // Assert
        stats.SpellSlots.Should().BeEmpty();
        stats.PactMagic.Should().BeNull();
    }

    [Fact]
    public void Calculate_AWizard_ReturnsTheSaveDcAndAttackBonusOfIntelligence()
    {
        // Arrange - level 1 (+2) with Intelligence 16 (+3), the ability spelled as the data has it
        var input = Input(scores: Scores(intelligence: 16), spellcasting: [new SpellcastingSource("Wizard", "intelligence")]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Spellcasting.Should().Equal(new SpellcastingStat("Wizard", "INT", SaveDc: 13, AttackBonus: 5));
    }

    [Fact]
    public void Calculate_AClericAtLevel5_AddsTheHigherProficiencyBonus()
    {
        // Arrange - level 5 (+3) with Wisdom 13 (+1)
        var input = Input(level: 5, spellcasting: [new SpellcastingSource("Cleric", "WIS")]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Spellcasting.Should().Equal(new SpellcastingStat("Cleric", "WIS", SaveDc: 12, AttackBonus: 4));
    }

    [Fact]
    public void Calculate_AnAbilityBelow10_TakesItsModifierOff()
    {
        // Arrange - Charisma 8 (-1) at level 1 (+2): a fighter's Magic Initiate with a Charisma list
        var input = Input(spellcasting: [new SpellcastingSource("Magic Initiate", "CHA")]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Spellcasting.Should().Equal(new SpellcastingStat("Magic Initiate", "CHA", SaveDc: 9, AttackBonus: 1));
    }

    [Fact]
    public void Calculate_RaceOrFeatSpellsWithAnotherAbility_AddALabelledPairAfterTheClasses()
    {
        // Arrange - an Eldritch Knight (Intelligence 10) who took Magic Initiate with Wisdom (13)
        var input = Input(spellcasting: [new SpellcastingSource("Eldritch Knight", "INT"), new SpellcastingSource("Magic Initiate", "WIS")]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Spellcasting.Should().Equal(
            new SpellcastingStat("Eldritch Knight", "INT", SaveDc: 10, AttackBonus: 2),
            new SpellcastingStat("Magic Initiate", "WIS", SaveDc: 11, AttackBonus: 3));
    }

    [Fact]
    public void Calculate_RaceSpellsWithTheClassesAbility_AddNothing()
    {
        // Arrange - a high elf wizard: the elf's wizard cantrip is cast with Intelligence too
        var input = Input(spellcasting: [new SpellcastingSource("Wizard", "INT"), new SpellcastingSource("High Elf", "int")]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Spellcasting.Should().ContainSingle().Which.Label.Should().Be("Wizard");
    }

    [Fact]
    public void Calculate_ANonCasterWithNoRaceOrFeatSpells_HasNoSpellcastingNumbers()
    {
        // Act
        var stats = CharacterStatsCalculator.Calculate(Input());

        // Assert
        stats.Spellcasting.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1, "1d10")]
    [InlineData(4, "1d10")]
    [InlineData(5, "2d10")]
    [InlineData(10, "2d10")]
    [InlineData(11, "3d10")]
    [InlineData(17, "4d10")]
    [InlineData(20, "4d10")]
    public void Calculate_FireBolt_DealsItsDiceForTheTierOfTheLevel(int level, string dice)
    {
        // Act
        var stats = CharacterStatsCalculator.Calculate(Input(level: level, attackCantrips: [FireBolt("INT")]));

        // Assert
        stats.Attacks.Should().ContainSingle().Which.Damage.Should().Be(dice);
    }

    [Fact]
    public void Calculate_FireBoltOnALevelFiveWizard_HasTheSpellAttackBonusAndTwoD10Fire()
    {
        // Arrange - level 5 (+3) with Intelligence 16 (+3), cast with "Intelligence" spelled out
        var input = Input(level: 5, scores: Scores(intelligence: 16), attackCantrips: [FireBolt("Intelligence")]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Attacks.Should().Equal(new SpellAttackStat("Fire Bolt", AttackBonus: 6, SaveDc: null, SaveAbilityId: null, Damage: "2d10", DamageType: "fire"));
    }

    [Fact]
    public void Calculate_SacredFlameOnACleric_HasTheSaveDcAndDexteritySave()
    {
        // Arrange - level 1 (+2) with Wisdom 16 (+3)
        var sacredFlame = new AttackCantrip("Sacred Flame", "WIS", AttackType: null, SaveAbilityId: "dexterity", "radiant", ["1d8", "2d8", "3d8", "4d8"]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(Input(scores: Scores(wisdom: 16), attackCantrips: [sacredFlame]));

        // Assert
        stats.Attacks.Should().Equal(new SpellAttackStat("Sacred Flame", AttackBonus: null, SaveDc: 13, SaveAbilityId: "DEX", Damage: "1d8", DamageType: "radiant"));
    }

    [Fact]
    public void Calculate_TwoCantrips_ListsThemByName()
    {
        // Arrange
        var rayOfFrost = new AttackCantrip("Ray of Frost", "INT", "ranged", null, "cold", ["1d8", "2d8", "3d8", "4d8"]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(Input(attackCantrips: [rayOfFrost, FireBolt("INT")]));

        // Assert
        stats.Attacks.Select(a => a.Name).Should().Equal("Fire Bolt", "Ray of Frost");
    }

    [Fact]
    public void Calculate_NoAttackCantrips_HasNoAttacks()
    {
        // Act
        var stats = CharacterStatsCalculator.Calculate(Input());

        // Assert
        stats.Attacks.Should().BeEmpty();
    }

    private static AttackCantrip FireBolt(string abilityId) =>
        new("Fire Bolt", abilityId, "ranged", SaveAbilityId: null, "fire", ["1d10", "2d10", "3d10", "4d10"]);

    private static Dictionary<string, int> Scores(
        int strength = 15,
        int dexterity = 12,
        int constitution = 14,
        int intelligence = 10,
        int wisdom = 13,
        int charisma = 8) => new()
        {
            ["STR"] = strength,
            ["DEX"] = dexterity,
            ["CON"] = constitution,
            ["INT"] = intelligence,
            ["WIS"] = wisdom,
            ["CHA"] = charisma
        };

    [Theory]
    [InlineData(2, 1)]
    [InlineData(5, 1)]
    [InlineData(9, 2)]
    public void Calculate_WithJackOfAllTrades_AddsHalfTheProficiencyBonusRoundedDownToSkillsWithoutProficiencyAndInitiative(int level, int expected)
    {
        // Arrange - proficiency bonus 2 at level 2, 3 at level 5, 4 at level 9; every modifier is 0
        var input = Input(level: level, scores: Flat(), proficiencies: [Skill.Arcana.Id], features: [CheckBonuses.JackOfAllTradesFeatureIds[0]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Skills.Single(s => s.SkillId == Skill.Athletics.Id).Modifier.Should().Be(expected);
        stats.Skills.Single(s => s.SkillId == Skill.Stealth.Id).Modifier.Should().Be(expected);
        stats.Skills.Single(s => s.SkillId == Skill.Arcana.Id).Modifier.Should().Be(GetBonus(level), "a proficient skill gets the proficiency bonus, not half of it");
        stats.Initiative.Should().Be(expected);
    }

    [Fact]
    public void Calculate_With2014RemarkableAthlete_AddsHalfTheProficiencyBonusRoundedUpToStrengthDexterityAndConstitutionSkillsAndInitiative()
    {
        // Arrange - level 7 has a proficiency bonus of 3, half of it rounded up is 2
        var input = Input(level: 7, scores: Flat(), proficiencies: [Skill.Acrobatics.Id], features: [CheckBonuses.RemarkableAthleteFeatureIds[0]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Skills.Single(s => s.SkillId == Skill.Athletics.Id).Modifier.Should().Be(2);
        stats.Skills.Single(s => s.SkillId == Skill.Stealth.Id).Modifier.Should().Be(2);
        stats.Skills.Single(s => s.SkillId == Skill.Acrobatics.Id).Modifier.Should().Be(3);
        stats.Skills.Single(s => s.SkillId == Skill.Arcana.Id).Modifier.Should().Be(0, "it is an Intelligence check");
        stats.Skills.Single(s => s.SkillId == Skill.Perception.Id).Modifier.Should().Be(0);
        stats.Initiative.Should().Be(2);
    }

    [Fact]
    public void Calculate_WithBothJackOfAllTradesAndRemarkableAthlete_TakesTheBetterOfThemNotTheSum()
    {
        // Arrange - proficiency bonus 3: Jack gives 1, Remarkable Athlete 2
        var input = Input(level: 7, scores: Flat(), features: [.. CheckBonuses.JackOfAllTradesFeatureIds, .. CheckBonuses.RemarkableAthleteFeatureIds]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Skills.Single(s => s.SkillId == Skill.Athletics.Id).Modifier.Should().Be(2);
        stats.Skills.Single(s => s.SkillId == Skill.Arcana.Id).Modifier.Should().Be(1);
    }

    [Fact]
    public void Calculate_With2014Alert_AddsFiveToInitiative()
    {
        // Arrange
        var input = Input(level: 5, scores: Flat(), feats: [CheckBonuses.Alert2014FeatIds[0]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Initiative.Should().Be(5);
        stats.Skills.Single(s => s.SkillId == Skill.Stealth.Id).Modifier.Should().Be(0, "Alert is about initiative only");
    }

    [Fact]
    public void Calculate_With2024Alert_AddsTheProficiencyBonusToInitiative()
    {
        // Arrange - proficiency bonus 3 at level 5
        var input = Input(level: 5, scores: Flat(), feats: [CheckBonuses.Alert2024FeatIds[0]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Initiative.Should().Be(3);
    }

    [Fact]
    public void Calculate_With2024JackOfAllTrades_AddsHalfTheProficiencyBonusToSkillsButNotToInitiative()
    {
        // Arrange - level 9: proficiency bonus 4, half of it 2
        var input = Input(level: 9, scores: Flat(), features: [CheckBonuses.JackOfAllTradesFeatureIds[1]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Skills.Single(s => s.SkillId == Skill.Stealth.Id).Modifier.Should().Be(2);
        stats.Initiative.Should().Be(0, "the 2024 feature counts only for a check that uses a skill");
    }

    [Theory]
    [InlineData("gloom-stalker-3-dread-ambusher", 3)]
    [InlineData("gloom-stalker-2024-3-dread-ambusher", 3)]
    [InlineData("swashbuckler-3-rakish-audacity", 1)]
    [InlineData("war-2-tactical-wit", 2)]
    [InlineData("chronurgy-2-temporal-awareness", 2)]
    public void Calculate_WithAnAbilityInitiativeFeature_AddsThatAbilitysModifier(string featureId, int expected)
    {
        // Arrange - WIS 16 (+3), CHA 12 (+1), INT 14 (+2), DEX 10 (+0)
        var input = Input(scores: Flat(dexterity: 10, wisdom: 16, charisma: 12, intelligence: 14), features: [featureId]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Initiative.Should().Be(expected);
    }

    [Theory]
    [InlineData("human", "watchers-7-aura-of-the-sentinel")]
    [InlineData("harengon_mpmm", null)]
    [InlineData("harengon_wbtw", null)]
    public void Calculate_WithAFeatureOrRaceThatAddsTheProficiencyBonusToInitiative_AddsItOnce(string raceId, string? featureId)
    {
        // Arrange - level 9: proficiency bonus 4. Jack of All Trades (2014) and Alert (2024) would
        // each add to it if the bonus could be counted twice
        string[] features = featureId == null ? [CheckBonuses.JackOfAllTradesFeatureIds[0]] : [featureId, CheckBonuses.JackOfAllTradesFeatureIds[0]];
        var input = Input(level: 9, scores: Flat(dexterity: 10), raceId: raceId, features: features, feats: [CheckBonuses.Alert2024FeatIds[0]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Initiative.Should().Be(4);
    }

    [Theory]
    [InlineData("fey-wanderer-3-otherworldly-glamour")]
    [InlineData("fey-wanderer-2024-3-otherworldly-glamour")]
    public void Calculate_WithOtherworldlyGlamour_AddsTheWisdomModifierAtLeastOneToCharismaSkills(string featureId)
    {
        // Arrange - level 5: proficiency bonus 3; WIS 16 (+3), CHA 10 (+0), and WIS 8 (-1) in the second case
        var strong = Input(level: 5, scores: Flat(wisdom: 16, charisma: 10), proficiencies: [Skill.Deception.Id], features: [featureId]);
        var weak = Input(level: 5, scores: Flat(wisdom: 8, charisma: 10), features: [featureId]);

        // Act
        var strongStats = CharacterStatsCalculator.Calculate(strong);
        var weakStats = CharacterStatsCalculator.Calculate(weak);

        // Assert
        strongStats.Skills.Single(s => s.SkillId == Skill.Persuasion.Id).Modifier.Should().Be(3);
        strongStats.Skills.Single(s => s.SkillId == Skill.Deception.Id).Modifier.Should().Be(6, "a proficient skill gets it too");
        strongStats.Skills.Single(s => s.SkillId == Skill.Insight.Id).Modifier.Should().Be(3, "Insight is a Wisdom check: only its own modifier");
        weakStats.Skills.Single(s => s.SkillId == Skill.Persuasion.Id).Modifier.Should().Be(1, "at least +1");
    }

    [Fact]
    public void Calculate_WithElegantCourtier_AddsTheWisdomModifierToPersuasionOnly()
    {
        // Arrange - WIS 8 (-1): no minimum here; level 7: proficiency bonus 3
        var input = Input(level: 7, scores: Flat(wisdom: 8, charisma: 10), proficiencies: [Skill.Persuasion.Id], features: [CheckBonuses.ElegantCourtierFeatureIds[0]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Skills.Single(s => s.SkillId == Skill.Persuasion.Id).Modifier.Should().Be(2);
        stats.Skills.Single(s => s.SkillId == Skill.Deception.Id).Modifier.Should().Be(0);
    }

    [Theory]
    [InlineData("observant_2014", 15)]
    [InlineData("observant_2024", 10)]
    public void Calculate_WithObservant_AddsFiveToPassivePerceptionOnlyFor2014(string featId, int expected)
    {
        // Arrange - Wisdom modifier 0
        var input = Input(scores: Flat(wisdom: 10), feats: [featId]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.PassivePerception.Should().Be(expected);
    }

    [Theory]
    [InlineData("glory-7-aura-of-alacrity")]
    [InlineData("glory-2024-7-aura-of-alacrity")]
    public void Calculate_WithAuraOfAlacrity_AddsTenFeet(string featureId)
    {
        // Arrange
        var input = Input(level: 7, features: [featureId]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Speed.Should().Be(40);
    }

    [Theory]
    [InlineData("mark_of_passage")]
    [InlineData("transmuted_anatomy")]
    public void Calculate_WithAFiveFootFeat_AddsFiveFeet(string featId)
    {
        // Arrange
        var input = Input(feats: [featId]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Speed.Should().Be(35);
    }

    [Fact]
    public void Calculate_WithAStensiaHuman_AddsTwoHitPointsPerLevel()
    {
        // Arrange - level 3, d10 and CON 14 (+2) is 28 on its own; Tough adds 2 a level
        var input = Input(level: 3, hitDie: "1d10", raceId: "human", subraceId: "stensia_human_innistrad_psi");

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.MaxHitPoints.Should().Be(34);
    }

    [Theory]
    [InlineData(16, 16)]
    [InlineData(8, 12)]
    public void Calculate_WithDragonHide_UsesThirteenPlusDexterityWhenItIsTheHighest(int dexterity, int expected)
    {
        // Arrange - plain 10 + DEX would be 13 at DEX 16 (+3) and 9 at DEX 8 (-1)
        var input = Input(scores: Flat(dexterity: dexterity), unarmoredArmorClasses: [.. ArmorClassSources.For(["dragon_hide"])]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.ArmorClass.Should().Be(expected);
    }

    [Fact]
    public void ArmorClassSources_WithoutDragonHide_GivesNothing()
    {
        ArmorClassSources.For(["tough_2014"]).Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WithNoneOfThose_LeavesSkillsAndInitiativeAtTheirModifiers()
    {
        // Arrange
        var input = Input(level: 9, scores: Flat(dexterity: 14));

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Initiative.Should().Be(2);
        stats.Skills.Single(s => s.SkillId == Skill.Athletics.Id).Modifier.Should().Be(0);
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 40)]
    [InlineData(5, 40)]
    [InlineData(6, 45)]
    [InlineData(10, 50)]
    [InlineData(14, 55)]
    [InlineData(18, 60)]
    public void Calculate_WithUnarmoredMovement_AddsTheMonkTablesFeetForTheLevel(int level, int expectedSpeed)
    {
        // Arrange - the race's 30 feet
        var input = Input(level: level, features: [SpeedBonuses.UnarmoredMovementFeatureIds[0]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Speed.Should().Be(expectedSpeed);
    }

    [Fact]
    public void Calculate_With2024UnarmoredMovementAtLevel6_AddsFifteenFeet()
    {
        // Arrange
        var input = Input(level: 6, features: [SpeedBonuses.UnarmoredMovementFeatureIds[1]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Speed.Should().Be(45);
    }

    [Theory]
    [InlineData("barbarian-5-fast-movement")]
    [InlineData("barbarian-2024-5-fast-movement")]
    [InlineData("ranger-2024-6-roving")]
    [InlineData("scout-9-superior-mobility")]
    public void Calculate_WithATenFootFeature_AddsTenFeet(string featureId)
    {
        // Arrange
        var input = Input(level: 9, features: [featureId]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Speed.Should().Be(40);
    }

    [Theory]
    [InlineData("mobile", 40)]
    [InlineData("speedy", 40)]
    [InlineData("squat_nimbleness", 35)]
    [InlineData("boon_of_speed", 60)]
    public void Calculate_WithASpeedFeat_AddsItsFeet(string featId, int expectedSpeed)
    {
        // Arrange
        var input = Input(feats: [featId]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Speed.Should().Be(expectedSpeed);
    }

    [Fact]
    public void Calculate_WithAMonkAndAFeat_AddsBoth()
    {
        // Arrange - level 6 monk: +15, Mobile: +10
        var input = Input(level: 6, features: [SpeedBonuses.UnarmoredMovementFeatureIds[0]], feats: ["mobile"]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Speed.Should().Be(55);
    }

    [Theory]
    // Twice the proficiency bonus (+2 at 1, +3 at 5, +4 at 9, +6 at 17) on Dexterity 16 (+3)
    [InlineData(1, 7)]
    [InlineData(5, 9)]
    [InlineData(9, 11)]
    [InlineData(17, 15)]
    public void Calculate_WithExpertiseInASkill_AddsTwiceTheProficiencyBonus(int level, int expected)
    {
        // Arrange
        var input = Input(level: level, scores: Flat(dexterity: 16), proficiencies: ["stealth", "acrobatics"], expertise: ["stealth"]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        var stealth = stats.Skills.Single(s => s.SkillId == Skill.Stealth.Id);
        stealth.Modifier.Should().Be(expected);
        (stealth.IsProficient, stealth.HasExpertise).Should().Be((true, true));

        var acrobatics = stats.Skills.Single(s => s.SkillId == Skill.Acrobatics.Id);
        acrobatics.Modifier.Should().Be(3 + GetBonus(level));
        acrobatics.HasExpertise.Should().BeFalse();
    }

    [Fact]
    public void Calculate_WithExpertiseInPerception_CountsItInPassivePerception()
    {
        // Arrange - 10, Wisdom 10 (+0) and twice +2
        var input = Input(scores: Flat(), proficiencies: ["perception"], expertise: ["perception"]);

        // Act & Assert
        CharacterStatsCalculator.Calculate(input).PassivePerception.Should().Be(14);
    }

    [Fact]
    public void Calculate_WithExpertiseAndJackOfAllTrades_AddsNoHalfBonusOnTop()
    {
        // Arrange - a level 5 bard (+3): 6 with expertise, and half of 3 only where it has no proficiency
        var input = Input(level: 5, scores: Flat(), proficiencies: ["stealth"], expertise: ["stealth"], features: [CheckBonuses.JackOfAllTradesFeatureIds[0]]);

        // Act
        var stats = CharacterStatsCalculator.Calculate(input);

        // Assert
        stats.Skills.Single(s => s.SkillId == Skill.Stealth.Id).Modifier.Should().Be(6);
        stats.Skills.Single(s => s.SkillId == Skill.Arcana.Id).Modifier.Should().Be(1);
    }

    [Fact]
    public void Calculate_WithExpertiseInASkillItIsNotProficientIn_DoublesNothing()
    {
        // Arrange
        var input = Input(scores: Flat(), expertise: ["stealth"]);

        // Act
        var stealth = CharacterStatsCalculator.Calculate(input).Skills.Single(s => s.SkillId == Skill.Stealth.Id);

        // Assert
        (stealth.Modifier, stealth.HasExpertise).Should().Be((0, false));
    }

    private static int GetBonus(int level) => CharacterStatsCalculator.GetProficiencyBonus(level);

    private static Dictionary<string, int> Flat(int dexterity = 10, int intelligence = 10, int wisdom = 10, int charisma = 10) =>
        Scores(strength: 10, dexterity: dexterity, constitution: 10, intelligence: intelligence, wisdom: wisdom, charisma: charisma);
    private static CharacterStatsInput Input(
        int level = 1,
        string hitDie = "1d10",
        Dictionary<string, int>? scores = null,
        string[]? proficiencies = null,
        string[]? savingThrows = null,
        int speed = 30,
        string raceId = "human",
        string? subraceId = null,
        string? subclassId = null,
        string[]? feats = null,
        string[]? features = null,
        UnarmoredArmorClass[]? unarmoredArmorClasses = null,
        int armorClassBonus = 0,
        SpellSlots? spellSlots = null,
        Dictionary<int, int>? hitDieResults = null,
        SpellcastingSource[]? spellcasting = null,
        AttackCantrip[]? attackCantrips = null,
        string[]? expertise = null) =>
        new(level, scores ?? Scores(), proficiencies ?? [], expertise ?? [], hitDie, hitDieResults ?? [], savingThrows ?? [], speed, raceId, subraceId, subclassId, feats ?? [], features ?? [],
            unarmoredArmorClasses ?? [], armorClassBonus, spellSlots ?? SpellSlots.None, spellcasting ?? [], attackCantrips ?? []);
}
