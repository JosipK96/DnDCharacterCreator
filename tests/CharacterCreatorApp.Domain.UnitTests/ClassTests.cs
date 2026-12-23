using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Proficiencies;
using CharacterCreatorApp.Domain.DomainModels.Spells;
using CharacterCreatorApp.Domain.Services;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

namespace CharacterCreatorApp.Domain.UnitTests;

public class ClassTests
{
    [Fact]
    public void SpellAllowanceAt_ALevelOnTheClassTable_ReturnsThatRow()
    {
        // Arrange - the 2014 wizard at level 3: three cantrips, ten spellbook spells, up to level 2
        var wizard = Class("wizard", new ClassSpellProgression
        {
            ClassId = "wizard", CharacterLevel = 3, CantripsKnown = 3, SpellsKnown = 10, MaxSpellLevel = 2
        });

        // Act
        var allowance = wizard.SpellAllowanceAt(3, subclass: null, NoScores);

        // Assert
        allowance.Should().Be(new SpellAllowance(Cantrips: 3, Spells: 10, MaxSpellLevel: 2));
    }

    [Fact]
    public void SpellAllowanceAt_ALevelBeforeTheClassTableStarts_ReturnsNull()
    {
        // Arrange - the 2014 paladin casts from level 2
        var paladin = Class("paladin", new ClassSpellProgression
        {
            ClassId = "paladin", CharacterLevel = 2, CantripsKnown = 0, SpellsKnown = 0, MaxSpellLevel = 1
        });

        // Act
        var allowance = paladin.SpellAllowanceAt(1, subclass: null, NoScores);

        // Assert
        allowance.Should().BeNull();
    }

    [Fact]
    public void SpellAllowanceAt_AClassWithoutATableAndASubclassWithOne_ReturnsTheSubclassRow()
    {
        // Arrange - the fighter casts nothing; its Eldritch Knight has a table
        var eldritchKnight = new Subclass
        {
            Id = "eldritch-knight",
            Name = "Eldritch Knight",
            ClassId = "fighter",
            SpellProgression =
            [
                new SubclassSpellProgression
                {
                    SubclassId = "eldritch-knight", CharacterLevel = 3, CantripsKnown = 2, SpellsKnown = 3, MaxSpellLevel = 1, SpellcastingAbility = "INT"
                }
            ]
        };

        // Act
        var allowance = Class("fighter").SpellAllowanceAt(3, eldritchKnight, NoScores);

        // Assert
        allowance.Should().Be(new SpellAllowance(Cantrips: 2, Spells: 3, MaxSpellLevel: 1));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(7, 1)]
    [InlineData(8, 2)]
    [InlineData(14, 3)]
    [InlineData(20, 4)]
    public void SpellAllowanceAt_ASubclassThatLimitsSchools_GivesOneAnySchoolSpellPerLevelReached(int level, int anySchoolSpells)
    {
        // Arrange - the 2014 Eldritch Knight: abjuration and evocation, but one spell from any
        // school at each of levels 3, 8, 14 and 20
        var eldritchKnight = new Subclass
        {
            Id = "eldritch-knight",
            Name = "Eldritch Knight",
            ClassId = "fighter",
            SpellSchools = ["Abjuration", "Evocation"],
            AnySchoolSpellLevels = [3, 8, 14, 20],
            SpellProgression =
            [
                new SubclassSpellProgression
                {
                    SubclassId = "eldritch-knight", CharacterLevel = level, CantripsKnown = 2, SpellsKnown = 3, MaxSpellLevel = 1, SpellcastingAbility = "INT"
                }
            ]
        };

        // Act
        var allowance = Class("fighter").SpellAllowanceAt(level, eldritchKnight, NoScores);

        // Assert
        allowance!.SchoolLimit.Should().NotBeNull();
        allowance.SchoolLimit!.Schools.Should().Equal("Abjuration", "Evocation");
        allowance.SchoolLimit.AnySchoolSpells.Should().Be(anySchoolSpells);
    }

    [Fact]
    public void SpellAllowanceAt_ASubclassWithoutASchoolLimit_HasNone()
    {
        // Arrange - the 2024 Eldritch Knight picks from any school
        var eldritchKnight = new Subclass
        {
            Id = "eldritch-knight-2024",
            Name = "Eldritch Knight",
            ClassId = "fighter-2024",
            SpellProgression =
            [
                new SubclassSpellProgression
                {
                    SubclassId = "eldritch-knight-2024", CharacterLevel = 3, CantripsKnown = 2, SpellsKnown = 3, MaxSpellLevel = 1, SpellcastingAbility = "INT"
                }
            ]
        };

        // Act
        var allowance = Class("fighter-2024").SpellAllowanceAt(3, eldritchKnight, NoScores);

        // Assert
        allowance!.SchoolLimit.Should().BeNull();
    }

    [Fact]
    public void SpellAllowanceAt_AClassWithoutATableAndNoSubclass_ReturnsNull()
    {
        // Act
        var allowance = Class("fighter").SpellAllowanceAt(3, subclass: null, NoScores);

        // Assert
        allowance.Should().BeNull();
    }

