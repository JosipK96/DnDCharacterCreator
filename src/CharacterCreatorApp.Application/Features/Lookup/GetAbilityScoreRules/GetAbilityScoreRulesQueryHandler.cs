using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Application.ReadModels.Characters;
using CharacterCreatorApp.Domain.Common.Results;
using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.Application.Features.Lookup.GetAbilityScoreRules;

public class GetAbilityScoreRulesQueryHandler : IQueryHandler<GetAbilityScoreRulesQuery, Response<AbilityScoreRulesReadModel>>
{
    public Task<Response<AbilityScoreRulesReadModel>> Handle(GetAbilityScoreRulesQuery query, CancellationToken cancellationToken)
    {
        Response<AbilityScoreRulesReadModel> response = new AbilityScoreRulesReadModel
        {
            StandardArray = [.. AbilityScoreMethod.StandardArrayScores],
            PointBuyBudget = AbilityScoreMethod.PointBuyBudget,
            PointBuyCosts = new Dictionary<int, int>(AbilityScoreMethod.PointBuyCosts),
        };

        return Task.FromResult(response);
    }
}