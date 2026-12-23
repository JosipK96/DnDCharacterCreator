using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;

/// <summary>
/// The skills a draft's class lets it pick by its level (Class.SkillChoiceCountAt), less the ones it has from another step or its subclass.
/// With fewer left than the class asks for, the pick is what is left, as for a subclass's
/// (ToolPicks): a 2024 monk has six skills to pick from, and a level-up that brings the Way of
/// Mercy's Insight has no step that could free another.
/// </summary>
public static class ClassProficiencyPicks
{
    public static List<string> OptionsLeft(CharacterDraft draft, Race? race, Background? background, Class? @class)
    {
        var taken = ToolPicks.HeldFromOtherSteps(draft, race, background, @class);
        taken.UnionWith(ToolPicks.GivenBySubclass(draft, @class));

        return @class?.ProficiencyChoice?.Options.Select(o => o.ProficiencyId).Where(id => !taken.Contains(id)).ToList() ?? [];
    }

    public static int CountOwed(CharacterDraft draft, Race? race, Background? background, Class? @class) =>
        Math.Min(@class?.SkillChoiceCountAt(draft.Level ?? 1) ?? 0, OptionsLeft(draft, race, background, @class).Count);
}