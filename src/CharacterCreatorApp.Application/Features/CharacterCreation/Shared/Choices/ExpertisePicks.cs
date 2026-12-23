using CharacterCreatorApp.Application.Errors;
using CharacterCreatorApp.Application.ReadModels.Feats;
using CharacterCreatorApp.Domain.Common.Results;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Proficiencies;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;

/// <summary>
/// The expertise a character picks: the class's (a rogue's, a bard's), then each feat's (Skill
/// Expert, Prodigy). The improvements step lists the choices, ChooseExpertise checks the picks
/// against them, finalize checks again in case a proficiency changed, and an edit or a level-up
/// finds what an older build lacks.
/// </summary>
public static class ExpertisePicks
{
    /// <summary>One choice for the class, when it gives expertise by this level, and one per feat that does.</summary>
    public static List<ExpertiseChoice> ChoicesFor(Class @class, int level, IEnumerable<FeatReadModel> feats) =>
        new[] { @class.ExpertiseChoiceAt(level) }
            .OfType<ExpertiseChoice>()
            .Concat(feats.Where(f => f.ExpertiseCount > 0).DistinctBy(f => f.Id).Select(f => ExpertiseChoice.OfFeat(f.Id, f.Name, f.ExpertiseCount)))
            .ToList();

    /// <summary>
    /// Why the picks are not the ones the character owes, or null when they fill every choice:
    /// each with proficiencies the character has, and none picked twice or picked with expertise
    /// for the subclass already (ToolPicks.PickedWithExpertise). The order of the picks says
    /// nothing; each names the class or feat it is for. One a subclass gives expertise in without a
    /// pick may stay: a rogue's Survival from level 1, then the Scout's.
    /// </summary>
    public static Error? FindInvalidPick(
        IReadOnlyList<ExpertisePick> picks,
        IReadOnlyList<ExpertiseChoice> choices,
        IReadOnlyCollection<string> proficiencyIds,
        IEnumerable<string> pickedForSubclass)
    {
        if (picks.Count != choices.Count || choices.Any(c => picks.All(p => p.SourceId != c.SourceId)))
        {
            return CharacterErrors.ExpertiseIncomplete(choices, picks.Count);
        }

        var picked = pickedForSubclass.ToHashSet();

        foreach (var choice in choices)
        {
            var ids = picks.First(p => p.SourceId == choice.SourceId).ProficiencyIds;

            if (!choice.Allows(ids))
            {
                return CharacterDraftErrors.InvalidExpertisePick(choice.OfferedBy, choice.Count, choice.Options);
            }

            if (ids.Find(id => !proficiencyIds.Contains(id)) is { } notProficient)
            {
                return CharacterDraftErrors.ExpertiseNotProficient(choice.OfferedBy, notProficient);
            }

            if (ids.Find(id => !picked.Add(id)) is { } repeated)
            {
                return CharacterDraftErrors.ExpertiseAlreadyPicked(choice.OfferedBy, repeated);
            }
        }

        return null;
    }
}
