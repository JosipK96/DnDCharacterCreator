using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>
/// The texts are the features' sentences from the SRD, as the renderer writes them with the
/// markup taken out.
/// </summary>
public class ClassExpertiseParserTests
{
    [Theory]
    // A 2014 bard's, whose text also says what level 10 gives
    [InlineData("At 3rd level, choose two of your skill proficiencies. Your proficiency bonus is doubled for any ability check you make that uses either of the chosen proficiencies. At 10th level, you can choose another two skill proficiencies to gain this benefit.", 2)]
    [InlineData("You gain Expertise in two of your skill proficiencies of your choice.", 2)]
    // A 2024 ranger's Deft Explorer
    [InlineData("Expertise. Choose one of your skill proficiencies with which you lack Expertise. You gain Expertise in that skill.", 1)]
    public void Parse_AFeatureThatGivesExpertise_CountsItsOwnPicksFromEverySkill(string text, int count)
    {
        // Act
        var grant = ClassExpertiseParser.Parse(3, text);

        // Assert
        grant.Should().NotBeNull();
        (grant!.Level, grant.Count).Should().Be((3, count));
        grant.Options.Should().HaveCount(18).And.NotContain("thieves-tools");
    }

    [Fact]
    public void Parse_The2014Rogues_OffersThievesToolsBesideTheSkills()
    {
        // Act
        var grant = ClassExpertiseParser.Parse(
            1,
            "At 1st level, choose two of your skill proficiencies, or one of your skill proficiencies and your proficiency with thieves' tools. Your proficiency bonus is doubled for any ability check you make that uses either of the chosen proficiencies.");

        // Assert
        grant!.Count.Should().Be(2);
        grant.Options.Should().HaveCount(19).And.Contain("thieves-tools");
    }

    [Fact]
    public void Parse_The2024WizardsScholar_OffersOnlyTheSkillsItNames()
    {
        // Act
        var grant = ClassExpertiseParser.Parse(
            2,
            "While studying magic, you also specialized in another field of study. Choose one of the following skills in which you have proficiency: Arcana, History, Investigation, Medicine, Nature, or Religion. You have Expertise in the chosen skill.");

        // Assert
        grant!.Count.Should().Be(1);
        grant.Options.Should().BeEquivalentTo("arcana", "history", "investigation", "medicine", "nature", "religion");
    }

    [Theory]
    [InlineData("You can add half your proficiency bonus, rounded down, to any ability check you make that doesn't already include your proficiency bonus.")]
    [InlineData("Choose two of your skill proficiencies. You can't roll lower than 10 with them.")]
    [InlineData("You have Expertise in Perception.")]
    public void Parse_AFeatureThatGivesNoExpertiseToPick_IsNull(string text) =>
        ClassExpertiseParser.Parse(1, text).Should().BeNull();
}
