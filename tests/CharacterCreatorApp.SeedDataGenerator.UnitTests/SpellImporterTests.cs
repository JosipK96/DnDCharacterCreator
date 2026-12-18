using System.Text.Json.Nodes;

using CharacterCreatorApp.Domain.ValueObjects;
using CharacterCreatorApp.Infrastructure.Persistence.Seed.Rows;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>Spell files as 5etools writes them, cut down to what each rule reads; no book text.</summary>
[Collection(ImporterRun.Name)]
public sealed class SpellImporterTests : IDisposable
{
    private readonly FiveEToolsFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Import_ASpell_ReadsItsTimeRangeComponentsAndDuration()
    {
        // Arrange
        WithSpells(phb: """
            {
                "name": "Test Ward", "source": "PHB", "page": 211, "level": 2, "school": "A",
                "time": [{"number": 1, "unit": "bonus"}],
                "range": {"type": "point", "distance": {"type": "feet", "amount": 60}},
                "components": {"v": true, "m": "a pinch of invented dust"},
                "duration": [{"type": "timed", "duration": {"type": "minute", "amount": 10}, "concentration": true}],
                "meta": {"ritual": true},
                "entries": ["Invented text for a test."]
            }
            """);

        // Act
        var spell = Import().Spells.Single();

        // Assert - outside the SRD a spell keeps no book text, material wording included
        spell.Should().BeEquivalentTo(new
        {
            Id = "test_ward",
            Name = "Test Ward",
            Source = "PHB",
            Level = 2,
            School = "Abjuration",
            CastingTimeNumber = 1,
            CastingTimeUnit = "bonus",
            RangeType = "point",
            RangeDistanceType = "feet",
            RangeDistanceAmount = 60,
            HasVerbalComponent = true,
            HasSomaticComponent = false,
            HasMaterialComponent = true,
            Material = (string?)null,
            DurationType = "timed",
            DurationAmount = 10,
            DurationUnit = "minute",
            IsConcentration = true,
            IsRitual = true,
            Description = "See Player's Handbook (2014), page 211.",
        });
    }

    [Fact]
    public void Import_AnSrdSpell_KeepsItsTextMaterialAndSrdName()
    {
        // Arrange
        WithSpells(phb: """
            {
                "name": "Test Laughter", "source": "PHB", "srd": "Hideous Test Laughter", "level": 1, "school": "E",
                "components": {"v": true, "s": true, "m": {"text": "a {@item feather|phb}", "cost": 0}},
                "entries": ["Invented text for a test."],
                "entriesHigherLevel": ["Invented higher-level text."]
            }
            """);

        // Act
        var spell = Import().Spells.Single();

        // Assert - with what 5etools leaves out read as the default
        spell.Should().BeEquivalentTo(new
        {
            Id = "test_laughter",
            Name = "Hideous Test Laughter",
            School = "Enchantment",
            CastingTimeNumber = 1,
            CastingTimeUnit = "action",
            RangeType = "special",
            DurationType = "special",
            Material = "a feather",
            Description = "Invented text for a test.\n\nInvented higher-level text.",
        });
        SrdText.KeptIds.Should().Contain("test_laughter");
    }

    [Fact]
    public void Import_A2024BooksSpell_IsASecondSpellWithA2024Id()
    {
        // Arrange
        WithSpells(phb: Spell("Test Bolt", "PHB"), xphb: Spell("Test Bolt", "XPHB"));

        // Act
        var import = Import();

        // Assert - the ids 2014 characters store never change
        import.Spells.Select(s => (s.Id, s.Source)).Should().Equal(("test_bolt", "PHB"), ("test_bolt_2024", "XPHB"));
        import.IdsByKey["test bolt|xphb"].Should().Be("test_bolt_2024");
    }

    [Fact]
    public void Import_ClassLists_AreTheBooksOwnAndTheOnesOtherBooksAdd()
    {
        // Arrange
        const string ClassLists = """
            {"PHB": {"Test Bolt": {
                "class": [{"name": "Wizard", "source": "PHB"}, {"name": "Wizard", "source": "PHB"}],
                "classVariant": [{"name": "Wizard", "source": "XPHB"}, {"name": "Mystic", "source": "UATheMysticClass"}]
            }}}
            """;
        WithSpells(phb: Spell("Test Bolt", "PHB"), sources: ClassLists);
        var importer = new SpellImporter(_folder.Source(), Renderer());

        // Act
        var import = importer.Import([Classes(("wizard", "Wizard", RulesEdition.Edition2014), ("wizard-2024", "Wizard", RulesEdition.Edition2024))]);

        // Assert - a class the app does not have is noted
        import.SpellClasses.Select(r => (r.SpellId, r.ClassId)).Should().Equal(("test_bolt", "wizard"), ("test_bolt", "wizard-2024"));
        importer.UnknownClasses.Should().Equal("Mystic|UATheMysticClass");
    }

    [Fact]
    public void Import_ASubclassesSpells_AreAlwaysPreparedOrAddedToItsList()
    {
        // Arrange
        WithSpells(phb: $"{Spell("Test Bolt", "PHB")}, {Spell("Test Ward", "PHB")}", xphb: Spell("Test Glow", "XPHB"));
        var subclass = Node("""
            {"additionalSpells": [
                {"prepared": {"3": ["test bolt", "test ward|phb"], "5": ["test bolt"]}, "expanded": {"s1": ["test glow|xphb", "test ward"]}},
                {"name": "Test Terrain", "prepared": {"3": ["test glow|xphb"]}}
            ]}
            """);
        var importer = new SpellImporter(_folder.Source(), Renderer());

        // Act
        var rows = importer.Import([Classes(subclasses: ("test-domain", subclass))]).SpellSubclasses;

        // Assert - a spell given twice keeps its always-prepared, earliest grant; an option of a choice is left out
        rows.Select(r => (r.SpellId, r.Level, r.IsAlwaysPrepared)).Should().BeEquivalentTo(
            [("test_bolt", 3, true), ("test_ward", 3, true), ("test_glow_2024", 1, false)]);
        rows.Should().OnlyContain(r => r.SubclassId == "test-domain");
        importer.SkippedChoices.Should().Equal("test-domain: Test Terrain");
    }

