using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;
using CharacterCreatorApp.Domain.Services;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

namespace CharacterCreatorApp.Domain.UnitTests;

public class CharacterStatsInputTests
{
    [Fact]
    public void For_JoinsTheClassSavesWithTheFeatsAndDropsRepeats()
    {
        // Arrange - Resilient for Strength, which the fighter already saves with, and for Wisdom
        var input = Build(featSavingThrows: ["STR", "WIS"]);

        // Assert
        input.SavingThrowAbilityIds.Should().Equal("STR", "CON", "WIS");
    }

    [Fact]
    public void For_TakesHitDieFromTheClassAndSpeedFromTheSubraceWhereItHasItsOwn()
    {
        // Arrange
        var input = Build(subrace: new Subrace { Id = "wood_elf", Name = "Wood Elf", Source = "PHB", RaceId = "elf", Speed = 35 });

        // Assert
        input.HitDie.Should().Be("1d10");
        input.Speed.Should().Be(35);
        input.RaceId.Should().Be("elf");
        input.SubraceId.Should().Be("wood_elf");
    }

    [Fact]
    public void For_KeepsTheExpertiseApartFromTheProficiencies()
    {
        // Arrange
        var input = Build();

        // Assert
        input.ProficiencyIds.Should().Equal("stealth", "perception");
        input.ExpertiseIds.Should().Equal("stealth");
    }

    [Fact]
    public void For_WithoutASubraceOrSubclass_LeavesTheirIdsOutAndWalksTheRacesSpeed()
    {
        // Arrange
        var input = Build();

        // Assert
        input.Speed.Should().Be(30);
        input.SubraceId.Should().BeNull();
        input.SubclassId.Should().BeNull();
    }

    [Fact]
    public void For_AClassThatCastsNothing_TakesOnlyTheRacesAndFeatsSpellcasting()
    {
        // Arrange - a fighter, no subclass, with Magic Initiate
        var input = Build(bonusSpellcasting: [new SpellcastingSource("Magic Initiate", "WIS")]);

        // Assert
        input.SpellcastingSources.Should().Equal(new SpellcastingSource("Magic Initiate", "WIS"));
    }

    [Fact]
    public void For_ACaster_PutsTheClassesSpellcastingFirst()
    {
        // Arrange - a level 1 wizard with Magic Initiate
        var wizard = new Class
        {
            Id = "wizard",
            Edition = RulesEdition.Edition2014,
            Name = "Wizard",
            Source = "PHB",
            HitDie = "1d6",
            Spellcasting = new Spellcasting { ClassId = "wizard", SpellcastingAbility = "INT" },
            SpellProgression = [new ClassSpellProgression { ClassId = "wizard", CharacterLevel = 1, CantripsKnown = 3, MaxSpellLevel = 1 }]
        };

        var input = Build(@class: wizard, bonusSpellcasting: [new SpellcastingSource("Magic Initiate", "WIS")]);

        // Assert
        input.SpellcastingSources.Should().Equal(new SpellcastingSource("Wizard", "INT"), new SpellcastingSource("Magic Initiate", "WIS"));
    }

    [Fact]
    public void For_PutsTheRacesNaturalArmorBesideTheClassesAndTakesItsBonus()
    {
        // Arrange - a lizardfolk warforged barbarian
        var scales = new UnarmoredArmorClass { Base = 13, AllowsShield = true };
        var defense = new UnarmoredArmorClass { Base = 10, AbilityId = "CON", AllowsShield = true };
        var barbarian = Fighter();
        barbarian.UnarmoredArmorClass = defense;

        var input = Build(@class: barbarian, raceArmorClass: scales, raceArmorClassBonus: 1);

        // Assert
        input.UnarmoredArmorClasses.Should().Equal(scales, defense);
        input.ArmorClassBonus.Should().Be(1);
    }

    [Fact]
    public void For_WithoutNaturalArmor_TakesOnlyTheClassesAndNoBonus()
    {
        // Arrange
        var input = Build();

        // Assert
        input.UnarmoredArmorClasses.Should().BeEmpty();
        input.ArmorClassBonus.Should().Be(0);
    }

    [Fact]
    public void For_TakesTheIdsOfTheClassFeaturesTheLevelHasReached()
    {
        // Arrange - a class with a feature at level 2 and one at level 5, built at level 2
        var bard = Fighter();
        bard.Features =
        [
            new Feature { Id = "bard-2-jack-of-all-trades", Name = "Jack of All Trades", Description = "x", Level = 2, ClassId = "fighter", Type = "class" },
            new Feature { Id = "bard-5-later", Name = "Later", Description = "x", Level = 5, ClassId = "fighter", Type = "class" },
        ];

        var input = Build(@class: bard, level: 2);

        // Assert
        input.FeatureIds.Should().Equal("bard-2-jack-of-all-trades");
    }
    private static CharacterStatsInput Build(
        Subrace? subrace = null, IEnumerable<string>? featSavingThrows = null, Class? @class = null, IEnumerable<SpellcastingSource>? bonusSpellcasting = null, int level = 1,
        UnarmoredArmorClass? raceArmorClass = null, int raceArmorClassBonus = 0) =>
        CharacterStatsInput.For(
            level: level,
            abilityScores: new Dictionary<string, int> { ["STR"] = 15, ["CON"] = 14 },
            proficiencyIds: ["stealth", "perception"],
            expertiseIds: ["stealth"],
            hitDieResults: new Dictionary<int, int>(),
            featIds: [],
            featSavingThrowAbilityIds: featSavingThrows ?? [],
            race: new Race
            {
                Id = "elf",
                Edition = RulesEdition.Edition2014,
                Name = "Elf",
                Source = "PHB",
                Size = "Medium",
                Speed = 30,
                UnarmoredArmorClass = raceArmorClass,
                ArmorClassBonus = raceArmorClassBonus,
                Subraces = subrace == null ? [] : [subrace]
            },
            subrace: subrace,
            @class: @class ?? Fighter(),
            subclass: null,
            bonusSpellcasting: bonusSpellcasting ?? [],
            attackCantrips: []);

    private static Class Fighter() => new()
    {
        Id = "fighter",
        Edition = RulesEdition.Edition2014,
        Name = "Fighter",
        Source = "PHB",
        HitDie = "1d10",
        SavingThrowAbilityIds = ["STR", "CON"]
    };
}
