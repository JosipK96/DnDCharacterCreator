using CharacterCreatorApp.Domain.DomainModels.Feats;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

namespace CharacterCreatorApp.Domain.UnitTests;

public class FeatCategoryTests
{
    [Theory]
    [InlineData(RulesEdition.Edition2014, null, "Alert", true)]
    [InlineData(RulesEdition.Edition2014, FeatCategory.FightingStyle, "Archery", false)]
    [InlineData(RulesEdition.Edition2024, FeatCategory.FightingStyle, "Archery", true)]
    [InlineData(RulesEdition.Edition2024, "General", "Grappler", true)]
    [InlineData(RulesEdition.Edition2024, "General", FeatCategory.AbilityScoreImprovementName, false)]
    public void CanBeTakenForImprovement_KeepsOutThe2014FightingStylesAndTheImprovementFeat(string edition, string? category, string name, bool expected)
    {
        // Act
        var allowed = FeatCategory.CanBeTakenForImprovement(edition, category, name);

        // Assert
        allowed.Should().Be(expected);
    }
}
