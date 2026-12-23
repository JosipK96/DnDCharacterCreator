using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Errors;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Loaders;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Domain.Common.Results;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.ChooseLanguages;

public class ChooseLanguagesCommandHandler(
    ICharacterDraftRepository characterDraftRepository,
    IRaceRepository raceRepository,
    IBackgroundRepository backgroundRepository,
    IClassRepository classRepository,
    ILanguageRepository languageRepository,
    IUnitOfWork unitOfWork,
    IUserContext userContext) : ICommandHandler<ChooseLanguagesCommand, Response>
{
    private readonly ICharacterDraftRepository _characterDraftRepository = characterDraftRepository;
    private readonly DraftSelectionsLoader _selections = new(raceRepository, classRepository, backgroundRepository);
    private readonly ILanguageRepository _languageRepository = languageRepository;
    private readonly IUnitOfWork _unitOfWork = unitOfWork;
    private readonly IUserContext _userContext = userContext;

    public async Task<Response> Handle(ChooseLanguagesCommand command, CancellationToken cancellationToken)
    {
        var draft = await _characterDraftRepository.GetByIdForUpdateAsync(command.DraftId, _userContext.UserId, cancellationToken);

        if (draft == null)
        {
            return CharacterDraftErrors.NotFoundById(command.DraftId);
        }

        var selections = await _selections.LoadRaceBackgroundAndClassAsync(draft, "selecting languages", cancellationToken);

        if (!selections.IsSuccess)
        {
            return selections.Errors;
        }

        // A 2024 ranger's two picks come at level 2
        if (draft.Level is null)
        {
            return CharacterDraftErrors.LevelRequired("selecting languages");
        }

        var (race, background, @class) = selections.Value;
        var totalChoices = draft.LanguageChoicesOwed(race, background, @class);

        if (totalChoices == 0)
        {
            draft.SetLanguages([]);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return Response.Success();
        }

        if (command.LanguageIds.Count != totalChoices)
        {
            return CharacterDraftErrors.InvalidLanguageCount(totalChoices, command.LanguageIds.Count);
        }

        if (command.LanguageIds.Count != command.LanguageIds.Distinct().Count())
        {
            return CharacterDraftErrors.DuplicateLanguages();
        }

        // A 2024 character picks from the 2024 book's standard languages, and as many rare ones as
        // its class gives picks of its own
        var choosable = await _languageRepository.GetChoosableAsync(draft.Edition, cancellationToken);

        if (draft.RareLanguagePicksAllowed(race, background, @class) > 0)
        {
            choosable = [.. choosable, .. await _languageRepository.GetRareAsync(draft.Edition, cancellationToken)];
        }

        var choosableIds = choosable.Select(l => l.Id).ToHashSet();

        var invalid = command.LanguageIds.Where(id => !choosableIds.Contains(id)).ToList();

        if (invalid.Count != 0)
        {
            return CharacterDraftErrors.InvalidLanguageIds(invalid);
        }

        var tooManyRare = LanguageResolver.FindTooManyRare(draft, command.LanguageIds, race, background, @class, choosable);

        if (tooManyRare.Count != 0)
        {
            return CharacterDraftErrors.TooManyRareLanguages(tooManyRare, draft.RareLanguagePicksAllowed(race, background, @class));
        }

        // A pick the character already has would leave it a language short
        var repeated = LanguageResolver.FindAlreadyGiven(draft, command.LanguageIds, race, background, @class, choosable);

        if (repeated.Count != 0)
        {
            return CharacterDraftErrors.LanguagesAlreadyKnown(repeated);
        }

        draft.SetLanguages(command.LanguageIds);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return Response.Success();
    }
}
