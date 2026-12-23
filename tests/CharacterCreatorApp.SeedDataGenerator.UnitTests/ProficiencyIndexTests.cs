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
    }

    [Theory]
    [InlineData("anyGamingSet", true)]
    [InlineData("gaming set", true)]
    [InlineData("thieves' tools", false)]
    public void IsKind_IsWhetherTheNameIsAKindOfToolRatherThanOne(string name, bool expected)
    {
        // Act
        var isKind = ProficiencyIndex.IsKind(name);

        // Assert
        isKind.Should().Be(expected);
    }

    [Theory]
    [InlineData("the Smith's Tools and thieves' tools", "smiths-tools,thieves-tools")]
    [InlineData("Martial Ranged weapons", "martial-ranged-weapons")]
    [InlineData("Martial weapons and Martial Ranged weapons", "martial-ranged-weapons,martial-weapons")]
    [InlineData("a Gaming Set (playing cards)", "playing-cards")]
    [InlineData("insightful words", "")]
    public async Task IdsNamedIn_ASentence_AreTheProficienciesItNames(string text, string expected)
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var ids = proficiencies.IdsNamedIn(text);

        // Assert
        ids.Should().Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task Skills_AreEverySkill()
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var skills = proficiencies.Skills.Select(p => p.Id).Order(StringComparer.Ordinal);

        // Assert
        skills.Should().Equal(FiveEToolsFolder.SkillIds);
    }

    [Fact]
    public async Task SkillsAndTools_AreEverySkillAndToolButNoArmourOrWeapon()
    {
        // Arrange
        var proficiencies = await _folder.ProficienciesAsync();

        // Act
        var skillsAndTools = proficiencies.SkillsAndTools.Select(p => p.Id).Order(StringComparer.Ordinal);

        // Assert
        skillsAndTools.Should().Equal(FiveEToolsFolder.SkillAndToolIds);
    }
}
