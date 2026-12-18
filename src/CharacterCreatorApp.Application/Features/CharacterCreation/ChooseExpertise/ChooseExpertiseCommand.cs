using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Domain.Common.Results;
using CharacterCreatorApp.Domain.DomainModels.Characters;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.ChooseExpertise;

/// <summary>The proficiencies picked for expertise, one pick for the class and for each feat that gives some.</summary>
public record ChooseExpertiseCommand(Guid DraftId, List<ExpertisePick> Picks) : ICommand<Response>;
