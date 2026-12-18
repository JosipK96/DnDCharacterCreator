using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Application.ReadModels.Characters;
using CharacterCreatorApp.Domain.Common.Results;

namespace CharacterCreatorApp.Application.Features.Lookup.GetAbilityScoreRules;

/// <summary>The rules for generating base ability scores: the standard array and point buy.</summary>
public record GetAbilityScoreRulesQuery : IQuery<Response<AbilityScoreRulesReadModel>>;