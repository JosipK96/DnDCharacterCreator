using System.Text.Json.Nodes;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

public sealed class ToolChoiceReaderTests : IDisposable
{
    private readonly FiveEToolsFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("anyGamingSet", "1", 1)]
    [InlineData("anyMusicalInstrument", "3", 3)]
    [InlineData("musical instrument", "true", 1)]
    public async Task Read_AKindOfTool_IsThatManyOfEveryToolOfIt(string key, string value, int expectedCount)
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var choice = ToolChoiceReader.Read(key, JsonNode.Parse(value), proficiencies);

        // Assert
        choice!.Count.Should().Be(expectedCount);
        choice.Options.Should().Equal(proficiencies.IdsOfKind(key));
    }

    [Fact]
    public async Task Read_AChooseList_MixesKindsAndTools()
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var choice = ToolChoiceReader.Read("choose", JsonNode.Parse("""{"from": ["musical instrument", "navigator's tools"], "count": 2}"""), proficiencies);

        // Assert
        choice!.Count.Should().Be(2);
        choice.Options.Should().Equal("flute", "lute", "navigators-tools");
    }

    [Fact]
    public async Task Read_OneNamedTool_IsNoPick()
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var choice = ToolChoiceReader.Read("thieves' tools", JsonValue.Create(true), proficiencies);

        // Assert
        choice.Should().BeNull();
    }

    [Fact]
    public async Task ReadAlternatives_OnePickOfEachKind_IsOnePickFromThemAll()
    {
        // Arrange - a monk's artisan's tools or instrument
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var choice = ToolChoiceReader.ReadAlternatives([Entry("""{"anyArtisansTool": 1}"""), Entry("""{"anyMusicalInstrument": 1}""")], proficiencies);

        // Assert
        choice!.Count.Should().Be(1);
        choice.Options.Should().Equal("brewers-supplies", "flute", "lute", "smiths-tools");
    }

    [Theory]
    [InlineData("""{"anyArtisansTool": 1, "anyGamingSet": 1}""", """{"anyMusicalInstrument": 1}""")]
    [InlineData("""{"anyArtisansTool": 1}""", """{"anyMusicalInstrument": 2}""")]
    [InlineData("""{"anyArtisansTool": 1}""", """{"thieves' tools": true}""")]
    public async Task ReadAlternatives_AnEntryThatIsNotOneLikePick_IsNull(string first, string second)
    {
        // Arrange - a House Agent's set of tools per house
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var choice = ToolChoiceReader.ReadAlternatives([Entry(first), Entry(second)], proficiencies);

        // Assert
        choice.Should().BeNull();
    }

    private static JsonObject Entry(string json) => JsonNode.Parse(json)!.AsObject();
}
