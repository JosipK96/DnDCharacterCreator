using CharacterCreatorApp.Application.Errors;
using CharacterCreatorApp.Domain.Common.Results;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Proficiencies;
using CharacterCreatorApp.Domain.DomainModels.Races;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;

/// <summary>
/// The tool choices a draft owes, and the skill and tool choices its subclass gives, in the order
/// CharacterDraft.ToolPicks keeps the picks: the race's, the background's, the class's, then the
/// subclass's by level. The proficiencies step lists them, ChooseTools checks the picks against
/// them, finalize checks again in case one of the four changed, and an edit or a level-up finds
/// what an older build lacks.
/// </summary>
public static class ToolPicks
{
    /// <summary>What is not chosen yet offers nothing.</summary>
    public static List<ToolSlot> SlotsFor(CharacterDraft draft, Race? race, Background? background, Class? @class)
    {
        var slots = (race?.ToolChoices.Select(c => new ToolSlot(race.Name, c)) ?? [])
            .Concat(background?.ToolChoices.Select(c => new ToolSlot(background.Name, c)) ?? [])
            .Concat(@class?.ToolChoices.Select(c => new ToolSlot(@class.Name, c)) ?? [])
            .ToList();

        if (draft.SubclassIn(@class) is { } subclass && draft.Level is { } level)
        {
            slots.AddRange(SubclassSlots(
                subclass,
                level,
                HeldFromOtherSteps(draft, race, background, @class),
                ClassProficiencyPicks.OptionsLeft(draft, race, background, @class),
                ClassProficiencyPicks.CountOwed(draft, race, background, @class),
                draft.TakesLanguageInsteadOfSkill));
        }

        return slots;
    }

    /// <summary>
    /// The proficiencies the character has from outside the proficiencies step and its subclass:
    /// what the race, subrace, background and class give, and the skills and tools picked for the
    /// race and feats. A subclass's pick may repeat none of them.
    /// </summary>
    public static HashSet<string> HeldFromOtherSteps(CharacterDraft draft, Race? race, Background? background, Class? @class)
    {
        var subrace = race?.Subraces.FirstOrDefault(s => s.Id == draft.SubraceId);

        return
        [
            .. race?.RaceProficiencies.Select(p => p.ProficiencyId) ?? [],
            .. subrace?.SubraceProficiencies.Select(p => p.ProficiencyId) ?? [],
            .. background?.BackgroundProficiencies.Select(p => p.ProficiencyId) ?? [],
            .. @class?.ClassProficiencies.Select(p => p.ProficiencyId) ?? [],
            .. draft.SelectedRaceSkillIds,
            .. draft.FeatProficiencyPicks.SelectMany(p => p.ProficiencyIds),
        ];
    }

    /// <summary>What the draft's subclass gives by its level without a pick; empty without one.</summary>
    public static List<string> GivenBySubclass(CharacterDraft draft, Class? @class) =>
        draft.SubclassIn(@class)?.ProficiencyIdsAt(draft.Level ?? 0).ToList() ?? [];

    /// <summary>The picks that come with expertise, a Knowledge cleric's two skills; none while the picks do not fit the choices.</summary>
    public static List<string> PickedWithExpertise(CharacterDraft draft, Race? race, Background? background, Class? @class)
    {
        var slots = SlotsFor(draft, race, background, @class);

        return slots.Count == draft.ToolPicks.Count
            ? slots.Zip(draft.ToolPicks).Where(s => s.First.GivesExpertise).SelectMany(s => s.Second).ToList()
            : [];
    }

    /// <summary>The first choice the picks leave open or fill wrongly, or null when they fill every one.</summary>
    public static Error? FindInvalidPick(IReadOnlyList<List<string>> picks, IReadOnlyList<ToolSlot> slots)
    {
        if (picks.Count != slots.Count)
        {
            return CharacterErrors.ToolChoicesIncomplete(slots.Select(s => s.Name), picks.Count);
        }

        for (var i = 0; i < slots.Count; i++)
        {
            if (!slots[i].Choice.Allows(picks[i]))
            {
                return CharacterDraftErrors.InvalidToolPick(slots[i].Name, slots[i].Choice.Count, slots[i].Choice.Options);
            }
        }

        return null;
    }

    private static IEnumerable<ToolSlot> SubclassSlots(
        Subclass subclass, int level, HashSet<string> held, List<string> classOptions, int classCount, bool takesLanguageInstead)
    {
        var taken = held.Concat(subclass.ProficiencyIdsAt(level)).ToHashSet();

        foreach (var grant in subclass.ProficiencyGrantsAt(level))
        {
            // A Cavalier who learns a language in its place picks no skill
            var isTakenAsLanguage = takesLanguageInstead && grant.LanguagesInstead > 0;

            if (grant.Choice is { } choice && !isTakenAsLanguage && SlotOf(choice.Count, choice.Options, grant.GivesExpertise) is { } picked)
            {
                yield return picked;
            }

            // An Armorer who knows smith's tools picks another artisan's tools
            if (SlotOf(grant.ProficiencyIds.Count(held.Contains), grant.ReplacementOptions, givesExpertise: false) is { } replaced)
            {
                yield return replaced;
            }
        }

        // With fewer options left than the feature asks for, the pick is what is left: no other step
        // could free one on a level-up. The class's own picks come first, from the same step: a
        // cleric with only Medicine and Religion left needs both, so its Knowledge domain cannot
        // count on Religion.
        // shortcut: a tool pick of the race, background or class is not left its options this way,
        // so a Criminal Mastermind whose Skilled feat took three of the four gaming sets would have
        // one for two picks; count them too if a book adds a kind of tool as small
        ToolSlot? SlotOf(int count, List<string> options, bool givesExpertise)
        {
            var left = options.Where(id => !taken.Contains(id)).ToList();
            var neededByClass = Math.Max(0, classCount - classOptions.Except(left).Count());
            var free = Math.Min(count, left.Count - neededByClass);

            return free == 0 ? null : new ToolSlot(subclass.Name, new ToolChoice { Count = free, Options = options }, givesExpertise);
        }
    }
}
