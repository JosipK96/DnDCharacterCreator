using CharacterCreatorApp.Domain.DomainModels.Feats;
using CharacterCreatorApp.Domain.ValueObjects;
using CharacterCreatorApp.Infrastructure.Persistence.Seed.Rows;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>feats.json and optionalfeatures.json as 5etools writes them, cut down to what each rule reads; no book text.</summary>
[Collection(ImporterRun.Name)]
public sealed class FeatImporterTests : IDisposable
{
    private readonly FiveEToolsFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Import_AFeatInBothEditions_HasItsEditionInEachId()
    {
        // Arrange - a feat with a category is from a 2024 book; no 2014 feat has one
        WithFeats(
            """{"name": "Test Alert", "source": "PHB"}""",
            """{"name": "Test Alert", "source": "XPHB", "category": "O"}""",
            """{"name": "Test Tough", "source": "PHB", "repeatable": true}""");
        var importer = await ImporterAsync();

        // Act
        var feats = importer.Import(new Dictionary<string, string>(), new RaceNames());

        // Assert
        feats.Select(f => (f.Id, f.Edition, f.Category, f.IsRepeatable)).Should().Equal(
            ("test_alert_2014", RulesEdition.Edition2014, null, false),
            ("test_alert_2024", RulesEdition.Edition2024, "Origin", false),
            ("test_tough", RulesEdition.Edition2014, null, true));
        importer.IdsByKey.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["Test Alert|PHB"] = "test_alert_2014",
            ["Test Alert|XPHB"] = "test_alert_2024",
            ["Test Tough|PHB"] = "test_tough",
        });
    }

    [Fact]
    public async Task Import_ACategoryWithNoName_IsKeptAsItsCodeAndNoted()
    {
        // Arrange
        WithFeats("""{"name": "Test Oddity", "source": "XPHB", "category": "ZZ"}""");
        var importer = await ImporterAsync();

        // Act
        var feat = importer.Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.Category.Should().Be("ZZ");
        importer.UnknownCategories.Should().Equal("ZZ");
    }

    [Fact]
    public async Task Import_The2014FightingStyles_AreFeatsOfTheirClasses()
    {
        // Arrange - Tasha's styles are optional class features, which are left out
        WithFeats(
            """{"name": "Test Archery", "source": "XPHB", "category": "FS"}""",
            """{"name": "Test Blessed Warrior", "source": "XPHB", "category": ["FS:P"]}""");
        const string OptionalFeatures = """
            {"optionalfeature": [
                {"name": "Test Archery", "source": "PHB", "featureType": ["FS:F", "FS:R"]},
                {"name": "Test Unarmed", "source": "TCE", "featureType": ["FS:F"]},
                {"name": "Test Invocation", "source": "PHB", "featureType": ["EI"]}
            ]}
            """;
        _folder.With("optionalfeatures.json", OptionalFeatures);

        // Act
        var feats = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames());

        // Assert - the paladin's and ranger's own 2024 styles name their class only in words
        feats.Select(f => (f.Id, f.Category, string.Join(",", f.Prerequisites.ClassIds), string.Join(",", f.Prerequisites.Features))).Should().Equal(
            ("test_archery_2014", "Fighting Style", "fighter,ranger", "Fighting Style"),
            ("test_archery_2024", "Fighting Style", string.Empty, string.Empty),
            ("test_blessed_warrior", "Fighting Style", "paladin-2024", "Fighting Style"));
    }

    [Theory]
    [InlineData("""[{"choose": {"from": ["str", "dex"], "amount": 1}}]""", new[] { "STR", "DEX" }, 1, 20)]
    [InlineData("""[{"cha": 1}]""", new[] { "CHA" }, 1, 20)]
    [InlineData("""[{"choose": {"from": ["str", "dex", "con", "int", "wis", "cha"], "count": 2}}, {"choose": {"from": ["str", "dex", "con", "int", "wis", "cha"], "amount": 2}}]""", new[] { "STR", "DEX", "CON", "INT", "WIS", "CHA" }, 2, 20)]
    [InlineData("""[{"choose": {"from": ["con", "wis"]}, "max": 30}]""", new[] { "CON", "WIS" }, 1, 30)]
    public async Task Import_AnAbilityIncrease_IsItsOptionsPointsAndCap(string ability, string[] options, int points, int maximum)
    {
        // Arrange - the 2024 Ability Score Improvement's +2 to one or +1 to two is one choice; an Epic Boon's cap is 30
        WithFeats($$"""{"name": "Test Feat", "source": "XPHB", "category": "G", "ability": {{ability}}}""");

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.AbilityIncrease.Should().BeEquivalentTo(new FeatAbilityIncrease { Options = [.. options], Points = points, Maximum = maximum });
    }

    [Theory]
    [InlineData("""[{"str": 1, "dex": 1}]""")]
    [InlineData("""[{"str": 1}, {"choose": {"from": ["dex", "con"]}}]""")]
    [InlineData("""[{"choose": {"from": ["str", "dex"], "count": 2}}]""")]
    public async Task Import_AnAbilityIncreaseOneChoiceCannotHold_IsLeftOutAndNoted(string ability)
    {
        // Arrange
        WithFeats($$"""{"name": "Test Feat", "source": "XPHB", "category": "G", "ability": {{ability}}}""");
        var importer = await ImporterAsync();

        // Act
        var feat = importer.Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.AbilityIncrease.Should().BeNull();
        importer.SkippedAbilityIncreases.Should().ContainSingle().Which.Should().StartWith("Test Feat (XPHB): ");
    }

    [Fact]
    public async Task Import_ANamedProficiencyOrLanguage_IsGranted()
    {
        // Arrange
        WithFeats("""
            {
                "name": "Test Feat", "source": "PHB",
                "skillProficiencies": [{"athletics": true}], "armorProficiencies": [{"light": true, "shield": true}],
                "toolProficiencies": [{"thieves' tools": true}], "languageProficiencies": [{"sylvan": true, "anyStandard": 1}]
            }
            """);

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.GrantedProficiencyIds.Should().Equal("athletics", "thieves-tools", "light-armor", "shields");
        feat.GrantedLanguageIds.Should().Equal("sylvan");
        feat.Choice.Should().BeNull();
    }

    [Theory]
    [InlineData("""{"name": "Test Feat", "source": "PHB", "skillToolLanguageProficiencies": [{"choose": [{"from": ["anySkill", "anyTool"], "count": 3}]}]}""", FeatChoice.SkillsTools, 3)]
    [InlineData("""{"name": "Test Feat", "source": "PHB", "skillProficiencies": [{"any": 1}]}""", FeatChoice.Skills, 1)]
    public async Task Import_AnyOfAKind_IsAChoiceOfAllOfThem(string featJson, string type, int count)
    {
        // Arrange - Skilled's three skills or tools; Skill Expert's one skill
        WithFeats(featJson);

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        var options = type == FeatChoice.Skills ? FiveEToolsFolder.SkillIds : FiveEToolsFolder.SkillAndToolIds;
        feat.Choice.Should().BeEquivalentTo(new FeatChoice { Type = type, Count = count, Options = options });
    }

    [Theory]
    [InlineData("""[{"anyProficientSkill": 1}]""", 1)]
    // Aberrant Anatomy's Perception is fixed, not picked
    [InlineData("""[{"perception": true}]""", 0)]
    public async Task Import_Expertise_CountsOnlyWhatThePlayerPicks(string expertise, int expected)
    {
        // Arrange
        WithFeats($$"""{"name": "Test Feat", "source": "PHB", "expertise": {{expertise}}}""");

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.ExpertiseCount.Should().Be(expected);
    }

    [Fact]
    public async Task Import_ExpertiseInANamedSkill_IsGivenWithoutAPick()
    {
        // Arrange - Aberrant Anatomy's Perception
        WithFeats("""{"name": "Test Feat", "source": "PHB", "skillProficiencies": [{"perception": true}], "expertise": [{"perception": true}]}""");

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.GrantedExpertiseIds.Should().Equal("perception");
        feat.ExpertiseCount.Should().Be(0);
    }

    [Theory]
    // The 2024 Keen Mind's wording; Skill Expert's expertise is a pick of its own
    [InlineData("If you lack proficiency in the chosen skill, you gain proficiency in it, and if you already have proficiency in it, you gain {@variantrule Expertise|XPHB} in it.", true)]
    [InlineData("Choose one skill.", false)]
    public async Task Import_ASkillPickThatBecomesExpertiseWhenKnown_IsMarked(string text, bool expected)
    {
        // Arrange
        WithFeats($$$"""{"name": "Test Feat", "source": "PHB", "skillProficiencies": [{"choose": {"from": ["insight", "perception"]}}], "entries": ["{{{text}}}"]}""");

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.Choice!.ExpertiseWhenProficient.Should().Be(expected);
    }

    [Fact]
    public async Task Import_AChoiceFromAList_IsThatList()
    {
        // Arrange
        WithFeats("""{"name": "Test Feat", "source": "PHB", "skillProficiencies": [{"choose": {"from": ["insight", "perception"], "count": 1}}]}""");

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.Choice.Should().BeEquivalentTo(new FeatChoice { Type = FeatChoice.Skills, Count = 1, Options = ["insight", "perception"] });
    }

    [Fact]
    public async Task Import_ASavingThrowChoice_IsTheAbilitiesItCanBe()
    {
        // Arrange - Resilient
        WithFeats("""{"name": "Test Feat", "source": "PHB", "savingThrowProficiencies": [{"choose": {"from": ["str", "dex"]}}]}""");

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.Choice.Should().BeEquivalentTo(new FeatChoice { Type = FeatChoice.SavingThrow, Count = 1, Options = ["STR", "DEX"] });
    }

    [Fact]
    public async Task Import_TheSpellsAFeatAlwaysGives_AreGrantedAndTheRestNotedOrCounted()
    {
        // Arrange - a named block is one option of a choice, which SpellChoice holds
        WithFeats("""
            {
                "name": "Test Touched", "source": "PHB",
                "additionalSpells": [
                    {"innate": {"_": {"daily": {"1": ["test step"]}}}, "known": {"_": ["no such spell", {"choose": "level=1|school=D"}, {"all": "level=0|class=Wizard"}]}},
                    {"name": "Test Option", "known": {"_": ["test glow"]}}
                ]
            }
            """);
        var importer = await ImporterAsync();
        var spellIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["test step|PHB"] = "test_step", ["test glow|PHB"] = "test_glow" };

        // Act
        var feat = importer.Import(spellIds, new RaceNames()).Single();

        // Assert
        feat.GrantedSpellIds.Should().Equal("test_step");
        importer.UnresolvedSpells.Should().Equal("Test Touched: no such spell");
        importer.SkippedPicks.Should().Be(1);
    }

    [Fact]
    public async Task Import_AFeatGivingAPickFromOneClassList_HasASpellChoice()
    {
        // Arrange - the 2024 Magic Initiate's lists, one named block each
        WithFeats("""
            {
                "name": "Test Initiate", "source": "XPHB", "category": "O",
                "additionalSpells": [
                    {"name": "Cleric Spells", "ability": {"choose": ["int", "wis", "cha"]}, "known": {"_": [{"choose": "level=0|class=Cleric", "count": 2}, {"choose": "level=1|class=Cleric"}]}},
                    {"name": "Wizard Spells", "ability": {"choose": ["int", "wis", "cha"]}, "known": {"_": [{"choose": "level=0|class=Wizard", "count": 2}, {"choose": "level=1|class=Wizard"}]}}
                ]
            }
            """);

        // Act
        var feat = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames()).Single();

        // Assert
        feat.SpellChoice.Should().BeEquivalentTo(new { ClassIds = new[] { "cleric-2024", "wizard-2024" }, Cantrips = 2, FirstLevelSpells = 1, AbilityOptions = new[] { "INT", "WIS", "CHA" } });
    }

    [Fact]
    public async Task Import_AFeatOutsideTheSrd_IsDescribedByItsBookReference()
    {
        // Arrange
        WithFeats(
            """{"name": "Test Closed", "source": "PHB", "page": 165, "entries": ["Invented text for a test."]}""",
            """{"name": "Test Open", "source": "PHB", "srd": true, "entries": ["Invented text for a test."]}""");

        // Act
        var feats = (await ImporterAsync()).Import(new Dictionary<string, string>(), new RaceNames());

        // Assert
        feats.Select(f => (f.Id, f.Description, f.Source)).Should().Equal(
            ("test_closed", "See Player's Handbook (2014), page 165.", "PHB"),
            ("test_open", "Invented text for a test.", "PHB"));
    }

    private async Task<FeatImporter> ImporterAsync() =>
        new(_folder.Source(), new EntryRenderer((_, _) => null), await _folder.ProficienciesAsync());

    // optionalfeatures.json is read for the 2014 Fighting Styles, so every test has one
    private void WithFeats(params string[] feats)
    {
        _folder.With("feats.json", $$"""{"feat": [{{string.Join(", ", feats)}}]}""");

        if (!File.Exists(Path.Combine(_folder.Root, "optionalfeatures.json")))
        {
            _folder.With("optionalfeatures.json", """{"optionalfeature": []}""");
        }
    }
}