    [Fact]
    public void Import_ASubclassGivingEverySpellOfABook_GetsThemAll()
    {
        // Arrange - Chronurgy adds Wildemount's spells to the wizard list
        WithSpells(phb: $"{Spell("Test Bolt", "PHB")}, {Spell("Test Ward", "PHB")}", xphb: Spell("Test Glow", "XPHB"));
        var subclass = Node("""{"additionalSpells": [{"expanded": {"s1": [{"all": "source=PHB"}, {"all": "level=1|class=Wizard"}]}}]}""");

        // Act
        var rows = new SpellImporter(_folder.Source(), Renderer()).Import([Classes(subclasses: ("chronurgy", subclass))]).SpellSubclasses;

        // Assert - a whole class list is the subclass's SpellListClassId, not rows
        rows.Select(r => r.SpellId).Should().BeEquivalentTo("test_bolt", "test_ward");
    }

    [Fact]
    public void Import_ASubclassSpellNotInTheFilesOrAPick_IsNotedOrCounted()
    {
        // Arrange
        WithSpells(phb: Spell("Test Bolt", "PHB"));
        var subclass = Node("""{"additionalSpells": [{"known": {"3": ["no such spell", {"choose": "level=0|class=Wizard"}]}}]}""");
        var importer = new SpellImporter(_folder.Source(), Renderer());

        // Act
        var rows = importer.Import([Classes(subclasses: ("test-path", subclass))]).SpellSubclasses;

        // Assert
        rows.Should().BeEmpty();
        importer.UnresolvedSpells.Should().Equal("test-path: no such spell");
        importer.SkippedPicks.Should().Be(1);
    }

    [Fact]
    public void Import_AClassesPreparedSpells_AreGivenFromTheirLevelAndOnlyThose()
    {
        // Arrange - an option of a choice, an expanded list and a pick are not always prepared
        WithSpells(phb: $"{Spell("Test Bolt", "PHB")}, {Spell("Test Ward", "PHB")}", xphb: Spell("Test Glow", "XPHB"));
        var @class = Node("""
            {"additionalSpells": [
                {"prepared": {"5": ["test ward|phb"], "2": ["test bolt|phb", "test glow|xphb"]}, "expanded": {"1": ["test ward|phb"]}},
                {"name": "Test Choice", "prepared": {"1": ["test bolt|phb"]}},
                {"prepared": {"9": ["no such spell", {"choose": "level=0|class=Wizard"}]}}
            ]}
            """);
        var importer = new SpellImporter(_folder.Source(), Renderer());

        // Act
        var import = importer.Import([ClassWithData("test-class-2024", @class)]);

        // Assert - ordered by level, an unknown spell noted and a pick counted
        import.ClassAlwaysPreparedSpells["test-class-2024"].Select(s => (s.SpellId, s.Level)).Should().Equal(
            ("test_bolt", 2), ("test_glow_2024", 2), ("test_ward", 5));
        importer.UnresolvedSpells.Should().Equal("test-class-2024: no such spell");
        importer.SkippedPicks.Should().Be(1);
    }

    [Fact]
    public void Import_AClassWithoutPreparedSpells_HasNoEntry()
    {
        // Arrange
        WithSpells(phb: Spell("Test Bolt", "PHB"));

        // Act
        var import = new SpellImporter(_folder.Source(), Renderer()).Import([ClassWithData("plain", Node("""{"name": "Plain"}"""))]);

        // Assert
        import.ClassAlwaysPreparedSpells.Should().BeEmpty();
    }

    private static string Spell(string name, string source) =>
        $$"""{"name": "{{name}}", "source": "{{source}}", "level": 1, "school": "V", "entries": ["Invented text for a test."]}""";

    private static ClassImport Classes(params (string Id, string Name, string Edition)[] classes) =>
        new(classes.Select(c => new ClassSeedRow { Id = c.Id, Name = c.Name, Edition = c.Edition, Source = "PHB", HitDie = "1d8" }).ToList(), [], [], [], []);

    private static ClassImport Classes((string Id, JsonObject Data) subclasses) =>
        new([], [], [], new Dictionary<string, JsonObject> { [subclasses.Id] = subclasses.Data }, []);

    private static ClassImport ClassWithData(string id, JsonObject data) =>
        new([], [], [], [], new Dictionary<string, JsonObject> { [id] = data });

    private static EntryRenderer Renderer() => new((_, _) => null);

    private static JsonObject Node(string json) => JsonNode.Parse(json)!.AsObject();

    private SpellImport Import() => new SpellImporter(_folder.Source(), Renderer()).Import([Classes()]);

    private void WithSpells(string phb, string? xphb = null, string sources = "{}")
    {
        _folder
            .With(Path.Combine("spells", "spells-phb.json"), $$"""{"spell": [{{phb}}]}""")
            .With(Path.Combine("spells", "spells-xphb.json"), $$"""{"spell": [{{xphb}}]}""")
            .With(Path.Combine("spells", "sources.json"), sources);
    }
}
