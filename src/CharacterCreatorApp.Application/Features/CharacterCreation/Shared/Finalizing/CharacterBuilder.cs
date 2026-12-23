using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;
using CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Loaders;
using CharacterCreatorApp.Application.ReadModels.Feats;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Feats;
using CharacterCreatorApp.Domain.DomainModels.Races;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Finalizing;

/// <summary>
/// Turns a completed draft into a Character. Used both when finalizing and when previewing the
/// result beforehand, so the review step shows the character the player will actually get.
/// </summary>
public static class CharacterBuilder
{
    public static Character Build(
        Guid userId,
        CharacterDraft draft,
        CharacterSources sources,
        TimeProvider timeProvider)
    {
        var character = Character.Create(
            userId,
            draft.Name!,
            draft.Level!.Value,
            draft.Edition,
            draft.RaceId!,
            draft.SubraceId,
            draft.ClassId!,
            draft.SubclassId,
            draft.BackgroundId!,
            draft.BaseAbilityScores,
            timeProvider);

        character.ApplyRaceAbilityScoreBonuses(sources.Race.AbilityBonuses);

        if (sources.Subrace != null)
        {
            character.ApplySubraceAbilityScoreBonuses(sources.Subrace.AbilityBonuses);
        }

        // The half-elf's and the variant human's picks
        character.ApplyRaceAbilityIncreases(draft.RaceAbilityIncreases);

        // A 2024 character's increases come from its background instead of its species
        character.ApplyBackgroundAbilityIncreases(draft.BackgroundAbilityIncreases);
        character.ApplyAbilityScoreImprovements(draft.AbilityScoreImprovements);
        ApplyFeatAbilityIncreases(character, draft, sources.Feats);

        // The background's feat (a 2024 origin feat), the Fighting Styles, and those taken for improvements
        character.SetFeats(FeatIds(sources.Background, draft));
        character.SetFeatSpells(draft.FeatSpells);
        character.SetRaceSpellAbility(draft.RaceSpellAbilityId);
        character.SetFeatSavingThrows(FeatSavingThrowAbilityIds(draft, sources.Feats));
        character.SetHitDieResults(draft.HitDieResults);

        // A species that may be Small or Medium is the size picked for it
        character.SetSize(draft.Size ?? sources.Race.Size);

        character.SetLanguages(ResolveLanguageIds(draft, sources));

        character.SetProficiencies(ProficiencyIds(
            draft,
            sources.Race,
            sources.Subrace,
            sources.Background,
            sources.Class,
            sources.Feats,
            draft.FeatProficiencyPicks.SelectMany(pick => pick.ProficiencyIds)));

        // A Scout's and a Knowledge cleric's come with the skill, without a pick of their own
        character.SetExpertise(draft.ExpertisePicks.SelectMany(pick => pick.ProficiencyIds)
            .Concat(sources.Subclass?.ExpertiseIdsAt(draft.Level!.Value) ?? [])
            .Concat(FeatExpertiseIds(draft, sources.Race, sources.Subrace, sources.Background, sources.Class, sources.Feats))
            .Concat(ToolPicks.PickedWithExpertise(draft, sources.Race, sources.Background, sources.Class)));

        // What the player picked, for the class, the race (a high elf's cantrip) and feats (Magic
        // Initiate's), what feats grant, what the class and subclass always have prepared at this level (a
        // ranger's Hunter's Mark, a Life cleric's Bless and Cure Wounds), and what the race and subrace give by then (a
        // tiefling's Thaumaturgy, and Hellish Rebuke from 3)
        character.SetSpells(draft.SelectedSpellIds
            .Concat(draft.RaceSpellIds)
            .Concat(draft.FeatSpells.SelectMany(pick => pick.SpellIds))
            .Concat(sources.Feats.SelectMany(f => f.GrantedSpellIds))
            .Concat(sources.Class.AlwaysPreparedSpellIdsAt(draft.Level!.Value, sources.Subclass))
            .Concat(sources.Race.SpellIdsAt(draft.Level!.Value, sources.Subrace)));

        return character;
    }

    /// <summary>
    /// What each feat taken raises, as the player picked it (Athlete's Strength or Dexterity) or
    /// as it is fixed (Actor's Charisma), up to 20, or 30 for an Epic Boon. A pick the feat does not
    /// allow raises nothing; DraftCompletenessChecker reports it, and the preview shows the sheet
    /// without it.
    /// </summary>
    private static void ApplyFeatAbilityIncreases(Character character, CharacterDraft draft, IReadOnlyList<FeatReadModel> feats)
    {
        var featsById = feats.ToDictionary(f => f.Id);

        for (var i = 0; i < draft.SelectedFeatIds.Count; i++)
        {
            if (featsById.GetValueOrDefault(draft.SelectedFeatIds[i])?.AbilityIncrease is { } increase
                && increase.Resolve(draft.FeatAbilityIncreaseAt(i)) is { } raised)
            {
                character.ApplyFeatAbilityIncrease(raised, increase.Maximum);
            }
        }
    }

