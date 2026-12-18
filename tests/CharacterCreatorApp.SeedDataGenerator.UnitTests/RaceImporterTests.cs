using System.Text.Json.Nodes;

using CharacterCreatorApp.Domain.ValueObjects;
using CharacterCreatorApp.Infrastructure.Persistence.Seed.Rows;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>
/// The race shapes the importer reads beyond the Player's Handbooks' (#142), and whole imports of
/// small hand-written races.json files, with no book text in them.
/// </summary>
[Collection(ImporterRun.Name)]
public class RaceImporterTests
{
    private static readonly List<string> AllSix = ["STR", "DEX", "CON", "INT", "WIS", "CHA"];

    [Theory]
    [InlineData("Dwarf", "PHB", "dwarf")]
    [InlineData("Elf", "XPHB", "elf")]
    [InlineData("Aasimar", "MPMM", "aasimar_mpmm")]
    [InlineData("Goblin (Dankwood)", "AWM", "goblin_dankwood_awm")]
    public void BaseId_ForARaceOfAnotherBook_EndsInTheBook(string name, string book, string expected)
    {
        // Act
        var id = RaceImporter.BaseId(name, book);

        // Assert
        id.Should().Be(expected);
    }

    [Theory]
    [InlineData("Elf; Drow Lineage", "Drow Lineage")]
    [InlineData("Dragonborn (Black)", "Black")]
    [InlineData("Dragonborn (Chromatic; Black)", "Black")]
    [InlineData("Variant; Gifted Aetherborn", "Gifted Aetherborn")]
    public void VersionName_IsTheVersionsOwnName(string fullName, string expected)
    {
        // Act
        var name = RaceImporter.VersionName(fullName);

        // Assert
        name.Should().Be(expected);
    }

    [Theory]
    [InlineData("Variant; Mark of Detection", "Mark of Detection")]
    [InlineData("Zendikar; Grotag Tribe", "Grotag Tribe")]
    [InlineData("Hill", "Hill")]
    public void SubraceName_IsTheSubracesOwnName(string name, string expected)
    {
        // Act
        var own = RaceImporter.SubraceName(name);

        // Assert
        own.Should().Be(expected);
    }

    [Theory]
    [InlineData("30", null)]
    [InlineData("""{"walk": 30}""", null)]
    [InlineData("""{"walk": 25, "fly": 50}""", "Flying speed 50 feet.")]
    [InlineData("""{"walk": 30, "swim": true}""", "Swimming speed equal to your walking speed.")]
    [InlineData("""{"walk": 30, "fly": 30, "climb": 30}""", "Flying speed 30 feet. Climbing speed 30 feet.")]
    public void OtherSpeeds_SaysEverySpeedButWalking(string speed, string? expected)
    {
        // Act
        var mechanics = RaceImporter.OtherSpeeds(JsonNode.Parse(speed));

        // Assert
        mechanics.Should().Be(expected);
    }

    [Theory]
    [InlineData("""{"creatureTypes": ["humanoid"]}""", null)]
    [InlineData("""{}""", null)]
    [InlineData("""{"creatureTypes": ["fey"]}""", "Your creature type is Fey.")]
    public void CreatureType_SaysOnlyOneOtherThanHumanoid(string race, string? expected)
    {
        // Act
        var mechanics = RaceImporter.CreatureType(Entry(race));

        // Assert
        mechanics.Should().Be(expected);
    }

    [Fact]
    public void AbilityChoice_ForTheHalfElf_IsTwoPlusOnes()
    {
        // Act
        var choice = AbilityChoice("""{"ability": [{"cha": 2, "choose": {"from": ["str", "dex", "con", "int", "wis"], "count": 2}}]}""", lineageRules: false);

        // Assert
        choice.Should().BeEquivalentTo(new RaceImporter.AbilityChoiceRow(2, ["STR", "DEX", "CON", "INT", "WIS"], 1, 1));
    }

    [Fact]
    public void AbilityChoice_WithAnAmount_IsThatMuchOnEachPick()
    {
        // Act - a SCAG winged tiefling's +2 to Dexterity or Charisma
        var choice = AbilityChoice("""{"ability": [{"int": 1, "choose": {"from": ["dex", "cha"], "count": 1, "amount": 2}}]}""", lineageRules: false);

        // Assert
        choice.Should().BeEquivalentTo(new RaceImporter.AbilityChoiceRow(2, ["DEX", "CHA"], 2, 2));
    }

