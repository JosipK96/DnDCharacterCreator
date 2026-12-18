using CharacterCreatorApp.Application.Features.Lookup.GetAbilityScoreRules;

using FluentAssertions;

namespace CharacterCreatorApp.Application.UnitTests.Handlers;

public class GetAbilityScoreRulesQueryHandlerTests
{
    [Fact]
    public async Task Handle_ReturnsTheStandardArrayAndPointBuyAsTheRulesGiveThem()
    {
        // Arrange
        var sut = new GetAbilityScoreRulesQueryHandler();

        // Act
        var result = await sut.Handle(new GetAbilityScoreRulesQuery(), TestContext.Current.CancellationToken);

        // Assert - the 5e rules: 27 points, 8 to 15, 9 for a 15, 7 for a 14 and 1 a point from 9 to 13
        result.IsSuccess.Should().BeTrue();
        result.Value.StandardArray.Should().Equal(15, 14, 13, 12, 10, 8);
        result.Value.PointBuyBudget.Should().Be(27);
        result.Value.PointBuyCosts.Should().Equal(new Dictionary<int, int>
        {
            [8] = 0, [9] = 1, [10] = 2, [11] = 3, [12] = 4, [13] = 5, [14] = 7, [15] = 9,
        });
    }
}
