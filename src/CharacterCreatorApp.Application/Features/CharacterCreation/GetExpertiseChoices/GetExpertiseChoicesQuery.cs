using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Application.ReadModels.Proficiencies;
using CharacterCreatorApp.Domain.Common.Results;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.GetExpertiseChoices;

/// <summary>
/// The expertise the draft's class and feats let the player pick. The improvements step asks
/// before it saves, so FeatIds are the feats it has now in place of the draft's, the background's
/// and the Fighting Styles aside, and FeatProficiencyIds the skills picked for feats so far.
/// </summary>
public record GetExpertiseChoicesQuery(Guid DraftId, List<string> FeatIds, List<string> FeatProficiencyIds)
    : IQuery<Response<List<ExpertiseChoiceReadModel>>>;