    [Fact]
    public void AbilityChoice_UnderTashasLineageRules_IsPlusTwoAndPlusOneOrPlusOneToThree()
    {
        // Act - a Monsters of the Multiverse race has no increases of its own
        var choice = AbilityChoice("""{"lineage": "VRGR"}""", lineageRules: true);

        // Assert
        choice.Should().BeEquivalentTo(new RaceImporter.AbilityChoiceRow(3, AllSix, 2, 1));
    }

    [Fact]
    public void AbilityChoice_UnderTashasLineageRulesWithIncreasesOfItsOwn_KeepsThem()
    {
        // Act - Custom Lineage names its +2 itself
        var choice = AbilityChoice("""{"lineage": true, "ability": [{"choose": {"from": ["str", "dex", "con", "int", "wis", "cha"], "amount": 2}}]}""", lineageRules: true);

        // Assert
        choice.Should().BeEquivalentTo(new RaceImporter.AbilityChoiceRow(2, AllSix, 2, 2));
    }

    [Fact]
    public void AbilityChoice_WithASecondChoice_NotesItAndKeepsTheFirst()
    {
        // Arrange
        var skipped = new List<string>();

        // Act
        var choice = RaceImporter.AbilityChoice(
            [Entry("""{"ability": [{"choose": {"from": ["str"], "count": 1}}]}"""), Entry("""{"ability": [{"choose": {"from": ["dex"], "count": 1}}]}""")],
            lineageRules: false,
            skipped.Add);

        // Assert
        choice.Options.Should().Equal("STR");
        skipped.Should().ContainSingle().Which.Should().StartWith("ability increases");
    }

    [Fact]
    public void EditionOfBook_ForA2024Book_Is2024()
    {
        // Act - RHW's dhampir and Lorwyn's species carry no "edition" of their own
        var editions = new[] { "XPHB", "RHW", "LFL", "EFA", "VGM", "MPMM" }.Select(SourceBooks.EditionOfBook);

        // Assert
        editions.Should().Equal(
            RulesEdition.Edition2024, RulesEdition.Edition2024, RulesEdition.Edition2024, RulesEdition.Edition2024,
            RulesEdition.Edition2014, RulesEdition.Edition2014);
    }

    [Fact]
    public async Task Import_ARaceWithSubraces_MovesWhatOneReplacesOntoTheOthers()
    {
        // Arrange - the grey dwarf's own increase and darkvision replace the dwarf's
        const string Races = """
            {
                "race": [{
                    "name": "Dwarf", "source": "PHB", "size": ["M"], "speed": 25, "ability": [{"con": 2}],
                    "languageProficiencies": [{"common": true, "dwarvish": true}],
                    "weaponProficiencies": [{"longsword|phb": true}],
                    "toolProficiencies": [{"choose": {"from": ["smith's tools", "brewer's supplies"]}}],
                    "entries": [{"name": "Age", "entries": ["Invented."]}, {"name": "Darkvision", "entries": ["Invented."]}, {"name": "Stonecunning", "entries": ["Invented."]}]
                }],
                "subrace": [
                    {"name": "Hill", "source": "PHB", "raceName": "Dwarf", "raceSource": "PHB", "ability": [{"wis": 1}]},
                    {
                        "name": "Grey", "source": "PHB", "raceName": "Dwarf", "raceSource": "PHB", "ability": [{"str": 1}], "overwrite": {"ability": true},
                        "entries": [{"name": "Superior Darkvision", "data": {"overwrite": "Darkvision"}, "entries": ["Invented."]}]
                    }
                ]
            }
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);

        // Act
        var race = (await ImportAsync(folder)).Single();

        // Assert - Age is shown another way, not as a trait
        race.Should().BeEquivalentTo(new
        {
            Id = "dwarf",
            Name = "Dwarf",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            Size = "Medium",
            Speed = 25,
            Languages = new[] { "Common", "Dwarvish" },
            ProficiencyIds = new[] { "longswords" },
        });
        race.AbilityBonuses.Should().BeEmpty();
        race.ToolChoices.Should().ContainSingle().Which.Options.Should().Equal("brewers-supplies", "smiths-tools");
        race.Traits.Select(t => t.Id).Should().Equal("dwarf_stonecunning");
        race.Subraces.Select(s => (s.Id, s.Name)).Should().Equal(("hill_dwarf", "Hill Dwarf"), ("grey_dwarf", "Grey Dwarf"));
        race.Subraces[0].AbilityBonuses.Select(b => (b.AbilityScoreId, b.Bonus)).Should().Equal(("CON", 2), ("WIS", 1));
        race.Subraces[0].Traits.Select(t => t.Id).Should().Equal("hill_dwarf_darkvision");
        race.Subraces[1].AbilityBonuses.Select(b => (b.AbilityScoreId, b.Bonus)).Should().Equal(("STR", 1));
        race.Subraces[1].Traits.Select(t => t.Id).Should().Equal("grey_dwarf_superior_darkvision");
    }

    [Fact]
    public async Task Import_ARaceWithNaturalArmorAndABonus_ReadsThemFromItsTraits()
    {
        // Arrange - invented wording in the shape of the books': a flat shell, and a built-in +1
        const string Races = """
            {
                "race": [
                    {"name": "Shelled", "source": "MPMM", "size": ["M"], "speed": 30, "entries": [{"name": "Natural Armor", "entries": ["Your shell provides you a base AC of 17 (your Dexterity modifier doesn't affect this number)."]}]},
                    {"name": "Plated", "source": "ERLW", "size": ["M"], "speed": 30, "entries": [{"name": "Integrated Protection", "entries": ["You gain a +1 bonus to Armor Class."]}]},
                    {"name": "Plain", "source": "PHB", "size": ["M"], "speed": 30, "entries": [{"name": "Stonecunning", "entries": ["Invented."]}]}
                ]
            }
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);

