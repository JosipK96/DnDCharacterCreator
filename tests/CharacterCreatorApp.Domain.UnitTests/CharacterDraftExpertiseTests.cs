using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Proficiencies;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

using Microsoft.Extensions.Time.Testing;

namespace CharacterCreatorApp.Domain.UnitTests;

/// <summary>
/// The expertise a draft keeps: which changes clear it, and how an edit or a level-up of a
/// character made before it was asked for asks for it.
/// </summary>
public class CharacterDraftExpertiseTests
{
    private static readonly FakeTimeProvider Clock = new(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
    private static readonly Guid UserId = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid CharacterId = new("00000000-0000-0000-0000-000000000002");

    [Fact]
    public void ChooseExpertise_OnAnEditMarkedForIt_KeepsThePicksAndTakesTheMarkOff()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(Build(level: 1), Clock);
        edit.AskForMissingExpertise([Rogue().ExpertiseChoiceAt(1)!]);

        // Act
        edit.ChooseExpertise([Pick("rogue", "stealth", "perception")]);

        // Assert
        edit.ExpertisePicks.Should().BeEquivalentTo([Pick("rogue", "stealth", "perception")]);
        edit.ChoicesNeeded.Should().BeEmpty();
    }

    [Fact]
    public void StartEdit_CopiesThePicks_SoAnEditLeavesTheBuildAlone()
    {
        // Arrange
        var build = Build(level: 1, Pick("rogue", "stealth", "perception"));

        // Act
        var edit = CharacterDraft.StartEdit(build, Clock);
        edit.ExpertisePicks[0].ProficiencyIds.Clear();

        // Assert
        build.ExpertisePicks.Should().BeEquivalentTo([Pick("rogue", "stealth", "perception")]);
    }

    // A rogue past level 1, a 2014 bard past 3, a 2024 ranger past 2 and a 2024 wizard past 2, each
    // saved before expertise was asked for. The grants are (level, picks), as Classes.json has them
    public static TheoryData<int, int[][]> ClassesWithPicksNeverMade => new()
    {
        { 2, [[1, 2], [6, 2]] },
        { 4, [[3, 2], [10, 2]] },
        { 2, [[2, 1], [9, 2]] },
        { 2, [[2, 1]] },
    };