    [Theory]
    [InlineData("cleric", "Wisdom", 1, 16, 4)]
    [InlineData("cleric", "Wisdom", 5, 16, 8)]
    [InlineData("cleric", "Wisdom", 1, 18, 5)]
    [InlineData("druid", "Wisdom", 3, 14, 5)]
    [InlineData("paladin", "Charisma", 2, 16, 4)]
    [InlineData("paladin", "Charisma", 5, 16, 5)]
    [InlineData("artificer", "Intelligence", 1, 16, 3)]
    [InlineData("artificer", "Intelligence", 3, 17, 4)]
    public void SpellAllowanceAt_A2014PreparedCaster_PreparesItsModifierPlusItsLevelOrHalfOfIt(
        string classId, string ability, int level, int score, int prepared)
    {
        // Arrange - a cleric or druid adds its whole level, a paladin or artificer half of it,
        // rounded down; the table gives no count and the ability comes from the class's data
        var divisor = classId is "paladin" or "artificer" ? 2 : 1;
        var @class = PreparedCaster(classId, ability, divisor, level);

        // Act
        var allowance = @class.SpellAllowanceAt(level, subclass: null, Scores(AbilityScore.Normalize(ability), score));

        // Assert
        allowance.Should().Be(new SpellAllowance(Cantrips: 2, Spells: prepared, MaxSpellLevel: 1));
    }

    [Theory]
    [InlineData("cleric", "Wisdom", 1, 1)]
    [InlineData("druid", "Wisdom", 1, 1)]
    [InlineData("paladin", "Charisma", 2, 2)]
    [InlineData("artificer", "Intelligence", 2, 1)]
    public void SpellAllowanceAt_APreparedCasterWithALowScore_PreparesAtLeastOne(string classId, string ability, int divisor, int level)
    {
        // Arrange - a modifier of -1 would leave nothing: the book says at least one
        var @class = PreparedCaster(classId, ability, divisor, level);

        // Act
        var allowance = @class.SpellAllowanceAt(level, subclass: null, Scores(AbilityScore.Normalize(ability), 8));

        // Assert
        allowance!.Spells.Should().Be(1);
    }

    [Fact]
    public void SpellAllowanceAt_ScoresKeyedInAnotherSpelling_ReadsTheSpellcastingAbility()
    {
        // Arrange - base scores arrive as "wisdom" or "wis" as well as "WIS"
        var cleric = PreparedCaster("cleric", "Wisdom", 1, 1);

        // Act
        var allowance = cleric.SpellAllowanceAt(1, subclass: null, new Dictionary<string, int> { ["wisdom"] = 16, ["STR"] = 18 });

        // Assert
        allowance!.Spells.Should().Be(4);
    }

