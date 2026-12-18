using CharacterCreatorApp.Application.ReadModels.Characters;
using CharacterCreatorApp.Contracts.Responses.Characters;

namespace CharacterCreatorApp.Api.Mapping;

public static class AbilityScoreRulesMappings
{
    public static AbilityScoreRulesApiResponse ToResponse(this AbilityScoreRulesReadModel rules) => new(
        StandardArray: rules.StandardArray,
        PointBuyBudget: rules.PointBuyBudget,
        PointBuyCosts: rules.PointBuyCosts);
}