    [Theory]
    [MemberData(nameof(ClassesWithPicksNeverMade))]
    public void LevelUp_ACharacterSavedWithoutItsExpertise_AsksForItThoughTheLevelBringsNone(int level, int[][] grants)
    {
        // Arrange
        var @class = Rogue(grants);
        var edit = CharacterDraft.StartEdit(Build(level), Clock);

        // Act
        edit.AskForMissingExpertise([@class.ExpertiseChoiceAt(level)!]);
        edit.AskForMissingExpertise([@class.ExpertiseChoiceAt(level)!]);
        var markedInTheEdit = edit.ChoicesNeeded.ToList();
        edit.LevelUp(@class, subclass: null, Scores());

        // Assert
        markedInTheEdit.Should().Equal(DraftChoice.Improvements);
        @class.ChoicesGainedAt(level + 1, subclass: null, Scores()).Should().BeEmpty("this level alone has no pick");
        edit.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Improvements);
    }

    [Fact]
    public void DropExpertisePicksIn_TakesBackThePicksThatNameThoseSkillsAndKeepsTheRest()
    {
        // Arrange - a rogue's pair that has Boon of Terror's Perception, and Skill Expert's other skill
        var edit = CharacterDraft.StartEdit(Build(level: 1, Pick("rogue", "stealth", "perception"), Pick("skill_expert_2014", "insight")), Clock);

        // Act
        edit.DropExpertisePicksIn(["perception"]);
        edit.AskForMissingExpertise([Rogue().ExpertiseChoiceAt(1)!, ExpertiseChoice.OfFeat("skill_expert_2014", "Skill Expert", 1)]);

        // Assert
        edit.ExpertisePicks.Should().BeEquivalentTo([Pick("skill_expert_2014", "insight")]);
        edit.ChoicesNeeded.Should().Equal(DraftChoice.Improvements);
    }

    [Fact]
    public void AskForMissingExpertise_WithEveryPickMade_MarksNothing()
    {
        // Arrange - the class's two and Skill Expert's one
        var edit = CharacterDraft.StartEdit(Build(level: 1, Pick("rogue", "stealth", "perception"), Pick("skill_expert_2014", "insight")), Clock);

        // Act
        edit.AskForMissingExpertise([Rogue().ExpertiseChoiceAt(1)!, ExpertiseChoice.OfFeat("skill_expert_2014", "Skill Expert", 1)]);

        // Assert
        edit.ChoicesNeeded.Should().BeEmpty();
    }

    [Fact]
    public void AskForMissingExpertise_WithOnlyAFeatsPickMissing_MarksTheImprovementsStep()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(Build(level: 1, Pick("rogue", "stealth", "perception")), Clock);

        // Act
        edit.AskForMissingExpertise([Rogue().ExpertiseChoiceAt(1)!, ExpertiseChoice.OfFeat("skill_expert_2014", "Skill Expert", 1)]);

        // Assert
        edit.ChoicesNeeded.Should().Equal(DraftChoice.Improvements);
    }

    [Fact]
    public void LevelUp_ToALevelWithMorePicks_KeepsTheEarlierOnesAndAsks()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(Build(level: 5, Pick("rogue", "stealth", "perception")), Clock);

        // Act
        edit.LevelUp(Rogue(), subclass: null, Scores());

        // Assert
        edit.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Improvements);
        edit.ExpertisePicks.Should().BeEquivalentTo([Pick("rogue", "stealth", "perception")]);
    }

    [Fact]
    public void SetFeats_WithoutAFeatTakenBefore_DropsOnlyThatFeatsPick()
    {
        // Arrange - the background's feat is not among the ones this step sets
        var draft = Build(level: 4);
        draft.SetFeats(["skill_expert_2014"]);
        draft.ChooseExpertise([Pick("rogue", "stealth", "perception"), Pick("echoing_soul", "arcana"), Pick("skill_expert_2014", "insight")]);

        // Act
        draft.SetFeats(["alert_2014"]);

        // Assert
        draft.ExpertisePicks.Should().BeEquivalentTo([Pick("rogue", "stealth", "perception"), Pick("echoing_soul", "arcana")]);
    }

    public static TheoryData<string, Action<CharacterDraft>> ChangesThatClearThePicks => new()
    {
        { "edition", draft => draft.ChooseEdition(RulesEdition.Edition2024) },
        { "race", draft => draft.SetRace("elf") },
        { "class", draft => draft.SetClass("bard") },
        { "level", draft => draft.SetNameAndLevel("Vex", 5) },
        { "background", draft => draft.SetBackground("sage") },
    };

    [Theory]
    [MemberData(nameof(ChangesThatClearThePicks))]
    public void AnotherChoiceThePicksFollowFrom_ClearsThem(string changed, Action<CharacterDraft> change)
    {
        // Arrange
        var draft = NewDraft(level: 1, Pick("rogue", "stealth", "perception"));

        // Act
        change(draft);

        // Assert
        draft.ExpertisePicks.Should().BeEmpty($"another {changed} gives other picks or other skills");
    }

    private static ExpertisePick Pick(string sourceId, params string[] proficiencyIds) =>
        new() { SourceId = sourceId, ProficiencyIds = [.. proficiencyIds] };

    private static Class Rogue(int[][]? grants = null) => new()
    {
        Id = "rogue",
        Name = "Rogue",
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        HitDie = "1d8",
        SubclassLevel = 20,
        ExpertiseGrants = (grants ?? [[1, 2], [6, 2]]).Select(g => new ClassExpertiseGrant { Level = g[0], Count = g[1], Options = ["stealth", "perception", "insight"] }).ToList(),
    };

    private static CharacterDraft NewDraft(int level, params ExpertisePick[] picks)
    {
        var draft = CharacterDraft.CreateEmpty(UserId, Clock);
        draft.ChooseEdition(RulesEdition.Edition2014);
        draft.SetNameAndLevel("Vex", level);
        draft.SetRace("human");
        draft.SetClass("rogue");
        draft.SetBackground("criminal");
        draft.SetBaseAbilityScores(Scores(), AbilityScoreMethod.StandardArray);
        draft.ChooseExpertise([.. picks]);
        return draft;
    }

    private static CharacterDraft Build(int level, params ExpertisePick[] picks)
    {
        var build = NewDraft(level, picks);
        build.MarkAsCompleted(CharacterId);
        return build;
    }

    private static Dictionary<string, int> Scores() =>
        new() { ["STR"] = 8, ["DEX"] = 15, ["CON"] = 13, ["INT"] = 12, ["WIS"] = 14, ["CHA"] = 10 };
}