        // Act
        var races = await ImportAsync(folder);

        // Assert
        var shelled = races.Single(r => r.Id == "shelled_mpmm");
        shelled.UnarmoredArmorClass.Should().BeEquivalentTo(new { Base = 17, AddsDexterity = false, AllowsShield = true });
        shelled.ArmorClassBonus.Should().Be(0);

        var plated = races.Single(r => r.Id == "plated_erlw");
        plated.UnarmoredArmorClass.Should().BeNull();
        plated.ArmorClassBonus.Should().Be(1);

        var plain = races.Single(r => r.Id == "plain");
        plain.UnarmoredArmorClass.Should().BeNull();
        plain.ArmorClassBonus.Should().Be(0);
    }

    [Fact]
    public async Task Import_ANamelessSubraceAlone_IsPartOfTheRace()
    {
        // Arrange - the half-elf's skills and extra language are in a subrace without a name
        const string Races = """
            {
                "race": [{"name": "Half-Elf", "source": "PHB", "size": ["M"], "speed": 30, "ability": [{"cha": 2, "choose": {"from": ["str", "dex"], "count": 2}}]}],
                "subrace": [{"source": "PHB", "raceName": "Half-Elf", "raceSource": "PHB", "skillProficiencies": [{"any": 2}], "languageProficiencies": [{"common": true, "anyStandard": 1}]}]
            }
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);

        // Act
        var race = (await ImportAsync(folder)).Single();

        // Assert
        race.Should().BeEquivalentTo(new
        {
            Id = "half_elf",
            SkillChoiceCount = 2,
            LanguageChoiceCount = 1,
            Languages = new[] { "Common" },
            AbilityChoiceCount = 2,
            AbilityChoiceOptions = new[] { "STR", "DEX" },
            AbilityChoiceMaxPerAbility = 1,
        });
        race.AbilityBonuses.Select(b => (b.AbilityScoreId, b.Bonus)).Should().Equal(("CHA", 2));
        race.Subraces.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_ANamelessSubraceBesideANamedOne_IsTheStandardChoice()
    {
        // Arrange - the human's +1 to everything, which the variant human's picks replace
        const string Races = """
            {
                "race": [{"name": "Human", "source": "PHB", "size": ["M"], "speed": 30}],
                "subrace": [
                    {"source": "PHB", "raceName": "Human", "raceSource": "PHB", "ability": [{"str": 1, "dex": 1}]},
                    {
                        "name": "Variant", "source": "PHB", "raceName": "Human", "raceSource": "PHB",
                        "ability": [{"choose": {"from": ["str", "dex", "con"], "count": 2}}], "skillProficiencies": [{"any": 1}], "feats": [{"any": 1}]
                    }
                ]
            }
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);

        // Act
        var race = (await ImportAsync(folder)).Single();

        // Assert
        race.AbilityBonuses.Should().BeEmpty();
        race.Subraces.Select(s => (s.Id, s.Name)).Should().Equal(("standard_human", "Standard Human"), ("variant_human", "Variant Human"));
        race.Subraces[0].AbilityBonuses.Select(b => (b.AbilityScoreId, b.Bonus)).Should().Equal(("STR", 1), ("DEX", 1));
        race.Subraces[1].Should().BeEquivalentTo(new { FeatChoiceCount = 1, SkillChoiceCount = 1, AbilityChoiceCount = 2 });
    }

    [Fact]
    public async Task Import_RacesOfOtherBooks_HaveTheBookInTheirIdAndTheDmgsAreLeftOut()
    {
        // Arrange
        const string Races = """
            {"race": [
                {"name": "Goblin", "source": "VGM", "size": ["S"], "speed": 30},
                {"name": "Skeleton", "source": "DMG", "size": ["M"], "speed": 30},
                {"name": "Verdan", "source": "PHB", "size": ["V"], "speed": 30}
            ]}
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);

        // Act
        var races = await ImportAsync(folder);

        // Assert - 5etools' "V" is a size that varies
        races.Select(r => (r.Id, r.Source, r.Size)).Should().Equal(("goblin_vgm", "VGM", "Small"), ("verdan", "PHB", "Small or Medium"));
    }

    [Fact]
    public async Task Import_ASpeciesWithLineages_HasEachAsASubraceAndLosesTheTraitTheyAllReplace()
    {
        // Arrange
        const string Races = """
            {"race": [{
                "name": "Elf", "source": "XPHB", "edition": "one", "size": ["M"], "speed": 30,
                "skillProficiencies": [{"choose": {"from": ["insight", "perception"]}}],
                "entries": [{"name": "Darkvision", "entries": ["Invented."]}, {"name": "Elven Lineage", "entries": ["Invented."]}],
                "_versions": [
                    {"name": "Elf; Drow Lineage", "source": "XPHB", "_mod": {"entries": {"mode": "replaceArr", "replace": "Elven Lineage", "items": {"name": "Drow Lineage", "entries": ["Invented."]}}}},
                    {"name": "Elf; High Elf Lineage", "source": "XPHB", "_mod": {"entries": {"mode": "replaceArr", "replace": "Elven Lineage", "items": {"name": "High Elf Lineage", "entries": ["Invented."]}}}}
                ]
            }]}
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);

        // Act
        var race = (await ImportAsync(folder)).Single();

        // Assert
        race.Should().BeEquivalentTo(new { Id = "elf_2024", Edition = RulesEdition.Edition2024, Source = "XPHB", SkillChoiceCount = 1, SkillChoiceOptions = new[] { "insight", "perception" } });
        race.Traits.Select(t => t.Id).Should().Equal("elf_2024_darkvision");
        race.Subraces.Select(s => (s.Id, s.Name, s.Source)).Should().Equal(
            ("elf_drow_lineage_2024", "Drow Lineage", "XPHB"),
            ("elf_high_elf_lineage_2024", "High Elf Lineage", "XPHB"));
        race.Subraces[0].Traits.Select(t => t.Id).Should().Equal("elf_drow_lineage_2024_drow_lineage");
    }

    [Fact]
    public async Task Import_ARacesSpeedsTypeAndSpells_AreReadFromItsData()
    {
        // Arrange
        const string Races = """
            {"race": [{
                "name": "Testling", "source": "PHB", "size": ["M"], "speed": {"walk": 30, "fly": 30}, "creatureTypes": ["fey"],
                "additionalSpells": [{
                    "ability": "cha",
                    "known": {"1": ["test spark#c"]},
                    "innate": {"3": {"daily": {"1": ["test rebuke"]}}, "5": ["no such spell", {"choose": "level=0|class=Wizard"}]}
                }]
            }]}
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);
        var spellIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["test spark|PHB"] = "test_spark", ["test rebuke|PHB"] = "test_rebuke" };
        var importer = new RaceImporter(folder.Source(), new EntryRenderer((_, _) => null), await folder.ProficienciesAsync());

        // Act
        var race = importer.Import(spellIds).Single();

        // Assert - what 5etools has only as data, the generator says in its own words
        race.Traits.Select(t => (t.Id, t.Description)).Should().Equal(
            ("testling_speeds", "Flying speed 30 feet.\n\nSee Player's Handbook (2014)."),
            ("testling_creature_type", "Your creature type is Fey.\n\nSee Player's Handbook (2014)."));
        race.Speed.Should().Be(30);
        race.Spells.Select(s => (s.SpellId, s.Level)).Should().Equal(("test_spark", 1), ("test_rebuke", 3));
        race.SpellcastingAbility.Should().Be("CHA");
        race.SpellcastingAbilityOptions.Should().BeEmpty();
        importer.UnresolvedSpells.Should().Equal("testling: no such spell");
        importer.SkippedPicks.Should().Be(1);
    }

    [Fact]
    public async Task Import_SpellsCastWithAnAbilityToPick_KeepTheOptionsOnTheRaceOrLineageThatGivesThem()
    {
        // Arrange - a race with spells of its own, and one whose lineage gives them
        const string Races = """
            {"race": [
                {
                    "name": "Testling", "source": "PHB", "size": ["M"], "speed": 30,
                    "additionalSpells": [{"ability": {"choose": ["int", "wis", "cha"]}, "known": {"1": ["test spark#c"]}}]
                },
                {
                    "name": "Tiefling", "source": "XPHB", "edition": "one", "size": ["M"], "speed": 30,
                    "additionalSpells": [{"name": "Infernal", "ability": {"choose": ["int", "wis", "cha"]}, "known": {"1": ["test spark#c"]}}],
                    "_versions": [{
                        "name": "Tiefling; Infernal Legacy", "source": "XPHB",
                        "additionalSpells": [{"ability": {"choose": ["int", "wis", "cha"]}, "known": {"1": ["test spark#c"]}}]
                    }]
                }
            ]}
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);
        var spellIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["test spark|PHB"] = "test_spark" };
        var importer = new RaceImporter(folder.Source(), new EntryRenderer((_, _) => null), await folder.ProficienciesAsync());

        // Act
        var races = importer.Import(spellIds);

        // Assert
        var testling = races.Single(r => r.Id == "testling");
        testling.SpellcastingAbility.Should().BeNull();
        testling.SpellcastingAbilityOptions.Should().Equal("INT", "WIS", "CHA");

        var tiefling = races.Single(r => r.Id == "tiefling_2024");
        tiefling.SpellcastingAbilityOptions.Should().BeEmpty();
        tiefling.Subraces.Should().ContainSingle().Which.SpellcastingAbilityOptions.Should().Equal("INT", "WIS", "CHA");
    }

    [Fact]
    public async Task Import_AnAbilityToPickForASpellPickTheAppDoesNotAskFor_IsLeftOut()
    {
        // Arrange - a Khoravar's cantrip from any of three lists, so there is nothing to cast
        const string Races = """
            {"race": [{
                "name": "Testling", "source": "PHB", "size": ["M"], "speed": 30,
                "additionalSpells": [{
                    "ability": {"choose": ["int", "wis", "cha"]},
                    "known": {"1": {"_": [{"choose": "level=0|class=Cleric;Druid;Wizard"}]}}
                }]
            }]}
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);
        var importer = new RaceImporter(folder.Source(), new EntryRenderer((_, _) => null), await folder.ProficienciesAsync());

        // Act
        var race = importer.Import(new Dictionary<string, string>()).Single();

        // Assert
        race.Spells.Should().BeEmpty();
        race.SpellChoice.Should().BeNull();
        race.SpellcastingAbilityOptions.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_AnOriginFeatPick_IsAFeatChoiceOfThatCategory()
    {
        // Arrange - a 2024 human's Origin feat; a feat the race names is noted and left out
        const string Races = """
            {"race": [{
                "name": "Human", "source": "XPHB", "edition": "one", "size": ["M"], "speed": 30,
                "feats": [{"anyFromCategory": {"category": ["O"], "count": 1}, "test feat|xphb": true}]
            }]}
            """;
        using var folder = new FiveEToolsFolder().With("races.json", Races);
        var importer = new RaceImporter(folder.Source(), new EntryRenderer((_, _) => null), await folder.ProficienciesAsync());

        // Act
        var race = importer.Import(new Dictionary<string, string>()).Single();

        // Assert
        race.FeatChoiceCount.Should().Be(1);
        race.FeatChoiceCategory.Should().Be("Origin");
        importer.SkippedChoices.Should().Equal("human_2024: feat test feat|xphb true");
    }

    private static async Task<List<RaceSeedRow>> ImportAsync(FiveEToolsFolder folder) =>
        new RaceImporter(folder.Source(), new EntryRenderer((_, _) => null), await folder.ProficienciesAsync()).Import(new Dictionary<string, string>());

    private static RaceImporter.AbilityChoiceRow AbilityChoice(string race, bool lineageRules) =>
        RaceImporter.AbilityChoice([Entry(race)], lineageRules, _ => { });

    private static JsonObject Entry(string json) => JsonNode.Parse(json)!.AsObject();
}
