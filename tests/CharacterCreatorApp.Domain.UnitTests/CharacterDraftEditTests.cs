using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

using Microsoft.Extensions.Time.Testing;

namespace CharacterCreatorApp.Domain.UnitTests;

public class CharacterDraftEditTests
{
    private static readonly FakeTimeProvider FakeTimeProvider = new(new DateTimeOffset(2026, 10, 23, 9, 0, 0, TimeSpan.Zero));

    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly Guid CharacterId = Guid.CreateVersion7();

    [Fact]
    public void StartEdit_FromABuild_CopiesEveryChoiceIntoAnUnfinishedDraftOfTheCharacter()
    {
        // Arrange
        var build = CompletedBuild();

        // Act
        var edit = CharacterDraft.StartEdit(build, FakeTimeProvider);

        // Assert
        edit.Id.Should().NotBe(build.Id);
        edit.IsCompleted.Should().BeFalse();
        edit.CharacterId.Should().Be(CharacterId);
        edit.CreatedByUserId.Should().Be(UserId);
        edit.ChoicesNeeded.Should().BeEmpty();
        edit.Should().BeEquivalentTo(build, options => options
            .ComparingByMembers<CharacterDraft>()
            .Excluding(d => d.Id)
            .Excluding(d => d.IsCompleted)
            .Excluding(d => d.CreatedAt)
            .Excluding(d => d.UpdatedAt));
    }

    [Fact]
    public void StartEdit_FromABuild_SharesNoListWithIt()
    {
        // Arrange - an edit left unsaved must leave the build as it was
        var build = CompletedBuild();
        var edit = CharacterDraft.StartEdit(build, FakeTimeProvider);

        // Act
        edit.ToolPicks[0].Add("lute");
        edit.FeatSpells[0].SpellIds.Add("light");
        edit.AbilityScoreImprovements[0]["DEX"] = 2;
        edit.BaseAbilityScores["STR"] = 8;

        // Assert
        build.ToolPicks[0].Should().Equal("flute");
        build.FeatSpells[0].SpellIds.Should().Equal("guidance", "bless");
        build.AbilityScoreImprovements[0].Should().BeEquivalentTo(new Dictionary<string, int> { ["STR"] = 2 });
        build.BaseAbilityScores["STR"].Should().Be(15);
    }

    [Fact]
    public void StartEdit_FromABuildWithoutTheScoreMethod_MarksTheAbilityScores()
    {
        // Arrange - drafts finalized before the method was kept have none
        var build = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        build.MarkAsCompleted(CharacterId);

        // Act
        var edit = CharacterDraft.StartEdit(build, FakeTimeProvider);

        // Assert
        edit.ChoicesNeeded.Should().Equal(DraftChoice.AbilityScores);
    }

    [Fact]
    public void AskForMissingRaceSpellAbility_WithNonePickedForALegacyThatAsks_MarksTheSpellsStepOnce()
    {
        // Arrange - a tiefling built before its legacy's ability was asked for
        var edit = EditOfATiefling(raceSpellAbilityId: null);

        // Act
        edit.AskForMissingRaceSpellAbility(Tiefling(["INT", "WIS", "CHA"]));
        edit.AskForMissingRaceSpellAbility(Tiefling(["INT", "WIS", "CHA"]));

        // Assert
        edit.ChoicesNeeded.Should().Equal(DraftChoice.Spells);
    }

    [Theory]
    [InlineData("CHA", true)]
    [InlineData(null, false)]
    public void AskForMissingRaceSpellAbility_WithThePickMadeOrNoneToMake_MarksNothing(string? picked, bool legacyAsks)
    {
        // Arrange
        var edit = EditOfATiefling(picked);

        // Act
        edit.AskForMissingRaceSpellAbility(Tiefling(legacyAsks ? ["INT", "WIS", "CHA"] : []));

        // Assert
        edit.ChoicesNeeded.Should().BeEmpty();
    }

    // Saved before the class's languages were asked for, with only the background's two picks: a
    // 2014 ranger past level 1, a 2024 rogue, and a 2024 ranger past level 2. The grants are
    // (level, picks), as Classes.json has them
    public static TheoryData<int, int[][]> ClassesWithPicksNeverMade => new()
    {
        { 4, [[1, 1], [6, 1], [14, 1]] },
        { 3, [[1, 1]] },
        { 4, [[2, 2]] },
    };

