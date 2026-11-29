using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

public sealed class ProficiencyIndexTests : IDisposable
{
    private readonly FiveEToolsFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("athletics", "athletics")]
    [InlineData("Thieves' Tools", "thieves-tools")]
    [InlineData("light", "light-armor")]
    [InlineData("shield", "shields")]
    [InlineData("martial", "martial-weapons")]
    [InlineData("{@item longsword|phb|longswords}", "longswords")]
    public async Task IdOf_ANameOrCategory_IsItsId(string name, string expected)
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var id = proficiencies.IdOf(name);

        // Assert
        id.Should().Be(expected);
        proficiencies.Unknown.Should().BeEmpty();
    }

    [Fact]
    public async Task IdOf_ANameWithNoId_IsNullAndNoted()
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var id = proficiencies.IdOf("{@item glaive|phb}");

        // Assert - reported at the end of the run rather than dropped
        id.Should().BeNull();
        proficiencies.Unknown.Should().Equal("glaive");
    }

    [Theory]
    [InlineData("longsword|phb", "longswords")]
    [InlineData("thieves' tools|phb", "thieves-tools")]
    public async Task IdOfItem_AnItemAndItsBook_IsItsIdInTheSingularOrPlural(string key, string expected)
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var id = proficiencies.IdOfItem(key);

        // Assert
        id.Should().Be(expected);
    }

    [Theory]
    [InlineData("anyMusicalInstrument")]
    [InlineData("musical instrument")]
    public async Task IdsOfKind_AKindOfTool_IsEveryToolOfIt(string key)
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var ids = proficiencies.IdsOfKind(key);

        // Assert
        ids.Should().Equal("flute", "lute");
        ProficiencyIndex.IsKind(key).Should().BeTrue();
    }

    [Fact]
    public async Task IdsOfKind_OneTool_IsNull()
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var ids = proficiencies.IdsOfKind("thieves' tools");

        // Assert
        ids.Should().BeNull();
        ProficiencyIndex.IsKind("thieves' tools").Should().BeFalse();
    }

    [Fact]
    public async Task SkillsAndTools_AreEverySkillAndToolButNoArmourOrWeapon()
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var skills = proficiencies.Skills.Select(p => p.Id).Order(StringComparer.Ordinal);
        var skillsAndTools = proficiencies.SkillsAndTools.Select(p => p.Id).Order(StringComparer.Ordinal);

        // Assert
        skills.Should().Equal(FiveEToolsFolder.SkillIds);
        skillsAndTools.Should().Equal(FiveEToolsFolder.SkillAndToolIds);
    }
}
