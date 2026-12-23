using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Errors;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Finalizing;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Loaders;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Proficiencies;
using CharacterCreatorApp.Domain.Common.Results;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.GetExpertiseChoices;

/// <summary>
/// What the improvements step's expertise section shows: how many picks the class and each feat
/// give, and the proficiencies the character has to pick from, worked out as ChooseExpertise and
/// finalize check them. It is a what-if for the feats the step has not saved yet.
/// </summary>
public class GetExpertiseChoicesQueryHandler(
    ICharacterDraftRepository characterDraftRepository,
    IRaceRepository raceRepository,
    IClassRepository classRepository,
    IBackgroundRepository backgroundRepository,
    IFeatRepository featRepository,
    IProficiencyRepository proficiencyRepository,
    IUserContext userContext) : IQueryHandler<GetExpertiseChoicesQuery, Response<List<ExpertiseChoiceReadModel>>>
{
    private readonly ICharacterDraftRepository _characterDraftRepository = characterDraftRepository;
    private readonly DraftSelectionsLoader _selections = new(raceRepository, classRepository, backgroundRepository);
    private readonly IFeatRepository _featRepository = featRepository;
    private readonly IProficiencyRepository _proficiencyRepository = proficiencyRepository;
    private readonly IUserContext _userContext = userContext;

    public async Task<Response<List<ExpertiseChoiceReadModel>>> Handle(GetExpertiseChoicesQuery query, CancellationToken cancellationToken)
    {
        var draft = await _characterDraftRepository.GetByIdAsync(query.DraftId, _userContext.UserId, cancellationToken);

        if (draft == null)
        {
            return CharacterDraftErrors.NotFoundById(query.DraftId);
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
        var background = await _selections.LoadBackgroundIfChosenAsync(draft, cancellationToken);

        // shortcut: the Fighting Styles are left out, since none gives a proficiency or expertise;
        // add the step's unsaved ones beside the feats when one does
        var featIds = (background == null ? [] : CharacterBuilder.BackgroundFeatIds(background, draft)).Concat(query.FeatIds).Distinct().ToList();
        var feats = featIds.Count == 0 ? [] : await _featRepository.GetByIdsAsync(featIds, cancellationToken);
        var choices = ExpertisePicks.ChoicesFor(@class, level, feats);

        if (choices.Count == 0)
        {
            return new List<ExpertiseChoiceReadModel>();
        }

        var race = await _selections.LoadRaceIfChosenAsync(draft, cancellationToken);
        var subrace = race?.Subraces.FirstOrDefault(s => s.Id == draft.SubraceId);
        var held = CharacterBuilder.ProficiencyIds(draft, race, subrace, background, @class, feats, query.FeatProficiencyIds);

        // What a feat gives expertise in is not picked again; the picks arrive without the feat each is for
        var picks = FeatProficiencyPicks.Attribute(
            FeatProficiencyPicks.SlotsFor(
                background == null ? [] : CharacterBuilder.BackgroundFeatIds(background, draft), query.FeatIds, feats.ToDictionary(f => f.Id)),
            query.FeatProficiencyIds);

        // What the subclass gives expertise in would be picked in vain. One picked before the
        // subclass gave it (a rogue's Survival, then the Scout's) stays, as the save lets it
        var fromSubclass = (draft.SubclassIn(@class)?.ExpertiseIdsAt(level) ?? [])
            .Except(draft.ExpertisePicks.SelectMany(p => p.ProficiencyIds))
            .Concat(ToolPicks.PickedWithExpertise(draft, race, background, @class))
            .Concat(CharacterBuilder.FeatExpertiseIds(draft, race, subrace, background, @class, feats, picks));

        var proficiencies = await _proficiencyRepository.GetByIdsAsync(
            held.Intersect(choices.SelectMany(c => c.Options)).Except(fromSubclass).ToList(), cancellationToken);

        return choices.ConvertAll(choice => new ExpertiseChoiceReadModel
        {
            SourceId = choice.SourceId,
            OfferedBy = choice.OfferedBy,
            Count = choice.Count,
            Options = proficiencies.Where(p => choice.Options.Contains(p.Id)).OrderBy(p => p.Name, StringComparer.Ordinal).ToList(),
        });
    }
}
