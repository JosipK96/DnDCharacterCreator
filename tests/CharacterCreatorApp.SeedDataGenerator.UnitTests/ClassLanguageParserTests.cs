using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>
/// The texts are the features' sentences from the SRD, as the renderer writes them with the
/// markup taken out; those of subclasses outside the SRD are made up in the same wording.
/// </summary>
public class ClassLanguageParserTests
{
    [Theory]
    [InlineData("You know Druidic, the secret language of druids. You and others who know this language automatically spot such a message.", "Druidic", 0)]
    [InlineData("During your rogue training you learned thieves' cant, a secret mix of dialect, jargon, and code. Only another creature that knows thieves' cant understands such messages.", "Thieves' Cant", 0)]
    [InlineData("You know Thieves' Cant and one other language of your choice, which you choose from the language tables in chapter 2.", "Thieves' Cant", 1)]
    [InlineData("Languages. You know two languages of your choice from the language tables in chapter 2.", null, 2)]
    [InlineData("At 6th level, you choose one additional favored enemy, as well as an associated language. Your choice should reflect the types of monsters you have encountered on your adventures.", null, 1)]
    public void Parse_AFeatureThatGivesLanguages_ReadsItsNamesAndPicks(string text, string? named, int choices)
    {
        // Act
        var grant = ClassLanguageParser.Parse(6, text);

        // Assert
        grant.Should().BeEquivalentTo(new { Level = 6, Languages = named is null ? Array.Empty<string>() : [named], ChoiceCount = choices });
    }

    [Fact]
    public void Parse_TheRangersFirstFavoredEnemy_CountsOnlyThePickMadeThen()
    {
        // Arrange - the same text says the later picks are coming
        const string text = "When you gain this feature, you also learn one language of your choice that is spoken by your favored enemies, if they speak one at all. "
            + "You choose one additional favored enemy, as well as an associated language, at 6th and 14th level.";

        // Act
        var grant = ClassLanguageParser.Parse(1, text);

        // Assert
        grant!.ChoiceCount.Should().Be(1);
    }

    [Theory]
    [InlineData("You learn to speak, read, and write Sylvan.", "Sylvan", 0, false)]
    [InlineData("You can speak, read, and write Primordial.", "Primordial", 0, false)]
    [InlineData("You gain a tool, and you learn to speak, read, and write Giant.", "Giant", 0, false)]
    [InlineData("You learn Druidic and one cantrip from the Druid spell list.", "Druidic", 0, false)]
    [InlineData("You learn to speak, read, and write Draconic or one other language of your choice.", null, 1, false)]
    [InlineData("You learn to speak, read, and write Giant or one other language of your choice if you already know Giant.", "Giant", 0, true)]
    [InlineData("You learn one language from the language tables in some book.", null, 1, false)]
    [InlineData("You also learn two languages of your choice.", null, 2, false)]
    public void Parse_ASubclassFeatureThatGivesLanguages_ReadsItsNamesPicksAndReplacement(string text, string? named, int choices, bool isReplaced)
    {
        // Act
        var grant = ClassLanguageParser.Parse(3, text);

        // Assert
        grant.Should().BeEquivalentTo(
            new { Level = 3, Languages = named is null ? Array.Empty<string>() : [named], ChoiceCount = choices, ReplacedWhenKnown = isReplaced });
    }

    [Theory]
    [InlineData("You gain a skill. Alternatively, you learn one language of your choice.")]
    [InlineData("When you finish a rest, you can replace a language learned from this benefit with another language you have heard.")]
    [InlineData("You understand all spoken languages. Moreover, any creature that can understand a language can understand what you say.")]
    [InlineData("You can use a druidic focus as a spellcasting focus for your druid spells.")]
    [InlineData("You retain your personality; class features; languages; and feats.")]
    public void Parse_AFeatureThatGivesNoLanguage_IsNull(string text) =>
        ClassLanguageParser.Parse(1, text).Should().BeNull();
}