    [Theory]
    [MemberData(nameof(ClassesWithPicksNeverMade))]
    public void LevelUp_ACharacterSavedWithoutItsClassesLanguages_AsksForThemThoughTheLevelBringsNone(int level, int[][] grants)
    {
        // Arrange
        var edit = EditOfAnAcolyte(level, ["elvish-phb", "dwarvish-phb"]);
        var @class = ClericGiving(grants);

        // Act
        edit.AskForMissingLanguages(HalfElf(), Acolyte(), @class, []);
        edit.AskForMissingLanguages(HalfElf(), Acolyte(), @class, []);
        var markedInTheEdit = edit.ChoicesNeeded.ToList();
        edit.LevelUp(@class, Life(), StandardArray());

        // Assert
        markedInTheEdit.Should().Equal(DraftChoice.Languages);
        @class.ChoicesGainedAt(level + 1, Life(), StandardArray()).Should().BeEmpty("this level alone has no pick");
        edit.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Languages);
    }

    [Theory]
    [InlineData(1, new[] { "elvish-phb", "dwarvish-phb" })]
    [InlineData(4, new[] { "elvish-phb", "dwarvish-phb", "giant-phb", "orc-phb" })]
    public void AskForMissingLanguages_WithEveryPickMade_MarksNothing(int level, string[] picks)
    {
        // Arrange - two for the background, and the class's two from level 2
        var edit = EditOfAnAcolyte(level, picks);

        // Act
        edit.AskForMissingLanguages(HalfElf(), Acolyte(), ClericGiving([[2, 2]]), []);

        // Assert
        edit.ChoicesNeeded.Should().BeEmpty();
    }

    [Theory]
    [InlineData("giant-phb", true)]
    [InlineData("elvish-phb", false)]
    public void AskForMissingLanguages_WithAPickTheCharacterIsGivenByNow_MarksTheLanguagesStep(string given, bool isMarked)
    {
        // Arrange - every pick made, and one of them is what the subclass has come to teach
        var edit = EditOfAnAcolyte(4, ["giant-phb", "dwarvish-phb"]);

        // Act
        edit.AskForMissingLanguages(HalfElf(), Acolyte(), Cleric(), [given]);

        // Assert
        edit.ChoicesNeeded.Should().Equal(isMarked ? [DraftChoice.Languages] : []);
    }

    [Fact]
    public void AskForMissingProficiencies_Twice_MarksTheStepOnce()
    {
        // Arrange
        var edit = EditOfAnAcolyte(4, ["giant-phb", "dwarvish-phb"]);

        // Act
        edit.AskForMissingProficiencies();
        edit.AskForMissingProficiencies();

        // Assert
        edit.ChoicesNeeded.Should().Equal(DraftChoice.Proficiencies);
    }

    [Theory]
    [InlineData(2, new[] { "Common", "Giant" }, 2)]
    [InlineData(3, new[] { "Common", "Giant", "Giant" }, 4)]
    public void LanguagesOfASubclass_AddWhatItTeachesAndLetsPickByTheLevel(int level, string[] given, int owed)
    {
        // Arrange - the acolyte's two; from level 3 one pick, and another for the Giant the race taught
        var race = HalfElf();
        race.RaceLanguages = [new RaceLanguage { RaceId = race.Id, Language = "Common" }, new RaceLanguage { RaceId = race.Id, Language = "Giant" }];
        var life = Life();
        life.LanguageGrants = [new ClassLanguageGrant { Level = 3, Languages = ["Giant"], ChoiceCount = 1, ReplacedWhenKnown = true }];
        var cleric = Cleric();
        cleric.Subclasses = [life];
        var draft = EditOfAnAcolyte(level, []);

        // Act & Assert
        draft.LanguagesGiven(race, Acolyte(), cleric).Where(l => l != "any").Should().Equal(given);
        draft.LanguageChoicesOwed(race, Acolyte(), cleric).Should().Be(owed);
        draft.LanguagesGiven(race: null, background: null, @class: null).Should().BeEmpty();
    }

    [Fact]
    public void LanguageChoicesOwed_AddsTheRacesSubracesBackgroundsAndClassesByTheLevel()
    {
        // Arrange - a race's one, a subrace's one, a background's two and a class's two from level 2
        var race = HalfElf();
        race.LanguageChoiceCount = 1;
        race.Subraces = [new Subrace { Id = "high", Name = "High", RaceId = race.Id, LanguageChoiceCount = 1 }];
        var draft = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        draft.SetRace(race.Id, "high");

        // Act & Assert - nothing for what is not chosen yet, the level included
        draft.LanguageChoicesOwed(null, null, null).Should().Be(0);
        draft.LanguageChoicesOwed(race, Acolyte(), ClericGiving([[2, 2]])).Should().Be(4);
        draft.SetNameAndLevel("Aldo", 1);
        draft.LanguageChoicesOwed(race, Acolyte(), ClericGiving([[2, 2]])).Should().Be(4);
        draft.SetNameAndLevel("Aldo", 2);
        draft.LanguageChoicesOwed(race, Acolyte(), ClericGiving([[2, 2]])).Should().Be(6);
    }

    [Fact]
    public void StartEdit_FromAnUnfinishedDraft_Throws()
    {
        // Arrange
        var draft = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);

        // Act
        var act = () => CharacterDraft.StartEdit(draft, FakeTimeProvider);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void StartEdit_FromACharacter_KeepsWhatItStoresAndMarksTheRest()
    {
        // Arrange
        var character = Character.Create(
            UserId, "Mirabel", 4, RulesEdition.Edition2014, "elf", "elf_high", "wizard", "wizard_evocation", "sage",
            new Dictionary<string, int> { ["STR"] = 8, ["DEX"] = 16, ["CON"] = 14, ["INT"] = 17, ["WIS"] = 12, ["CHA"] = 10 },
            FakeTimeProvider);
        character.SetSize("Medium");

        // Act
        var edit = CharacterDraft.StartEdit(character, ["XGE", "PHB"], FakeTimeProvider);

        // Assert
        edit.CharacterId.Should().Be(character.Id);
        edit.CreatedByUserId.Should().Be(UserId);
        edit.IsCompleted.Should().BeFalse();
        edit.Name.Should().Be("Mirabel");
        edit.Level.Should().Be(4);
        edit.Edition.Should().Be(RulesEdition.Edition2014);
        edit.AllowedSources.Should().Equal("PHB", "XGE");
        edit.RaceId.Should().Be("elf");
        edit.SubraceId.Should().Be("elf_high");
        edit.Size.Should().Be("Medium");
        edit.ClassId.Should().Be("wizard");
        edit.SubclassId.Should().Be("wizard_evocation");
        edit.BackgroundId.Should().Be("sage");
        edit.BaseAbilityScores.Should().BeEmpty("the character keeps only its final scores");
        edit.SelectedSpellIds.Should().BeEmpty();
        edit.ChoicesNeeded.Should().Equal(DraftChoice.NotKeptByCharacter);
    }

    // A row per step: saving it takes its mark away and leaves the others
    public static TheoryData<string, Action<CharacterDraft>> StepSaves => new()
    {
        { DraftChoice.Race, d => d.SetRace("elf", "elf_high") },
        { DraftChoice.Race, d => d.SetSubrace("elf_wood") },
        { DraftChoice.Background, d => d.SetBackground("sage") },
        { DraftChoice.Languages, d => d.SetLanguages(["dwarvish-phb"]) },
        { DraftChoice.AbilityScores, d => d.SetBaseAbilityScores(StandardArray(), AbilityScoreMethod.StandardArray) },
        { DraftChoice.Proficiencies, d => d.SetClassProficiencies(["arcana", "history"]) },
        { DraftChoice.Proficiencies, d => d.ChooseTools([]) },
        { DraftChoice.Improvements, d => d.SetFeats([]) },
        { DraftChoice.Improvements, d => d.SetAbilityScoreImprovements([]) },
        { DraftChoice.Improvements, d => d.ChooseFightingStyles([]) },
        { DraftChoice.Spells, d => d.SetSpells(["fire_bolt"]) },
        { DraftChoice.Spells, d => d.ChooseBonusSpells([], []) },
    };

    [Theory]
    [MemberData(nameof(StepSaves))]
    public void SavingAStep_TakesAwayOnlyItsMark(string choice, Action<CharacterDraft> save)
    {
        // Arrange
        var character = Character.Create(
            UserId, "Mirabel", 4, RulesEdition.Edition2014, "elf", "elf_high", "wizard", "wizard_evocation", "sage",
            StandardArray(), FakeTimeProvider);
        var edit = CharacterDraft.StartEdit(character, [], FakeTimeProvider);

        // Act
        save(edit);

        // Assert
        edit.ChoicesNeeded.Should().Equal(DraftChoice.NotKeptByCharacter.Where(c => c != choice));
    }

    [Fact]
    public void MarkAsCompleted_AnEdit_ClearsItsMarks()
    {
        // Arrange - finalize passes only once nothing is missing
        var character = Character.Create(
            UserId, "Mirabel", 4, RulesEdition.Edition2014, "elf", null, "wizard", null, "sage", StandardArray(), FakeTimeProvider);
        var edit = CharacterDraft.StartEdit(character, [], FakeTimeProvider);

        // Act
        edit.MarkAsCompleted(character.Id);

        // Assert
        edit.ChoicesNeeded.Should().BeEmpty();
        edit.IsCompleted.Should().BeTrue();
        edit.CharacterId.Should().Be(character.Id);
    }

    [Fact]
    public void LevelUp_AnEditOfABuild_RaisesTheLevelByOneAndKeepsEveryPick()
    {
        // Arrange - SetNameAndLevel would clear the improvements, spells and styles
        var build = CompletedBuild();
        var edit = CharacterDraft.StartEdit(build, FakeTimeProvider);

        // Act
        edit.LevelUp(Cleric(), Life(), StandardArray());

        // Assert
        edit.Level.Should().Be(5);
        edit.Should().BeEquivalentTo(build, options => options
            .ComparingByMembers<CharacterDraft>()
            .Excluding(d => d.Id)
            .Excluding(d => d.Level)
            .Excluding(d => d.IsCompleted)
            .Excluding(d => d.IsLevelUp)
            .Excluding(d => d.HitDieLevels)
            .Excluding(d => d.LevelUpChoices)
            .Excluding(d => d.ChoicesNeeded)
            .Excluding(d => d.CreatedAt)
            .Excluding(d => d.UpdatedAt));
    }

    [Fact]
    public void LevelUp_ALevelWithNothingElseToPick_AsksOnlyForTheHitPoints()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);

        // Act
        edit.LevelUp(Cleric(), Life(), StandardArray());

        // Assert
        edit.IsLevelUp.Should().BeTrue();
        edit.LevelUpChoices.Should().Equal(DraftChoice.HitPoints);
        edit.ChoicesNeeded.Should().Equal(DraftChoice.HitPoints);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void LevelUp_ASpellPickedBeforeTheClassGaveItAsAlwaysPrepared_AsksForTheSpellsToSwapIt(int givenFromLevel, bool asksForSpells)
    {
        // Arrange - Cure Wounds was picked, then the class data came to prepare it; no spell count changes at 5,
        // so without this the level-up would offer no step to swap it and finalize would refuse it
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        var cleric = Cleric();
        cleric.AlwaysPreparedSpells = [new ClassSpell { SpellId = "cure_wounds", Level = givenFromLevel }];

        // Act
        edit.LevelUp(cleric, Life(), StandardArray());

        // Assert - a spell given only from a later level is still an ordinary pick
        edit.LevelUpChoices.Contains(DraftChoice.Spells).Should().Be(asksForSpells);
        edit.ChoicesNeeded.Contains(DraftChoice.Spells).Should().Be(asksForSpells);
    }

    [Fact]
    public void LevelUp_ALevelWithAnImprovement_AsksForTheHitPointsAndTheImprovement()
    {
        // Arrange - the class data gives this cleric an improvement at 5
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        var cleric = Cleric();
        cleric.AsiLevels = [5];

        // Act
        edit.LevelUp(cleric, Life(), StandardArray());

        // Assert
        edit.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Improvements);
        edit.ChoicesNeeded.Should().Equal(DraftChoice.HitPoints, DraftChoice.Improvements);
    }

    [Fact]
    public void LevelUp_AnOlderCharactersEdit_AlsoAsksForWhatTheEditCouldNotFillIn()
    {
        // Arrange - no build is kept, so the edit already marks the steps it could not fill in
        var character = Character.Create(
            UserId, "Mirabel", 4, RulesEdition.Edition2014, "elf", null, "cleric", "cleric_life", "sage", StandardArray(), FakeTimeProvider);
        var edit = CharacterDraft.StartEdit(character, [], FakeTimeProvider);

        // Act
        edit.LevelUp(Cleric(), Life(), character.AbilityScores);

        // Assert
        edit.LevelUpChoices.Should().Equal(DraftChoice.NotKeptByCharacter.Prepend(DraftChoice.HitPoints));
        edit.ChoicesNeeded.Should().Equal(edit.LevelUpChoices);
    }

    [Fact]
    public void LevelUp_AtTheHighestLevel_Throws()
    {
        // Arrange
        var character = Character.Create(
            UserId, "Mirabel", CharacterDraft.MaxLevel, RulesEdition.Edition2014, "elf", null, "cleric", "cleric_life", "sage",
            StandardArray(), FakeTimeProvider);
        var edit = CharacterDraft.StartEdit(character, [], FakeTimeProvider);

        // Act
        var act = () => edit.LevelUp(Cleric(), Life(), StandardArray());

        // Assert
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void LevelUp_ANewCharactersDraft_Throws()
    {
        // Arrange - only a saved character levels up
        var draft = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        draft.SetNameAndLevel("Mirabel", 4);
        draft.SetClass("cleric");

        // Act
        var act = () => draft.LevelUp(Cleric(), Life(), StandardArray());

        // Assert
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void LevelUp_TwiceOnOneDraft_Throws()
    {
        // Arrange - each level-up starts again from the saved character
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        edit.LevelUp(Cleric(), Life(), StandardArray());

        // Act
        var act = () => edit.LevelUp(Cleric(), Life(), StandardArray());

        // Assert
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void LevelUp_WithAnotherClass_Throws()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        var wizard = Cleric();
        wizard.Id = "wizard";

        // Act
        var act = () => edit.LevelUp(wizard, Life(), StandardArray());

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void HitDieLevels_OnALevelUp_IsTheNewLevelOnly()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);

        // Act
        edit.LevelUp(Cleric(), Life(), StandardArray());

        // Assert
        edit.HitDieLevels.Should().Equal([5]);
    }

    [Fact]
    public void HitDieLevels_OnAnEdit_IsEveryLevelFromTwo()
    {
        // Arrange - level 1 is the die's maximum
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);

        // Act
        var levels = edit.HitDieLevels;

        // Assert
        levels.Should().Equal([2, 3, 4]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1)]
    public void HitDieLevels_WithNoLevelAboveOne_IsEmpty(int? level)
    {
        // Arrange
        var draft = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);

        if (level is { } chosen)
        {
            draft.SetNameAndLevel("Brother Aldo", chosen);
        }

        // Act
        var levels = draft.HitDieLevels;

        // Assert
        levels.Should().BeEmpty();
    }

    [Fact]
    public void SetHitDieResults_OnALevelUp_KeepsItForTheNewLevelAndTakesAwayItsMark()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        edit.LevelUp(Cleric(), Life(), StandardArray());

        // Act
        edit.SetHitDieResults(new Dictionary<int, int> { [5] = 7 });

        // Assert
        edit.HitDieResults.Should().Equal(new Dictionary<int, int> { [5] = 7 });
        edit.ChoicesNeeded.Should().BeEmpty();
        edit.LevelUpChoices.Should().Equal([DraftChoice.HitPoints], "the level-up still shows the step");
    }

    [Fact]
    public void SetHitDieResults_OnAnEdit_ReplacesTheResultsSoALevelLeftOutTakesTheFixedValue()
    {
        // Arrange - level 3 was rolled before
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        edit.SetHitDieResults(new Dictionary<int, int> { [3] = 2 });

        // Act
        edit.SetHitDieResults(new Dictionary<int, int> { [2] = 8, [4] = 1 });

        // Assert
        edit.HitDieResults.Should().Equal(new Dictionary<int, int> { [2] = 8, [4] = 1 });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void SetHitDieResults_OnAnEditForALevelItDoesNotRoll_Throws(int level)
    {
        // Arrange - a level 4 character rolls for levels 2 to 4
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);

        // Act
        var act = () => edit.SetHitDieResults(new Dictionary<int, int> { [level] = 5 });

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SetHitDieResults_OnALevelUpForAnEarlierLevel_Throws()
    {
        // Arrange - the levels below were kept when they were reached
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        edit.LevelUp(Cleric(), Life(), StandardArray());

        // Act
        var act = () => edit.SetHitDieResults(new Dictionary<int, int> { [4] = 5, [5] = 5 });

        // Assert
        act.Should().Throw<ArgumentException>();
        edit.HitDieResults.Should().BeEmpty();
    }

    [Fact]
    public void SetHitDieResults_OnALevelUpWithoutItsLevel_Throws()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        edit.LevelUp(Cleric(), Life(), StandardArray());

        // Act
        var act = () => edit.SetHitDieResults(new Dictionary<int, int>());

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SetHitDieResults_BelowOne_Throws()
    {
        // Arrange
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        edit.LevelUp(Cleric(), Life(), StandardArray());

        // Act
        var act = () => edit.SetHitDieResults(new Dictionary<int, int> { [5] = 0 });

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void SetHitDieResults_OnAnEditWithOneResultBelowOne_Throws()
    {
        // Arrange - level 2's roll is fine, level 3's is not
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);

        // Act
        var act = () => edit.SetHitDieResults(new Dictionary<int, int> { [2] = 5, [3] = 0 });

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MarkAsCompleted_ALevelUp_LeavesABuildThatIsNoLevelUp()
    {
        // Arrange - an edit of it later is a plain edit
        var edit = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        edit.LevelUp(Cleric(), Life(), StandardArray());
        edit.SetHitDieResults(new Dictionary<int, int> { [5] = 8 });

        // Act
        edit.MarkAsCompleted(CharacterId);

        // Assert
        edit.IsLevelUp.Should().BeFalse();
        edit.LevelUpChoices.Should().BeEmpty();
        edit.HitDieResults.Should().Equal(new Dictionary<int, int> { [5] = 8 });
    }

    [Fact]
    public void StartEdit_FromALevelledUpBuild_CopiesItsHitDieResults()
    {
        // Arrange
        var levelUp = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        levelUp.LevelUp(Cleric(), Life(), StandardArray());
        levelUp.SetHitDieResults(new Dictionary<int, int> { [5] = 3 });
        levelUp.MarkAsCompleted(CharacterId);

        // Act
        var edit = CharacterDraft.StartEdit(levelUp, FakeTimeProvider);
        edit.HitDieResults[5] = 8;

        // Assert
        edit.IsLevelUp.Should().BeFalse();
        levelUp.HitDieResults.Should().Equal(new Dictionary<int, int> { [5] = 3 }, "the edit shares no list with its build");
    }

    [Fact]
    public void SetNameAndLevel_ALowerLevel_DropsTheHitDieResultsAboveIt()
    {
        // Arrange - a character levelled up to 5 then 6
        var levelUp = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        levelUp.LevelUp(Cleric(), Life(), StandardArray());
        levelUp.SetHitDieResults(new Dictionary<int, int> { [5] = 3 });
        levelUp.MarkAsCompleted(CharacterId);
        var secondLevelUp = CharacterDraft.StartEdit(levelUp, FakeTimeProvider);
        secondLevelUp.LevelUp(Cleric(), Life(), StandardArray());
        secondLevelUp.SetHitDieResults(new Dictionary<int, int> { [6] = 5 });
        secondLevelUp.MarkAsCompleted(CharacterId);
        var edit = CharacterDraft.StartEdit(secondLevelUp, FakeTimeProvider);

        // Act
        edit.SetNameAndLevel("Brother Aldo", 5);

        // Assert
        edit.HitDieResults.Should().Equal(new Dictionary<int, int> { [5] = 3 });
    }

    [Fact]
    public void SetClass_AnotherClass_DropsTheHitDieResults()
    {
        // Arrange - they were rolled on the old class's die
        var levelUp = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        levelUp.LevelUp(Cleric(), Life(), StandardArray());
        levelUp.SetHitDieResults(new Dictionary<int, int> { [5] = 3 });
        levelUp.MarkAsCompleted(CharacterId);
        var edit = CharacterDraft.StartEdit(levelUp, FakeTimeProvider);

        // Act
        edit.SetClass("wizard");

        // Assert
        edit.HitDieResults.Should().BeEmpty();
    }

    [Fact]
    public void SetClass_AnotherClassOnALevelUp_Throws()
    {
        // Arrange - a level of another class would be multiclassing
        var levelUp = CharacterDraft.StartEdit(CompletedBuild(), FakeTimeProvider);
        levelUp.LevelUp(Cleric(), Life(), StandardArray());

        // Act
        var act = () => levelUp.SetClass("wizard");

        // Assert
        levelUp.AllowsClass("wizard").Should().BeFalse();
        levelUp.AllowsClass("cleric").Should().BeTrue();
        act.Should().Throw<InvalidOperationException>();
        levelUp.ClassId.Should().Be("cleric");
    }

    [Fact]
    public void SetSubclass_WhereThereWasNone_KeepsTheSpellsAndFightingStylesAndTakesAwayItsMark()
    {
        // Arrange - a level-up to a fighter's third level keeps its style from level 1
        var draft = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        draft.SetClass("fighter");
        draft.ChooseFightingStyles(["defense_2014"]);
        draft.SetSpells(["fire_bolt"]);

        // Act
        draft.SetSubclass("eldritch_knight");

        // Assert
        draft.SubclassId.Should().Be("eldritch_knight");
        draft.FightingStyleIds.Should().Equal("defense_2014");
        draft.SelectedSpellIds.Should().Equal("fire_bolt");
    }

    [Fact]
    public void StartEdit_FromACavalierWhoTookTheLanguage_KeepsThatAnswer()
    {
        // Arrange
        var build = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        build.SetClass("fighter", "cavalier", takesLanguageInsteadOfSkill: true);
        build.SetBaseAbilityScores(StandardArray(), AbilityScoreMethod.StandardArray);
        build.MarkAsCompleted(CharacterId);

        // Act
        var edit = CharacterDraft.StartEdit(build, FakeTimeProvider);

        // Assert
        edit.TakesLanguageInsteadOfSkill.Should().BeTrue();
        edit.ChoicesNeeded.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, true, new[] { DraftChoice.Languages, DraftChoice.Proficiencies })]
    [InlineData(true, false, new string[0])]
    [InlineData(false, true, new string[0])]
    public void SetSubclass_ChangingBetweenTheSkillAndTheLanguage_MarksBothStepsOfAnEdit(bool isEdit, bool takesLanguage, string[] expected)
    {
        // Arrange - a Cavalier saved with its skill
        var build = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        build.SetClass("fighter", "cavalier");
        build.SetBaseAbilityScores(StandardArray(), AbilityScoreMethod.StandardArray);
        build.MarkAsCompleted(CharacterId);
        var draft = isEdit ? CharacterDraft.StartEdit(build, FakeTimeProvider) : CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);

        // Act
        draft.SetClass("fighter", "cavalier", takesLanguage);

        // Assert
        draft.TakesLanguageInsteadOfSkill.Should().Be(takesLanguage);
        draft.ChoicesNeeded.Should().BeEquivalentTo(expected);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void LanguageChoicesOwed_ACavalierTakingTheLanguage_OwesIt(bool takesLanguage, int owed)
    {
        // Arrange
        var fighter = new Class
        {
            Id = "fighter",
            Name = "Fighter",
            Edition = RulesEdition.Edition2014,
            HitDie = "1d10",
            SubclassLevel = 3,
            Subclasses =
            [
                new Subclass
                {
                    Id = "cavalier",
                    Name = "Cavalier",
                    ClassId = "fighter",
                    ProficiencyGrants = [new SubclassProficiencyGrant { Level = 3, Choice = new() { Count = 1, Options = ["history"] }, LanguagesInstead = 1 }],
                },
            ],
        };
        var draft = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        draft.SetNameAndLevel("Tamsin", 3);
        draft.SetClass("fighter", "cavalier", takesLanguage);

        // Act
        var result = draft.LanguageChoicesOwed(null, null, fighter);

        // Assert
        result.Should().Be(owed);
    }

    [Fact]
    public void ChooseEdition_AnotherEdition_DropsTheLanguageInPlaceOfTheSkill()
    {
        // Arrange
        var draft = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        draft.ChooseEdition(RulesEdition.Edition2014);
        draft.SetClass("fighter", "cavalier", takesLanguageInsteadOfSkill: true);

        // Act
        draft.ChooseEdition(RulesEdition.Edition2024);

        // Assert
        draft.SubclassId.Should().BeNull();
        draft.TakesLanguageInsteadOfSkill.Should().BeFalse();
    }

    // The 2014 cleric's rules data as far as a level-up reads it: its subclass comes at level 1,
    // and no level has an improvement unless a test gives it one
    private static Class Cleric() => new()
    {
        Id = "cleric",
        Name = "Cleric",
        Edition = RulesEdition.Edition2014,
        HitDie = "1d8",
        SubclassLevel = 1,
    };

    private static Subclass Life() => new() { Id = "cleric_life", Name = "Life Domain", ClassId = "cleric" };

    // The cleric above, with language picks at these (level, count) pairs
    private static Class ClericGiving(int[][] languageGrants)
    {
        var cleric = Cleric();
        cleric.LanguageGrants = [.. languageGrants.Select(g => new ClassLanguageGrant { Level = g[0], ChoiceCount = g[1] })];
        return cleric;
    }

    private static Race HalfElf() => new() { Id = "half_elf", Name = "Half-Elf", Edition = RulesEdition.Edition2014, Size = "Medium" };

    private static Background Acolyte() =>
        new() { Id = "acolyte", Name = "Acolyte", Edition = RulesEdition.Edition2014, Languages = ["any", "any"] };

    private static CharacterDraft EditOfAnAcolyte(int level, string[] languageIds)
    {
        var build = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        build.ChooseEdition(RulesEdition.Edition2014);
        build.SetNameAndLevel("Brother Aldo", level);
        build.SetRace("half_elf");
        build.SetClass("cleric", "cleric_life");
        build.SetBackground("acolyte");
        build.SetBaseAbilityScores(StandardArray(), AbilityScoreMethod.StandardArray);
        build.SetLanguages([.. languageIds]);
        build.MarkAsCompleted(CharacterId);
        return CharacterDraft.StartEdit(build, FakeTimeProvider);
    }

    private static Dictionary<string, int> StandardArray() =>
        new() { ["STR"] = 15, ["DEX"] = 14, ["CON"] = 13, ["INT"] = 12, ["WIS"] = 10, ["CHA"] = 8 };

    private static CharacterDraft EditOfATiefling(string? raceSpellAbilityId)
    {
        var build = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        build.ChooseEdition(RulesEdition.Edition2024);
        build.SetRace("tiefling_2024", "tiefling_infernal_legacy_2024");
        build.SetBaseAbilityScores(StandardArray(), AbilityScoreMethod.StandardArray);
        build.ChooseBonusSpells([], [], raceSpellAbilityId);
        build.MarkAsCompleted(CharacterId);
        return CharacterDraft.StartEdit(build, FakeTimeProvider);
    }

    private static Race Tiefling(List<string> legacyAbilityOptions) => new()
    {
        Id = "tiefling_2024",
        Name = "Tiefling",
        Edition = RulesEdition.Edition2024,
        Size = "Medium",
        Subraces =
        [
            new Subrace
            {
                Id = "tiefling_infernal_legacy_2024",
                Name = "Infernal Legacy",
                RaceId = "tiefling_2024",
                SpellcastingAbilityOptions = legacyAbilityOptions,
            },
        ],
    };

    // A finalized draft with a choice in every list, nested ones included
    private static CharacterDraft CompletedBuild()
    {
        var build = CharacterDraft.CreateEmpty(UserId, FakeTimeProvider);
        build.SetNameAndLevel("Brother Aldo", 4);
        build.ChooseEdition(RulesEdition.Edition2014);
        build.AllowBooks(["XGE"], new DraftChoiceSources(null, null, null, null, null, new Dictionary<string, string>(), new Dictionary<string, string>()));
        build.SetRace("half_elf", abilityIncreases: new Dictionary<string, int> { ["WIS"] = 1, ["CON"] = 1 });
        build.SetRaceSkills(["insight", "perception"]);
        build.SetClass("cleric", "cleric_life");
        build.SetBackground("acolyte");
        build.SetBaseAbilityScores(StandardArray(), AbilityScoreMethod.StandardArray);
        build.SetClassProficiencies(["medicine", "religion"]);
        build.SetLanguages(["elvish-phb", "dwarvish-phb"]);
        build.ChooseTools([["flute"]]);
        build.SetFeats(["magic_initiate_2014"], [[]], [new FeatProficiencyPick { FeatId = "skilled_2014", ProficiencyIds = ["arcana"] }]);
        build.SetAbilityScoreImprovements([new Dictionary<string, int> { ["STR"] = 2 }]);
        build.SetSpells(["sacred_flame", "cure_wounds"]);
        build.ChooseBonusSpells(["light"], [new FeatSpellPick { FeatId = "magic_initiate_2014", ClassId = "cleric", SpellIds = ["guidance", "bless"] }], "WIS");
        build.MarkAsCompleted(CharacterId);
        return build;
    }
}
