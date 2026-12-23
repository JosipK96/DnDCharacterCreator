using CharacterCreatorApp.Application.Errors;
using CharacterCreatorApp.Domain.Common.Results;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;

/// <summary>
/// Whether a picked proficiency is one the character already has. The race step comes before the
/// background, so a half-elf could pick Athletics and then take Soldier, and the sheet quietly
/// counted it once. The rules let the player pick another instead, so a pick that repeats what
/// the race, subrace, background or class gives, or another step's pick, is refused: in the race
/// skill, proficiency, tool and improvements steps for what is known by then, and at finalize for
/// all of it. A tool picked twice (a dwarf's smith's tools and a Guild Artisan's), or a skill two
/// Skilled feats both pick, is refused the same way.
///
/// What the subclass gives refuses only the picks of the proficiencies step, which asks for another
/// whenever a subclass comes or gives more (a monk's Insight, then the Way of Mercy's). A race's or
/// feat's pick stays, as the books have it ("if you don't already have it"): no step of the level-up
/// that brings the subclass could pick another. For the same reason the proficiencies step refuses
/// what a feat's picks have already, though the feats come after it in a new character. The skill picked
/// for a feat that gives expertise in one the character has (FeatExpertise) is not counted, nor does it
/// count against another pick: that is the feat's rule, not a repeat.
/// </summary>
public static class ProficiencyPickCheck
{
    /// <summary>
    /// The first pick that repeats a proficiency given or picked before it, or null. With no picks
    /// passed, finalize's case, every pick of the draft is checked. A step passes the picks it is
    /// about to save, and only those are checked: a clash between the others is for their own step
    /// or finalize to report, not a reason to refuse this one.
    /// </summary>
    public static Error? FindRepeated(
        CharacterDraft draft,
        Race? race,
        Subrace? subrace,
        Background? background,
        Class? @class,
        IReadOnlyList<string>? raceSkillPicks = null,
        IReadOnlyList<string>? classPicks = null,
        IReadOnlyList<List<string>>? toolPicks = null,
        IReadOnlyList<FeatProficiencyPick>? featPicks = null,
        IReadOnlySet<string>? expertiseFeatIds = null)
    {
        var sources = new Dictionary<string, string>();
        var givenBySubclass = ToolPicks.GivenBySubclass(draft, @class);

        Add(race?.RaceProficiencies.Select(p => p.ProficiencyId), race?.Name);
        Add(subrace?.SubraceProficiencies.Select(p => p.ProficiencyId), subrace?.Name);
        Add(background?.BackgroundProficiencies.Select(p => p.ProficiencyId), background?.Name);
        Add(@class?.ClassProficiencies.Select(p => p.ProficiencyId), @class?.Name);

        var racePicks = $"the {subrace?.Name ?? race?.Name} skill picks";
        var classPicksName = $"the {@class?.Name} proficiency picks";
        const string toolPicksName = "another skill or tool pick";
        const string featPicksName = "a feat's skill or tool picks";

        if (raceSkillPicks is not null)
        {
            Add(draft.SelectedClassProficiencyIds, classPicksName);
            return FirstRepeated(raceSkillPicks, racePicks);
        }

        if (classPicks is not null)
        {
            Add(draft.SelectedRaceSkillIds, racePicks);
            Add(Counted(draft.FeatProficiencyPicks), featPicksName);
            return FirstRepeated(classPicks, classPicksName, isProficienciesStep: true);
        }

        if (toolPicks is not null)
        {
            Add(draft.SelectedRaceSkillIds, racePicks);
            Add(draft.SelectedClassProficiencyIds, classPicksName);
            Add(Counted(draft.FeatProficiencyPicks), featPicksName);
            return FirstRepeated(toolPicks.SelectMany(p => p), toolPicksName, isProficienciesStep: true);
        }

        // The improvements step comes after the others, so every other pick is known by then
        if (featPicks is not null)
        {
            Add(draft.SelectedRaceSkillIds, racePicks);
            Add(draft.SelectedClassProficiencyIds, classPicksName);
            Add(draft.ToolPicks.SelectMany(p => p), toolPicksName);
            return FirstRepeated(Counted(featPicks), featPicksName);
        }

        return FirstRepeated(draft.SelectedRaceSkillIds, racePicks)
            ?? FirstRepeated(draft.SelectedClassProficiencyIds, classPicksName, isProficienciesStep: true)
            ?? FirstRepeated(draft.ToolPicks.SelectMany(p => p), toolPicksName, isProficienciesStep: true)
            ?? FirstRepeated(Counted(draft.FeatProficiencyPicks), featPicksName);

        // A pick for the 2024 Keen Mind or Observant may be a skill the character has: it gives expertise
        IEnumerable<string> Counted(IEnumerable<FeatProficiencyPick> picks) =>
            picks.Where(p => expertiseFeatIds?.Contains(p.FeatId) != true).SelectMany(p => p.ProficiencyIds);

        Error? FirstRepeated(IEnumerable<string> picks, string pickedIn, bool isProficienciesStep = false)
        {
            foreach (var id in picks)
            {
                if (isProficienciesStep && givenBySubclass.Contains(id))
                {
                    return CharacterDraftErrors.ProficiencyAlreadyGiven(id, draft.SubclassIn(@class)!.Name);
                }

                if (sources.TryGetValue(id, out var source))
                {
                    return CharacterDraftErrors.ProficiencyAlreadyGiven(id, source);
                }

                sources[id] = pickedIn;
            }

            return null;
        }

        void Add(IEnumerable<string>? ids, string? source)
        {
            foreach (var id in ids ?? [])
            {
                sources.TryAdd(id, source!);
            }
        }
    }
}
