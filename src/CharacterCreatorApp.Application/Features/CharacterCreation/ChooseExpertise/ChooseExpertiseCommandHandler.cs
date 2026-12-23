using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Errors;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Finalizing;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Loaders;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Domain.Common.Results;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.ChooseExpertise;

/// <summary>
/// Saves the expertise picked in the improvements step, after its feats: the draft's feats and
/// their skill picks say what is owed and what it may be picked from.
/// </summary>
public class ChooseExpertiseCommandHandler(
    ICharacterDraftRepository characterDraftRepository,
    IRaceRepository raceRepository,
    IClassRepository classRepository,
    IBackgroundRepository backgroundRepository,
    IFeatRepository featRepository,
    IUserContext userContext,
    IUnitOfWork unitOfWork) : ICommandHandler<ChooseExpertiseCommand, Response>
{
    private readonly ICharacterDraftRepository _characterDraftRepository = characterDraftRepository;
    private readonly DraftSelectionsLoader _selections = new(raceRepository, classRepository, backgroundRepository);
    private readonly IFeatRepository _featRepository = featRepository;
    private readonly IUserContext _userContext = userContext;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;

    public async Task<Response> Handle(ChooseExpertiseCommand command, CancellationToken cancellationToken)
    {
        var draft = await _characterDraftRepository.GetByIdForUpdateAsync(command.DraftId, _userContext.UserId, cancellationToken);

        if (draft == null)
        {
            return CharacterDraftErrors.NotFoundById(command.DraftId);
        }

        if (string.IsNullOrEmpty(draft.ClassId) || draft.Level is not { } level)
        {
            return CharacterDraftErrors.ClassAndLevelRequired();
        }

        var classResult = await _selections.LoadClassAsync(draft, "choosing expertise", cancellationToken);

        if (!classResult.IsSuccess)
        {
            return classResult.Errors;
        }

        var @class = classResult.Value;
        var race = await _selections.LoadRaceIfChosenAsync(draft, cancellationToken);
        var subrace = race?.Subraces.FirstOrDefault(s => s.Id == draft.SubraceId);
        var background = await _selections.LoadBackgroundIfChosenAsync(draft, cancellationToken);
        var featIds = CharacterBuilder.FeatIds(background, draft).Distinct().ToList();
        var feats = featIds.Count == 0 ? [] : await _featRepository.GetByIdsAsync(featIds, cancellationToken);

        var invalidPick = ExpertisePicks.FindInvalidPick(
            command.Picks,
            ExpertisePicks.ChoicesFor(@class, level, feats),
            CharacterBuilder.ProficiencyIds(
                draft, race, subrace, background, @class, feats, draft.FeatProficiencyPicks.SelectMany(pick => pick.ProficiencyIds)),
            ToolPicks.PickedWithExpertise(draft, race, background, @class)
                .Concat(CharacterBuilder.FeatExpertiseIds(draft, race, subrace, background, @class, feats)));

        if (invalidPick is not null)
        {
            return invalidPick.Value;
        }

        draft.ChooseExpertise(command.Picks);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Response.Success();
    }
}
