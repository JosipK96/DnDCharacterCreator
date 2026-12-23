using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>backgrounds.json as 5etools writes it, cut down to what each rule reads; no book text.</summary>
[Collection(ImporterRun.Name)]
public sealed class BackgroundImporterTests : IDisposable
{
    private readonly FiveEToolsFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Import_A2014Background_ReadsItsProficienciesLanguagesAndFeature()
    {
        // Arrange - a gaming set named "true" is a kind of tool, one of the player's choice
        WithBackgrounds("""
            {
                "name": "Test Acolyte", "source": "PHB", "page": 127,
                "skillProficiencies": [{"insight": true, "arcana": true}],
                "toolProficiencies": [{"thieves' tools": true, "gaming set": true}],
                "languageProficiencies": [{"dwarvish": true, "anyStandard": 2}],
                "entries": [
                    {"type": "entries", "name": "Test Equipment", "entries": ["Invented."]},
                    {"type": "entries", "name": "Feature: Test Shelter", "data": {"isFeature": true}, "entries": ["Invented."]}
                ]
            }
            """);

        // Act
        var import = (await ImporterAsync()).Import(new Dictionary<string, string>());

        // Assert
        import.Backgrounds.Single().Should().BeEquivalentTo(new
        {
            Id = "test_acolyte",
            Name = "Test Acolyte",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            ProficiencyIds = new[] { "insight", "arcana", "thieves-tools" },
            Languages = new[] { "dwarvish", "any", "any" },
            AbilityScoreOptions = Array.Empty<string>(),
            FeatId = (string?)null,
            FeatureId = "test_acolyte_test_shelter",
        });
        import.Backgrounds.Single().ToolChoices.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Count = 1, Options = new[] { "dice-set", "playing-cards" } });
        import.Features.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            Id = "test_acolyte_test_shelter",
            Name = "Test Shelter",
            Description = "See Player's Handbook (2014), page 127.",
            Level = 0,
            Type = "background",
        });
    }

    [Fact]
    public async Task Import_A2024Background_ReadsItsAbilitiesAndFeat()
    {
        // Arrange - the 2024 rules give Common and two standard languages, which the app keeps on the background
        WithBackgrounds("""
            {
                "name": "Test Sage", "source": "XPHB", "edition": "one",
                "ability": [{"choose": {"weighted": {"from": ["con", "int", "wis"], "weights": [2, 1]}}}, {"choose": {"weighted": {"from": ["con", "int", "wis"], "weights": [1, 1, 1]}}}],
                "feats": [{"test initiate; wizard|xphb": true}]
            }
            """);
        var featIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Test Initiate|XPHB"] = "test_initiate_2024" };

        // Act
        var background = (await ImporterAsync()).Import(featIds).Backgrounds.Single();

        // Assert
        background.Should().BeEquivalentTo(new
        {
            Id = "test_sage_2024",
            Edition = RulesEdition.Edition2024,
            Languages = new[] { "common", "any", "any" },
            AbilityScoreOptions = new[] { "CON", "INT", "WIS" },
            FeatId = "test_initiate_2024",
            FeatSpellListClassId = "wizard-2024",
            FeatChoiceCategory = (string?)null,
            FeatureId = (string?)null,
        });
    }

    [Fact]
    public async Task Import_AFeatNotInTheFeatFile_IsNoted()
    {
        // Arrange - a 2014 feat reference leaves out its book, the Player's Handbook
        WithBackgrounds("""{"name": "Test Guard", "source": "PHB", "feats": [{"test tough": true}]}""");
        var importer = await ImporterAsync();

        // Act
        var background = importer.Import(new Dictionary<string, string>()).Backgrounds.Single();

        // Assert
        background.FeatId.Should().BeNull();
        background.FeatSpellListClassId.Should().BeNull();
        importer.UnresolvedFeats.Should().Equal("test_guard: test tough");
    }

    [Fact]
    public async Task Import_AFeatPickedFromACategory_IsThatCategoryAndNoFeat()
    {
        // Arrange - a Mist Wanderer's Dark Gift
        WithBackgrounds("""{"name": "Test Wanderer", "source": "PHB", "feats": [{"anyFromCategory": {"category": ["DG"], "count": 1}}]}""");

        // Act
        var background = (await ImporterAsync()).Import(new Dictionary<string, string>()).Backgrounds.Single();

        // Assert
        background.FeatChoiceCategory.Should().Be("Dark Gift");
        background.FeatId.Should().BeNull();
    }

    [Fact]
    public async Task Import_ChoicesTheAppDoesNotAskFor_AreNotedAndLeftOut()
    {
        // Arrange - a skill pick, and a House Agent's set of tools per house
        WithBackgrounds(
            """{"name": "Test Agent", "source": "PHB", "skillProficiencies": [{"choose": {"from": ["insight", "arcana"]}}], "toolProficiencies": [{"anyGamingSet": 1}, {"anyArtisansTool": 1}]}""",
            """{"name": "Test Pilot", "source": "PHB", "toolProficiencies": [{"vehicles (land)": 1}]}""");
        var importer = await ImporterAsync();

        // Act
        var backgrounds = importer.Import(new Dictionary<string, string>()).Backgrounds;

        // Assert
        backgrounds.Should().OnlyContain(b => b.ProficiencyIds.Count == 0 && b.ToolChoices.Count == 0);
        importer.SkippedChoices.Should().Equal("test_agent: choose", "test_agent: one of 2 sets of tools", "test_pilot: vehicles (land)");
    }

    [Fact]
    public async Task Import_ACopyForAnotherBook_IsLeftOutAndTheRestAreInEditionAndNameOrder()
    {
        // Arrange
        WithBackgrounds(
            """{"name": "Test Sage", "source": "XPHB", "edition": "one"}""",
            """{"name": "Test Sage", "source": "PHB"}""",
            """{"name": "Test Knight", "source": "PHB", "_copy": {"name": "Test Sage", "source": "PHB"}}""",
            """{"name": "Test Acolyte", "source": "PHB"}""");

        // Act
        var backgrounds = (await ImporterAsync()).Import(new Dictionary<string, string>()).Backgrounds;

        // Assert
        backgrounds.Select(b => b.Id).Should().Equal("test_acolyte", "test_sage", "test_sage_2024");
    }

    private async Task<BackgroundImporter> ImporterAsync() =>
        new(_folder.Source(), new EntryRenderer((_, _) => null), await _folder.ProficienciesAsync());

    private void WithBackgrounds(params string[] backgrounds) =>
        _folder.With("backgrounds.json", $$"""{"background": [{{string.Join(", ", backgrounds)}}]}""");
}
