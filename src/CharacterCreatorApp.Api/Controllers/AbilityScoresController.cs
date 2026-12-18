using CharacterCreatorApp.Api.Infrastructure.ApiProblemDetails;
using CharacterCreatorApp.Api.Mapping;
using CharacterCreatorApp.Application.Features.Lookup.GetAbilityScoreRules;
using CharacterCreatorApp.Contracts.Responses.Characters;

using MediatR;

using Microsoft.AspNetCore.Mvc;

namespace CharacterCreatorApp.Api.Controllers;

[Route("api/ability-scores")]
public class AbilityScoresController(ISender sender) : ApiController
{
    private readonly ISender _sender = sender;

    /// <summary>The standard array, and point buy's budget and costs; the same in both editions.</summary>
    [HttpGet("rules")]
    [ProducesResponseType(typeof(AbilityScoreRulesApiResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRules(CancellationToken cancellationToken)
    {
        var response = await _sender.Send(new GetAbilityScoreRulesQuery(), cancellationToken);

        return OkOrProblem(response, rules => rules.ToResponse());
    }
}