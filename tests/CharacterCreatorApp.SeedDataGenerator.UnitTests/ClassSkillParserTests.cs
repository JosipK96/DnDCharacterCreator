using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>
/// The texts are the features' sentences from the SRD, as the renderer writes them with the
/// markup taken out.
/// </summary>
public class ClassSkillParserTests
{
    [Fact]
    public void Parse_The2024BarbariansPrimalKnowledge_AddsOneSkillFromItsLevel()
    {
        // Act
        var grant = ClassSkillParser.Parse(
            3,
            "You gain proficiency in another skill of your choice from the skill list available to Barbarians at level 1. In addition, while your Rage is active, you can channel primal power when you attempt certain tasks; whenever you make an ability check using one of the following skills, you can make it as a Strength check even if it normally uses a different ability: Acrobatics, Intimidation, Perception, Stealth, or Survival.");

        // Assert
        grant.Should().NotBeNull();
        (grant!.Level, grant.Count).Should().Be((3, 1));
    }

    [Theory]
    // A 2014 rogue's Expertise, which picks among skills the character has
    [InlineData("At 1st level, choose two of your skill proficiencies, or one of your skill proficiencies and your proficiency with thieves' tools. Your proficiency bonus is doubled for any ability check you make that uses either of the chosen proficiencies.")]
    // A 2014 Lore bard's, a subclass's own (SubclassProficiencyParser)
    [InlineData("When you join the College of Lore at 3rd level, you gain proficiency with three skills of your choice.")]
    // A 2024 barbarian's Rage, which names skills but gives none
    [InlineData("You have Advantage on Strength checks and Strength saving throws.")]
    public void Parse_AFeatureThatAddsNoSkillFromTheClassList_GivesNothing(string text)
    {
        // Act
        var grant = ClassSkillParser.Parse(3, text);

        // Assert
        grant.Should().BeNull();
    }
}
