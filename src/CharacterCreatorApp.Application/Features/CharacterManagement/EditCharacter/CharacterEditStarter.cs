using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Finalizing;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;

namespace CharacterCreatorApp.Application.Features.CharacterManagement.EditCharacter;

/// <summary>
/// How an edit and a level-up both open a saved character: an edit or level-up left unsaved
/// earlier is dropped, so a character has one at most and it always starts from the character
/// as it is saved, and the new draft is a copy of the build, or, for a character no build is
/// kept for, of what the character itself stores. The caller saves.
/// </summary>
public class CharacterEditStarter(
    ICharacterDraftRepository characterDraftRepository,
    IRaceRepository raceRepository,
    IClassRepository classRepository,
    IBackgroundRepository backgroundRepository,
    IFeatRepository featRepository,
    ILanguageRepository languageRepository,
    TimeProvider timeProvider)
{
    private readonly ICharacterDraftRepository _characterDraftRepository = characterDraftRepository;
    private readonly IRaceRepository _raceRepository = raceRepository;
    private readonly IClassRepository _classRepository = classRepository;
    private readonly IBackgroundRepository _backgroundRepository = backgroundRepository;
    private readonly IFeatRepository _featRepository = featRepository;
    private readonly ILanguageRepository _languageRepository = languageRepository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<CharacterDraft> StartAsync(Character character, CancellationToken cancellationToken)
    {
        if (await _characterDraftRepository.GetEditAsync(character.Id, character.UserId, cancellationToken) is { } unsaved)
        {
            await _characterDraftRepository.DeleteAsync(unsaved, cancellationToken);
        }

        var build = await _characterDraftRepository.GetBuildAsync(character.Id, character.UserId, cancellationToken);
        var draft = build != null
            ? CharacterDraft.StartEdit(build, _timeProvider)
            : CharacterDraft.StartEdit(character, await BooksOfAsync(character, cancellationToken), _timeProvider);

        // Without a build the Spells, Languages and Improvements steps are marked already
        if (build != null)
        {
            await AskForMissingPicksAsync(character, draft, cancellationToken);
        }

        await _characterDraftRepository.CreateAsync(draft, cancellationToken);

        return draft;
    }

    // What the rules came to ask for after the build was made: finalize refuses the draft without it
    private async Task AskForMissingPicksAsync(Character character, CharacterDraft draft, CancellationToken cancellationToken)
    {
        var race = await _raceRepository.GetByIdWithDetailsAsync(character.RaceId, cancellationToken);

        if (race == null)
        {
            return;
        }

        draft.AskForMissingRaceSpellAbility(race);

        var @class = await _classRepository.GetByIdWithDetailsAsync(character.ClassId, cancellationToken);
        var background = await _backgroundRepository.GetByIdWithDetailsAsync(character.BackgroundId, cancellationToken);
        var featIds = CharacterBuilder.FeatIds(background, draft).Distinct().ToList();
        var feats = featIds.Count == 0 ? [] : await _featRepository.GetByIdsAsync(featIds, cancellationToken);

        if (@class != null && background != null)
        {
            var languages = await _languageRepository.GetAllForEditionAsync(draft.Edition, cancellationToken);

            draft.AskForMissingLanguages(
                race, background, @class, LanguageResolver.ResolveIds(draft.LanguagesGiven(race, background, @class), languages));

            if (LacksProficiencyPick(draft, race, background, @class, FeatExpertise.WhenProficientFeatIds(feats)))
            {
                draft.AskForMissingProficiencies();
            }
        }

        if (@class != null && draft.Level is { } level)
        {
            // A character saved before a feat's own expertise was counted may have picked it again
            var subrace = race.Subraces.FirstOrDefault(s => s.Id == draft.SubraceId);

            draft.DropExpertisePicksIn(CharacterBuilder.FeatExpertiseIds(draft, race, subrace, background, @class, feats));
            draft.AskForMissingExpertise(ExpertisePicks.ChoicesFor(@class, level, feats));
        }
    }

    // What finalize refuses and the proficiencies step can put right
    private static bool LacksProficiencyPick(
        CharacterDraft draft, Race race, Background background, Class @class, IReadOnlySet<string> expertiseFeatIds)
    {
        var subrace = race.Subraces.FirstOrDefault(s => s.Id == draft.SubraceId);

        return ToolPicks.FindInvalidPick(draft.ToolPicks, ToolPicks.SlotsFor(draft, race, background, @class)) != null
            || ProficiencyPickCheck.FindRepeated(
                draft, race, subrace, background, @class, classPicks: draft.SelectedClassProficiencyIds, expertiseFeatIds: expertiseFeatIds) != null
            || ProficiencyPickCheck.FindRepeated(
                draft, race, subrace, background, @class, toolPicks: draft.ToolPicks, expertiseFeatIds: expertiseFeatIds) != null;
    }

    // The books the character's race, class and background come from, which the draft must allow
    private async Task<IEnumerable<string>> BooksOfAsync(Character character, CancellationToken cancellationToken)
    {
        var race = await _raceRepository.GetByIdWithSubracesAsync(character.RaceId, cancellationToken);
        var @class = await _classRepository.GetByIdWithSubclassesAsync(character.ClassId, cancellationToken);
        var background = await _backgroundRepository.GetByIdAsync(character.BackgroundId, cancellationToken);

        return new[]
            {
                race?.Source,
                race?.Subraces.FirstOrDefault(s => s.Id == character.SubraceId)?.Source,
                @class?.Source,
                @class?.Subclasses.FirstOrDefault(s => s.Id == character.SubclassId)?.Source,
                background?.Source,
            }
            .OfType<string>();
    }
}