    /// <summary>
    /// The feat a background gives, as a list of none or one: its own, or the one the player
    /// picked for a background that lets them choose (Background.FeatIdWith).
    /// </summary>
    public static IEnumerable<string> BackgroundFeatIds(Background background, CharacterDraft draft)
    {
        var featId = background.FeatIdWith(draft.BackgroundFeatId);
        return featId is null ? [] : [featId];
    }

    /// <summary>
    /// Every feat the character has, in the order it keeps them: the background's (a 2024 origin
    /// feat), the Fighting Styles, then the race's and those taken for improvements.
    /// </summary>
    public static IEnumerable<string> FeatIds(Background? background, CharacterDraft draft) =>
        (background is null ? [] : BackgroundFeatIds(background, draft))
            .Concat(draft.FightingStyleIds)
            .Concat(draft.SelectedFeatIds);

    /// <summary>
    /// Every proficiency the character ends up with: what the race, subrace, background, class,
    /// subclass and feats give, and what the player picked for them. The expertise step picks from these before
    /// the character is built, so it passes the feats and their picks as the step has them, and
    /// null for what is not chosen yet.
    /// </summary>
    public static List<string> ProficiencyIds(
        CharacterDraft draft,
        Race? race,
        Subrace? subrace,
        Background? background,
        Class @class,
        IEnumerable<FeatReadModel> feats,
        IEnumerable<string> featProficiencyIds) =>
        ProficiencySources(draft, race, subrace, background, @class, feats, featProficiencyIds).Distinct().ToList();

    /// <summary>
    /// The expertise the character's feats give without a pick, from the draft's own skill picks for
    /// them; see FeatExpertise.
    /// </summary>
    public static List<string> FeatExpertiseIds(
        CharacterDraft draft, Race? race, Subrace? subrace, Background? background, Class @class, IReadOnlyCollection<FeatReadModel> feats) =>
        FeatExpertiseIds(draft, race, subrace, background, @class, feats, draft.FeatProficiencyPicks);

    /// <summary>The same for skill picks the improvements step has not saved yet.</summary>
    public static List<string> FeatExpertiseIds(
        CharacterDraft draft,
        Race? race,
        Subrace? subrace,
        Background? background,
        Class @class,
        IReadOnlyCollection<FeatReadModel> feats,
        IReadOnlyList<FeatProficiencyPick> picks) =>
        FeatExpertise.Given(
            feats, picks, ProficiencySources(draft, race, subrace, background, @class, feats, picks.SelectMany(pick => pick.ProficiencyIds)).ToList());

    // ProficiencyIds before the repeats are dropped: one entry for each source that gives it
    private static IEnumerable<string> ProficiencySources(
        CharacterDraft draft,
        Race? race,
        Subrace? subrace,
        Background? background,
        Class @class,
        IEnumerable<FeatReadModel> feats,
        IEnumerable<string> featProficiencyIds) =>
        (race?.RaceProficiencies.Select(p => p.ProficiencyId) ?? [])
            .Concat(subrace?.SubraceProficiencies.Select(p => p.ProficiencyId) ?? [])
            .Concat(background?.BackgroundProficiencies.Select(p => p.ProficiencyId) ?? [])
            .Concat(@class.ClassProficiencies.Select(p => p.ProficiencyId))
            .Concat(ToolPicks.GivenBySubclass(draft, @class))
            .Concat(draft.SelectedClassProficiencyIds)
            .Concat(draft.SelectedRaceSkillIds)
            .Concat(draft.ToolPicks.SelectMany(pick => pick))
            .Concat(featProficiencyIds)
            .Concat(feats.SelectMany(f => f.GrantedProficiencyIds));

    // Resilient adds the saving throw of the ability it raises, so the save follows that pick
    private static IEnumerable<string> FeatSavingThrowAbilityIds(CharacterDraft draft, IReadOnlyList<FeatReadModel> feats)
    {
        var featsById = feats.ToDictionary(f => f.Id);

        for (var i = 0; i < draft.SelectedFeatIds.Count; i++)
        {
            if (featsById.GetValueOrDefault(draft.SelectedFeatIds[i]) is { Choice.Type: FeatChoice.SavingThrow, AbilityIncrease: { } increase }
                && increase.Resolve(draft.FeatAbilityIncreaseAt(i)) is { } raised)
            {
                foreach (var abilityId in raised.Keys)
                {
                    yield return abilityId;
                }
            }
        }
    }

    /// <summary>
    /// Every language the character ends up knowing: the race's, the background's, the class's and
    /// the subclass's own (a druid's Druidic), the ones feats grant, and the ones the player picked.
    /// </summary>
    private static List<string> ResolveLanguageIds(CharacterDraft draft, CharacterSources sources) =>
        LanguageResolver.ResolveIds(
            draft.LanguagesGiven(sources.Race, sources.Background, sources.Class)
                .Concat(sources.Feats.SelectMany(f => f.GrantedLanguageIds))
                .Concat(draft.SelectedLanguageIds),
            sources.Languages);
}