    [Fact]
    public void SpellAllowanceAt_AWizard_KeepsItsTableCount()
    {
        // Arrange - the 2014 wizard prepares its modifier plus its level too, but from its
        // spellbook: the table's six spells are what it picks
        var wizard = PreparedCaster("wizard", "Intelligence", 1, 1, spellsKnown: 6);

        // Act
        var allowance = wizard.SpellAllowanceAt(1, subclass: null, Scores("INT", 16));

        // Assert
        allowance!.Spells.Should().Be(6);
        wizard.PreparesSpellsFromScoresAt(1).Should().BeFalse();
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void PreparesSpellsFromScoresAt_APaladin_OnlyFromItsFirstSpellLevel(int level, bool prepares)
    {
        // Arrange - the 2014 paladin's table starts at level 2
        var paladin = PreparedCaster("paladin", "Charisma", 2, 2);

        // Act
        var result = paladin.PreparesSpellsFromScoresAt(level);

        // Assert
        result.Should().Be(prepares);
    }

    [Fact]
    public void PreparesSpellsFromScoresAt_AClassWithoutTheRule_IsFalse()
    {
        // Arrange - a 2024 cleric's table gives its prepared spells
        var cleric = Class("cleric-2024", new ClassSpellProgression
        {
            ClassId = "cleric-2024", CharacterLevel = 1, CantripsKnown = 3, SpellsKnown = 4, MaxSpellLevel = 1
        });
        cleric.Spellcasting = new Spellcasting { ClassId = "cleric-2024", SpellcastingAbility = "Wisdom", IsPreparedCaster = true };

        // Act
        var result = cleric.PreparesSpellsFromScoresAt(1);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void UnarmoredArmorClassesWith_AClassWithOne_ReturnsTheClassOne()
    {
        // Arrange - a barbarian, whose subclass has none
        var unarmoredDefense = new UnarmoredArmorClass { Base = 10, AbilityId = "CON", AllowsShield = true };
        var barbarian = Class("barbarian");
        barbarian.UnarmoredArmorClass = unarmoredDefense;
        var berserker = new Subclass { Id = "berserker", Name = "Berserker", ClassId = "barbarian" };

        // Act
        var armorClasses = barbarian.UnarmoredArmorClassesWith(berserker);

        // Assert
        armorClasses.Should().Equal(unarmoredDefense);
    }

    [Fact]
    public void UnarmoredArmorClassesWith_ASubclassWithOne_ReturnsTheSubclassOne()
    {
        // Arrange - a draconic sorcerer
        var draconicResilience = new UnarmoredArmorClass { Base = 13, AbilityId = null, AllowsShield = true };
        var draconic = new Subclass { Id = "draconic", Name = "Draconic Bloodline", ClassId = "sorcerer", UnarmoredArmorClass = draconicResilience };

        // Act
        var armorClasses = Class("sorcerer").UnarmoredArmorClassesWith(draconic);

        // Assert
        armorClasses.Should().Equal(draconicResilience);
    }

    [Fact]
    public void UnarmoredArmorClassesWith_NeitherHasOne_ReturnsNone()
    {
        // Act - a sorcerer who has not picked a subclass yet
        var armorClasses = Class("sorcerer").UnarmoredArmorClassesWith(subclass: null);

        // Assert
        armorClasses.Should().BeEmpty();
    }

    [Fact]
    public void SpellSlotsAt_AClassWithARowAtTheLevel_ReturnsItsSlots()
    {
        // Arrange - a level 5 wizard
        var wizard = Class("wizard", new ClassSpellProgression
        {
            ClassId = "wizard", CharacterLevel = 5, CantripsKnown = 4, SpellsKnown = 14, MaxSpellLevel = 3, SpellSlots = [4, 3, 2]
        });

        // Act
        var slots = wizard.SpellSlotsAt(5, subclass: null);

        // Assert
        slots.PerSpellLevel.Should().Equal(4, 3, 2);
        slots.PactMagic.Should().BeNull();
    }

    [Fact]
    public void SpellSlotsAt_AWarlock_ReturnsItsPactMagicAtItsHighestSpellLevel()
    {
        // Arrange - a level 11 warlock: three slots of 5th level
        var warlock = Class("warlock", new ClassSpellProgression
        {
            ClassId = "warlock", CharacterLevel = 11, CantripsKnown = 4, SpellsKnown = 11, MaxSpellLevel = 5, PactMagicSlots = 3
        });

        // Act
        var slots = warlock.SpellSlotsAt(11, subclass: null);

        // Assert
        slots.PerSpellLevel.Should().BeEmpty();
        slots.PactMagic.Should().Be(new PactMagicSlots(Slots: 3, SlotLevel: 5));
    }

    [Fact]
    public void SpellSlotsAt_AClassWithoutATable_ReturnsTheSubclassSlots()
    {
        // Arrange - a level 7 Eldritch Knight, whose fighter casts nothing
        var eldritchKnight = new Subclass
        {
            Id = "eldritch-knight",
            Name = "Eldritch Knight",
            ClassId = "fighter",
            SpellProgression =
            [
                new SubclassSpellProgression
                {
                    SubclassId = "eldritch-knight", CharacterLevel = 7, CantripsKnown = 2, SpellsKnown = 5, MaxSpellLevel = 2,
                    SpellSlots = [4, 2], SpellcastingAbility = "Intelligence"
                }
            ]
        };

        // Act
        var slots = Class("fighter").SpellSlotsAt(7, eldritchKnight);

        // Assert
        slots.PerSpellLevel.Should().Equal(4, 2);
        slots.PactMagic.Should().BeNull();
    }

    [Fact]
    public void SpellcastingAt_AClassThatCastsAtTheLevel_ReturnsItsAbilityLabelledWithIt()
    {
        // Arrange - a level 1 cleric, which prepares its spells and so knows no count
        var cleric = Class("cleric", new ClassSpellProgression { ClassId = "cleric", CharacterLevel = 1, CantripsKnown = 3, MaxSpellLevel = 1 });
        cleric.Spellcasting = new Spellcasting { ClassId = "cleric", SpellcastingAbility = "WIS" };

        // Act
        var spellcasting = cleric.SpellcastingAt(1, subclass: null);

        // Assert
        spellcasting.Should().Be(new SpellcastingSource("cleric", "WIS"));
    }

    [Fact]
    public void SpellcastingAt_AClassWhoseTableGivesNothingYet_ReturnsNull()
    {
        // Arrange - a 2014 paladin at level 1: a row, but no cantrip or spell level
        var paladin = Class("paladin", new ClassSpellProgression { ClassId = "paladin", CharacterLevel = 1 });
        paladin.Spellcasting = new Spellcasting { ClassId = "paladin", SpellcastingAbility = "CHA" };

        // Act
        var spellcasting = paladin.SpellcastingAt(1, subclass: null);

        // Assert
        spellcasting.Should().BeNull();
    }

    [Fact]
    public void SpellcastingAt_AClassWithoutATable_ReturnsTheSubclassAbilityLabelledWithTheSubclass()
    {
        // Arrange - a level 3 Eldritch Knight, whose fighter casts nothing
        var eldritchKnight = new Subclass
        {
            Id = "eldritch-knight",
            Name = "Eldritch Knight",
            ClassId = "fighter",
            SpellProgression =
            [
                new SubclassSpellProgression
                {
                    SubclassId = "eldritch-knight", CharacterLevel = 3, CantripsKnown = 2, SpellsKnown = 3, MaxSpellLevel = 1,
                    SpellSlots = [2], SpellcastingAbility = "Intelligence"
                }
            ]
        };

        // Act
        var spellcasting = Class("fighter").SpellcastingAt(3, eldritchKnight);

        // Assert
        spellcasting.Should().Be(new SpellcastingSource("Eldritch Knight", "Intelligence"));
    }

    [Fact]
    public void SpellcastingAt_ANonCaster_ReturnsNull()
    {
        // Act - a fighter before its subclass
        var spellcasting = Class("fighter").SpellcastingAt(1, subclass: null);

        // Assert
        spellcasting.Should().BeNull();
    }

    [Fact]
    public void SpellSlotsAt_ALevelWithoutARow_ReturnsNone()
    {
        // Act - a fighter before its subclass, or a 2014 paladin at level 1
        var slots = Class("fighter").SpellSlotsAt(1, subclass: null);

        // Assert
        slots.Should().Be(SpellSlots.None);
    }

    [Fact]
    public void ChoicesGainedAt_TheSubclassLevel_AsksForTheSubclassAndTheSpellsOneOfThemCasts()
    {
        // Arrange - a fighter picks at 3; a Champion casts nothing, an Eldritch Knight starts its table
        var fighter = Fighter();
        fighter.Subclasses = [Champion(), EldritchKnight()];

        // Act
        var choices = fighter.ChoicesGainedAt(3, subclass: null, NoScores);

        // Assert
        choices.Should().Equal(DraftChoice.Subclass, DraftChoice.Spells);
    }

    [Fact]
    public void ChoicesGainedAt_AnImprovementLevel_AsksForTheImprovement()
    {
        // Act
        var choices = Fighter().ChoicesGainedAt(4, Champion(), NoScores);

        // Assert
        choices.Should().Equal(DraftChoice.Improvements);
    }

    [Fact]
    public void ChoicesGainedAt_ALevelThatBringsNothingToPick_AsksForNothing()
    {
        // Act
        var choices = Fighter().ChoicesGainedAt(5, Champion(), NoScores);

        // Assert
        choices.Should().BeEmpty();
    }

    [Fact]
    public void ChoicesGainedAt_ACasterGainingASpellLevel_AsksForSpells()
    {
        // Arrange - a wizard's third level opens 2nd-level spells and adds two to its spellbook
        var wizard = Class(
            "wizard",
            new ClassSpellProgression { ClassId = "wizard", CharacterLevel = 2, CantripsKnown = 3, SpellsKnown = 8, MaxSpellLevel = 1 },
            new ClassSpellProgression { ClassId = "wizard", CharacterLevel = 3, CantripsKnown = 3, SpellsKnown = 10, MaxSpellLevel = 2 });
        wizard.SubclassLevel = 2;

        // Act
        var choices = wizard.ChoicesGainedAt(3, new Subclass { Id = "evocation", Name = "Evocation", ClassId = "wizard" }, NoScores);

        // Assert
        choices.Should().Equal(DraftChoice.Spells);
    }

    [Fact]
    public void ChoicesGainedAt_AFightingStyleFeature_AsksForTheImprovementsStep()
    {
        // Arrange - a paladin's Fighting Style and first spells both come at 2
        var paladin = Class("paladin", new ClassSpellProgression { ClassId = "paladin", CharacterLevel = 2, SpellsKnown = 2, MaxSpellLevel = 1 });
        paladin.SubclassLevel = 3;
        paladin.Features = [Feature("paladin_fighting_style", "Fighting Style", 2)];

        // Act
        var choices = paladin.ChoicesGainedAt(2, subclass: null, NoScores);

        // Assert
        choices.Should().Equal(DraftChoice.Improvements, DraftChoice.Spells);
    }

    [Fact]
    public void ChoicesGainedAt_ASubclassFightingStyle_AsksForTheImprovementsStep()
    {
        // Arrange - a 2014 Champion's Additional Fighting Style at 10
        var champion = Champion();
        champion.Features = [Feature("champion_additional_fighting_style", "Additional Fighting Style", 10, champion.Id)];

        // Act
        var choices = Fighter().ChoicesGainedAt(10, champion, NoScores);

        // Assert
        choices.Should().Equal(DraftChoice.Improvements);
    }

    [Fact]
    public void ChoicesGainedAt_ASubclassWithAlwaysPreparedSpells_AsksForTheSpellsAPickMayRepeat()
    {
        // Arrange - a 2014 paladin's count is the same at 2 and 3, but Devotion's Bless may be a pick already
        var paladin = PreparedCaster("paladin", "CHA", divisor: 2, level: 2);
        paladin.SpellProgression.Add(new ClassSpellProgression { ClassId = "paladin", CharacterLevel = 3, CantripsKnown = 2, MaxSpellLevel = 1 });
        paladin.SubclassLevel = 3;
        var devotion = new Subclass { Id = "devotion", Name = "Devotion", ClassId = "paladin" };
        devotion.Spells = [new SpellSubclass { SpellId = "bless", SubclassId = devotion.Id, Level = 3, IsAlwaysPrepared = true }];
        paladin.Subclasses = [devotion];

        // Act
        var choices = paladin.ChoicesGainedAt(3, subclass: null, Scores("CHA", 14));

        // Assert
        choices.Should().Equal(DraftChoice.Subclass, DraftChoice.Spells);
    }

    [Fact]
    public void ChoicesGainedAt_AnImprovementForAPreparedCasterWhoseLevelCountStays_StillAsksForSpells()
    {
        // Arrange - a 2014 artificer prepares INT + half its level: 9 at both 18 and 19, but 19's
        // improvement may raise INT
        var artificer = PreparedCaster("artificer", "INT", divisor: 2, level: 18);
        artificer.SpellProgression.Add(new ClassSpellProgression { ClassId = "artificer", CharacterLevel = 19, CantripsKnown = 2, MaxSpellLevel = 1 });
        artificer.AsiLevels = [19];
        var subclass = new Subclass { Id = "alchemist", Name = "Alchemist", ClassId = "artificer" };

        // Act
        var choices = artificer.ChoicesGainedAt(19, subclass, Scores("INT", 16));

        // Assert
        choices.Should().Equal(DraftChoice.Improvements, DraftChoice.Spells);
    }

    [Fact]
    public void ChoicesGainedAt_TheFirstLevel_Throws()
    {
        // Act - level 1 is never reached by a level-up
        var act = () => Fighter().ChoicesGainedAt(1, subclass: null, NoScores);

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(3, 14, 3, false)]
    [InlineData(4, 14, 3, true)]
    [InlineData(3, 15, 3, true)]
    [InlineData(3, 14, 4, true)]
    public void ChoicesGainedAt_ACasterWhoseTableChangesOneNumber_AsksForSpells(int cantrips, int spells, int maxSpellLevel, bool asksForSpells)
    {
        // Arrange - a wizard reaching 6 from 5, whose 7th level changes everything
        var wizard = Class(
            "wizard",
            new ClassSpellProgression { ClassId = "wizard", CharacterLevel = 5, CantripsKnown = 3, SpellsKnown = 14, MaxSpellLevel = 3 },
            new ClassSpellProgression { ClassId = "wizard", CharacterLevel = 6, CantripsKnown = cantrips, SpellsKnown = spells, MaxSpellLevel = maxSpellLevel },
            new ClassSpellProgression { ClassId = "wizard", CharacterLevel = 7, CantripsKnown = 4, SpellsKnown = 16, MaxSpellLevel = 4 });
        wizard.SubclassLevel = 2;

        // Act
        var choices = wizard.ChoicesGainedAt(6, new Subclass { Id = "evocation", Name = "Evocation", ClassId = "wizard" }, NoScores);

        // Assert
        choices.Contains(DraftChoice.Spells).Should().Be(asksForSpells);
    }

    [Fact]
    public void ChoicesGainedAt_ALevelThatGivesASpellFromAnySchool_AsksForSpells()
    {
        // Arrange - an Eldritch Knight's 8th level frees one spell from its two schools, its table unchanged
        var fighter = Class(
            "fighter",
            new ClassSpellProgression { ClassId = "fighter", CharacterLevel = 7, CantripsKnown = 2, SpellsKnown = 5, MaxSpellLevel = 2 },
            new ClassSpellProgression { ClassId = "fighter", CharacterLevel = 8, CantripsKnown = 2, SpellsKnown = 5, MaxSpellLevel = 2 });
        fighter.SubclassLevel = 3;
        var subclass = new Subclass
        {
            Id = "eldritch_knight", Name = "Eldritch Knight", ClassId = "fighter",
            SpellSchools = ["Abjuration", "Evocation"], AnySchoolSpellLevels = [3, 8]
        };

        // Act
        var choices = fighter.ChoicesGainedAt(8, subclass, NoScores);

        // Assert
        choices.Should().Equal(DraftChoice.Spells);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void ChoicesGainedAt_ASubclassWhoseAlwaysPreparedSpellsGrow_AsksForSpellsOnlyAtTheirLevels(int level, bool asksForSpells)
    {
        // Arrange - a table that never changes, a subclass that always prepares one spell at 3 and
        // another at 5, and adds one at 1 that the player picks like any other
        var progression = Enumerable.Range(2, 5)
            .Select(l => new ClassSpellProgression { ClassId = "ranger", CharacterLevel = l, SpellsKnown = 4, MaxSpellLevel = 1 })
            .ToArray();
        var ranger = Class("ranger", progression);
        ranger.SubclassLevel = 1;
        var subclass = new Subclass { Id = "gloom_stalker", Name = "Gloom Stalker", ClassId = "ranger" };
        subclass.Spells =
        [
            new SpellSubclass { SpellId = "hex", SubclassId = subclass.Id, Level = 1 },
            new SpellSubclass { SpellId = "bless", SubclassId = subclass.Id, Level = 3, IsAlwaysPrepared = true },
            new SpellSubclass { SpellId = "aid", SubclassId = subclass.Id, Level = 5, IsAlwaysPrepared = true },
        ];

        // Act
        var choices = ranger.ChoicesGainedAt(level, subclass, NoScores);

        // Assert
        choices.Contains(DraftChoice.Spells).Should().Be(asksForSpells);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void ChoicesGainedAt_AClassWhoseAlwaysPreparedSpellsGrow_AsksForSpellsOnlyAtTheirLevels(int level, bool asksForSpells)
    {
        // Arrange - a table that never changes and a class that always prepares one spell at 2
        // and another at 5, like a 2024 paladin's Divine Smite and Find Steed
        var progression = Enumerable.Range(1, 6)
            .Select(l => new ClassSpellProgression { ClassId = "paladin", CharacterLevel = l, SpellsKnown = 4, MaxSpellLevel = 1 })
            .ToArray();
        var paladin = Class("paladin", progression);
        paladin.SubclassLevel = 3;
        paladin.AlwaysPreparedSpells =
        [
            new ClassSpell { SpellId = "divine_smite", Level = 2 },
            new ClassSpell { SpellId = "find_steed", Level = 5 },
        ];

        // Act
        var choices = paladin.ChoicesGainedAt(level, subclass: null, NoScores);

        // Assert
        choices.Contains(DraftChoice.Spells).Should().Be(asksForSpells);
    }

    [Fact]
    public void AlwaysPreparedSpellIdsAt_ByTheCharactersLevel_AreTheClassesThenTheSubclasses()
    {
        // Arrange
        var paladin = Class("paladin");
        paladin.Name = "Paladin";
        paladin.AlwaysPreparedSpells =
        [
            new ClassSpell { SpellId = "divine_smite", Level = 2 },
            new ClassSpell { SpellId = "find_steed", Level = 5 },
        ];
        var devotion = new Subclass { Id = "devotion", Name = "Devotion", ClassId = "paladin" };
        devotion.Spells =
        [
            new SpellSubclass { SpellId = "bless", SubclassId = devotion.Id, Level = 3, IsAlwaysPrepared = true },
            new SpellSubclass { SpellId = "divine_smite", SubclassId = devotion.Id, Level = 3, IsAlwaysPrepared = true },
            new SpellSubclass { SpellId = "aid", SubclassId = devotion.Id, Level = 9, IsAlwaysPrepared = false },
        ];

        // Assert - none at 1, a spell given by both once, an added one never
        paladin.AlwaysPreparedSpellIdsAt(1, devotion).Should().BeEmpty();
        paladin.AlwaysPreparedSpellIdsAt(3, devotion).Should().Equal("divine_smite", "bless");
        paladin.AlwaysPreparedSpellIdsAt(5, null).Should().Equal("divine_smite", "find_steed");
        paladin.AlwaysPreparedSourceNameOf("divine_smite", 3, devotion).Should().Be("Paladin");
        paladin.AlwaysPreparedSourceNameOf("bless", 3, devotion).Should().Be("Devotion");
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void ChoicesGainedAt_AClassWithLanguagesToPick_AsksForThemOnlyAtTheirLevels(int level, bool asksForLanguages)
    {
        // Arrange - a language the class names at 3 is no pick
        var ranger = Class("ranger");
        ranger.SubclassLevel = 20;
        ranger.LanguageGrants =
        [
            new ClassLanguageGrant { Level = 2, ChoiceCount = 2 },
            new ClassLanguageGrant { Level = 3, Languages = ["Druidic"] },
            new ClassLanguageGrant { Level = 6, ChoiceCount = 1 },
        ];

        // Act
        var choices = ranger.ChoicesGainedAt(level, subclass: null, NoScores);

        // Assert
        choices.Should().Equal(asksForLanguages ? [DraftChoice.Languages] : []);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(13, 2)]
    [InlineData(14, 3)]
    [InlineData(20, 3)]
    public void LanguageChoiceCountAt_A2014Ranger_AddsOneAtSixAndAtFourteen(int level, int expected)
    {
        // Arrange
        var ranger = Class("ranger");
        ranger.LanguageGrants =
        [
            new ClassLanguageGrant { Level = 1, ChoiceCount = 1 },
            new ClassLanguageGrant { Level = 6, ChoiceCount = 1 },
            new ClassLanguageGrant { Level = 14, ChoiceCount = 1 },
        ];

        // Act & Assert
        ranger.LanguageChoiceCountAt(level).Should().Be(expected);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public void ChoicesGainedAt_AClassWithExpertiseToPick_AsksForTheImprovementsStepOnlyAtItsLevels(int level, bool asks)
    {
        // Arrange
        var rogue = Rogue();

        // Act
        var choices = rogue.ChoicesGainedAt(level, subclass: null, NoScores);

        // Assert
        choices.Should().Equal(asks ? [DraftChoice.Improvements] : []);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(5, 2)]
    [InlineData(6, 4)]
    [InlineData(20, 4)]
    public void ExpertiseChoiceAt_ARogue_AddsTwoMoreAtSix(int level, int expected)
    {
        // Act
        var choice = Rogue().ExpertiseChoiceAt(level);

        // Assert - one choice, not one per level
        choice!.Count.Should().Be(expected);
        (choice.SourceId, choice.OfferedBy).Should().Be(("rogue", Rogue().Name));
        choice.Options.Should().Equal("stealth", "thieves-tools");
    }

    [Fact]
    public void ExpertiseChoiceAt_BeforeTheFirstGrant_IsNull()
    {
        // Arrange - a 2014 bard has none until 3
        var bard = Class("bard");
        bard.ExpertiseGrants = [new ClassExpertiseGrant { Level = 3, Count = 2, Options = ["stealth"] }];

        // Act & Assert
        bard.ExpertiseChoiceAt(2).Should().BeNull();
        bard.ExpertiseChoiceAt(3).Should().NotBeNull();
    }

    [Theory]
    [InlineData(new[] { "stealth", "insight" }, true)]
    [InlineData(new[] { "stealth" }, false)]
    [InlineData(new[] { "stealth", "insight", "arcana" }, false)]
    [InlineData(new[] { "stealth", "stealth" }, false)]
    [InlineData(new[] { "stealth", "light-armor" }, false)]
    public void Allows_OnlyAsManyDifferentOptionsAsTheChoiceGives(string[] picks, bool allowed)
    {
        // Arrange
        var choice = new ExpertiseChoice("rogue", "Rogue", 2, ["stealth", "insight", "arcana"]);

        // Act & Assert
        choice.Allows(picks).Should().Be(allowed);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(20, 3)]
    public void SkillChoiceCountAt_A2024Barbarian_AddsPrimalKnowledgesSkillAtThree(int level, int expected)
    {
        // Act
        var count = Barbarian2024().SkillChoiceCountAt(level);

        // Assert
        count.Should().Be(expected);
    }

    [Fact]
    public void SkillChoiceCountAt_AClassWithoutASkillChoice_IsNone()
    {
        // Arrange - a grant with no list to pick from gives nothing to pick
        var @class = Class("no-skills");
        @class.SkillGrants = [new ClassSkillGrant { Level = 3, Count = 1 }];

        // Act
        var count = @class.SkillChoiceCountAt(3);

        // Assert
        count.Should().Be(0);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void ChoicesGainedAt_AClassThatGainsASkill_AsksForTheProficienciesStepOnlyAtItsLevel(int level, bool asks)
    {
        // Arrange - the subclass is picked already, so the level brings only the skill
        var barbarian = Barbarian2024();

        // Act
        var choices = barbarian.ChoicesGainedAt(level, Subclass("path-of-the-berserker-2024"), NoScores);

        // Assert
        choices.Should().Equal(asks ? [DraftChoice.Proficiencies] : []);
    }

    private static Class Barbarian2024()
    {
        var barbarian = Class("barbarian-2024");
        barbarian.SubclassLevel = 3;
        barbarian.ProficiencyChoice = new ProficiencyChoice
        {
            ClassId = barbarian.Id,
            Type = "skills",
            Count = 2,
            Options = [new ProficiencyChoiceOption { ProficiencyId = "athletics" }, new ProficiencyChoiceOption { ProficiencyId = "survival" }],
        };
        barbarian.SkillGrants = [new ClassSkillGrant { Level = 3, Count = 1 }];

        return barbarian;
    }

    private static Class Rogue()
    {
        var rogue = Class("rogue");
        rogue.SubclassLevel = 20;
        rogue.ExpertiseGrants =
        [
            new ClassExpertiseGrant { Level = 1, Count = 2, Options = ["stealth", "thieves-tools"] },
            new ClassExpertiseGrant { Level = 6, Count = 2, Options = ["stealth", "thieves-tools"] },
        ];
        return rogue;
    }

    [Fact]
    public void NamedLanguagesAt_ByTheCharactersLevel_AreTheOnesGivenByThen()
    {
        // Arrange
        var rogue = Class("rogue");
        rogue.LanguageGrants =
        [
            new ClassLanguageGrant { Level = 1, Languages = ["Thieves' Cant"], ChoiceCount = 1 },
            new ClassLanguageGrant { Level = 3, Languages = ["Druidic"] },
        ];

        // Act & Assert
        rogue.NamedLanguagesAt(2).Should().Equal("Thieves' Cant");
        rogue.NamedLanguagesAt(3).Should().Equal("Thieves' Cant", "Druidic");
    }

    [Fact]
    public void ChoicesGainedAt_TheLevelThatPicksASubclass_AsksForWhatAnyOfThemGivesByThen()
    {
        // Arrange - a bard reaching 3 may pick Lore (three skills) or one that gives a language
        var bard = Class("bard");
        bard.SubclassLevel = 3;
        bard.Subclasses =
        [
            Subclass("lore", new SubclassProficiencyGrant { Level = 3, Choice = new ToolChoice { Count = 3, Options = ["arcana", "history", "stealth"] } }),
            new Subclass { Id = "moon", Name = "Moon", ClassId = "bard", LanguageGrants = [new ClassLanguageGrant { Level = 3, Languages = ["Druidic"] }] },
        ];

        // Act
        var choices = bard.ChoicesGainedAt(3, subclass: null, NoScores);

        // Assert
        choices.Should().BeEquivalentTo(DraftChoice.Subclass, DraftChoice.Languages, DraftChoice.Proficiencies);
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void ChoicesGainedAt_ASubclassThatGivesASkillLater_AsksForTheProficienciesStepOnlyAtThatLevel(int level, bool asks)
    {
        // Arrange - a Purple Dragon Knight's Persuasion at 7, which its fighter may have picked
        var knight = Subclass("purple-dragon-knight", new SubclassProficiencyGrant { Level = 7, ProficiencyIds = ["persuasion"] });
        var fighter = Class("fighter");
        fighter.SubclassLevel = 3;
        fighter.Subclasses = [knight, Subclass("other", new SubclassProficiencyGrant { Level = 8, ProficiencyIds = ["arcana"] })];

        // Act
        var choices = fighter.ChoicesGainedAt(level, knight, NoScores);

        // Assert
        choices.Should().Equal(asks ? [DraftChoice.Proficiencies] : []);
    }

    [Fact]
    public void ProficiencyAndExpertiseIdsAt_ASubclass_AreWhatItGivesByTheLevelWithoutItsPicks()
    {
        // Arrange - the picks a grant offers are not the character's until picked
        var subclass = Subclass("scout", new SubclassProficiencyGrant { Level = 3, ProficiencyIds = ["nature", "survival"], GivesExpertise = true });
        subclass.ProficiencyGrants.Add(new SubclassProficiencyGrant
        {
            Level = 7,
            ProficiencyIds = ["smith_tools"],
            Choice = new ToolChoice { Count = 1, Options = ["arcana"] },
        });

        // Act & Assert
        subclass.ProficiencyIdsAt(2).Should().BeEmpty();
        subclass.ProficiencyIdsAt(3).Should().Equal("nature", "survival");
        subclass.ProficiencyIdsAt(7).Should().Equal("nature", "survival", "smith_tools");
        subclass.ExpertiseIdsAt(2).Should().BeEmpty();
        subclass.ExpertiseIdsAt(7).Should().Equal("nature", "survival");
    }

    [Theory]
    [InlineData(2, true, new[] { "Giant" }, 0)]
    [InlineData(3, true, new[] { "Common" }, 0)]
    [InlineData(3, true, new[] { "Common", "giant" }, 1)]
    [InlineData(3, false, new[] { "Common", "Giant" }, 0)]
    public void LanguageChoiceCountAt_ALanguageKnownAlready_IsReplacedOnlyWhereTheBookSaysSo(int level, bool isReplaced, string[] known, int expected)
    {
        // Arrange - a Path of the Giant barbarian picks another language, a Rune Knight does not
        var subclass = Subclass("giant");
        subclass.LanguageGrants = [new ClassLanguageGrant { Level = 3, Languages = ["Giant"], ReplacedWhenKnown = isReplaced }];

        // Act & Assert
        subclass.LanguageChoiceCountAt(level, known).Should().Be(expected);
    }

    private static Subclass Subclass(string id, params SubclassProficiencyGrant[] grants) =>
        new() { Id = id, Name = id, ClassId = "class", ProficiencyGrants = [.. grants] };

    [Fact]
    public void ChoicesGainedAt_ASubclassAlreadyChosen_LooksOnlyAtThatSubclass()
    {
        // Arrange - a Champion's fighter: the Eldritch Knight's spells at 3 are not its
        var fighter = Fighter();
        fighter.Subclasses = [Champion(), EldritchKnight()];

        // Act
        var choices = fighter.ChoicesGainedAt(3, Champion(), NoScores);

        // Assert
        choices.Should().BeEmpty();
    }

    [Fact]
    public void ChoicesGainedAt_OneOfTheSubclassesGivesAFightingStyle_AsksForTheImprovementsStep()
    {
        // Arrange - a subclass picked at 3 that brings a Fighting Style, beside one that does not
        var champion = Champion();
        champion.Features = [Feature("champion_fighting_style", "Additional Fighting Style", 3, champion.Id)];
        var fighter = Fighter();
        fighter.Subclasses = [champion, new Subclass { Id = "battle_master", Name = "Battle Master", ClassId = "fighter" }];

        // Act
        var choices = fighter.ChoicesGainedAt(3, subclass: null, NoScores);

        // Assert
        choices.Should().Equal(DraftChoice.Subclass, DraftChoice.Improvements);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(0, 1)]
    public void SpellcastingAt_ARowWithCantripsOrASpellLevel_Casts(int cantrips, int maxSpellLevel)
    {
        // Arrange - either a cantrip or a spell level is enough to cast
        var @class = Class("caster", new ClassSpellProgression { ClassId = "caster", CharacterLevel = 1, CantripsKnown = cantrips, MaxSpellLevel = maxSpellLevel });
        @class.Spellcasting = new Spellcasting { ClassId = "caster", SpellcastingAbility = "INT" };

        // Act
        var spellcasting = @class.SpellcastingAt(1, subclass: null);

        // Assert
        spellcasting.Should().Be(new SpellcastingSource("caster", "INT"));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    [InlineData(6, 2)]
    [InlineData(7, 2)]
    [InlineData(20, 3)]
    public void ImprovementsAt_CountsTheAsiLevelsReached(int level, int expected)
    {
        // Act - a fighter with improvements at 4, 6 and 8, though here the table ends at 8
        var improvements = Fighter().ImprovementsAt(level);

        // Assert
        improvements.Should().Be(expected);
    }

    [Fact]
    public void HitDieSizeAndFixedValue_ReadTheClassesDie()
    {
        // Arrange
        var fighter = Fighter();
        fighter.HitDie = "1d10";

        // Assert
        (fighter.HitDieSize, fighter.HitDieFixedValue).Should().Be((10, 6));
    }

    // A 2014 fighter: a subclass at 3, improvements at 4, 6 and 8, its style at 1, no spells of its own
    private static Class Fighter()
    {
        var fighter = Class("fighter");
        fighter.SubclassLevel = 3;
        fighter.AsiLevels = [4, 6, 8];
        fighter.Features = [Feature("fighter_fighting_style", "Fighting Style", 1)];
        return fighter;
    }

    private static Subclass Champion() => new() { Id = "champion", Name = "Champion", ClassId = "fighter" };

    private static Subclass EldritchKnight() => new()
    {
        Id = "eldritch_knight",
        Name = "Eldritch Knight",
        ClassId = "fighter",
        SpellProgression =
        [
            new SubclassSpellProgression
            {
                SubclassId = "eldritch_knight", CharacterLevel = 3, CantripsKnown = 2, SpellsKnown = 3, MaxSpellLevel = 1, SpellcastingAbility = "INT"
            },
        ],
    };

    private static Feature Feature(string id, string name, int level, string? subclassId = null) =>
        new() { Id = id, Name = name, Description = name, Level = level, SubclassId = subclassId, Type = "class" };

    private static readonly Dictionary<string, int> NoScores = [];

    private static Dictionary<string, int> Scores(string abilityId, int score) => new() { [abilityId] = score };

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(10, 1)]
    public void LanguagesInsteadOfSkillAt_ACavalier_OffersOneFromItsBonusProficiency(int level, int expected)
    {
        // Arrange
        var cavalier = new Subclass
        {
            Id = "cavalier",
            Name = "Cavalier",
            ClassId = "fighter",
            ProficiencyGrants = [new SubclassProficiencyGrant { Level = 3, Choice = new() { Count = 1, Options = ["history"] }, LanguagesInstead = 1 }],
        };

        // Act
        var result = cavalier.LanguagesInsteadOfSkillAt(level);

        // Assert
        result.Should().Be(expected);
        cavalier.LanguageInsteadOfSkillLevel.Should().Be(3);
    }

    [Fact]
    public void LanguageInsteadOfSkillLevel_ASubclassWithoutOne_IsNull()
    {
        // Arrange - a Lore bard's skills come with no language in their place
        var lore = new Subclass
        {
            Id = "lore",
            Name = "College of Lore",
            ClassId = "bard",
            ProficiencyGrants = [new SubclassProficiencyGrant { Level = 3, Choice = new() { Count = 3, Options = ["history"] } }],
        };

        // Act
        var result = lore.LanguageInsteadOfSkillLevel;

        // Assert
        result.Should().BeNull();
        lore.LanguagesInsteadOfSkillAt(20).Should().Be(0);
    }

    // A 2014 class with a table row at this level of two cantrips and no spell count, up to level 1
    private static Class PreparedCaster(string id, string ability, int divisor, int level, int spellsKnown = 0)
    {
        var @class = Class(id, new ClassSpellProgression
        {
            ClassId = id, CharacterLevel = level, CantripsKnown = 2, SpellsKnown = spellsKnown, MaxSpellLevel = 1
        });
        @class.Spellcasting = new Spellcasting
        {
            ClassId = id, SpellcastingAbility = ability, IsPreparedCaster = true, PreparedSpellsLevelDivisor = divisor
        };

        return @class;
    }

    private static Class Class(string id, params ClassSpellProgression[] spellProgression) => new()
    {
        Id = id,
        Name = id,
        Edition = RulesEdition.Edition2014,
        HitDie = "1d8",
        SpellProgression = [.. spellProgression]
    };
}
