using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseExpertise;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseLanguages;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseProficiencies;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseTools;
using CharacterCreatorApp.Application.Features.CharacterCreation.FinalizeCharacter;
using CharacterCreatorApp.Application.Features.CharacterCreation.GetDraftChoicesOwed;
using CharacterCreatorApp.Application.Features.CharacterCreation.GetExpertiseChoices;
using CharacterCreatorApp.Application.Features.CharacterCreation.GetToolChoices;
using CharacterCreatorApp.Application.Features.CharacterManagement.EditCharacter;
using CharacterCreatorApp.Application.Features.CharacterManagement.LevelUpCharacter;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Characters;
using CharacterCreatorApp.Application.ReadModels.Languages;
using CharacterCreatorApp.Application.ReadModels.Proficiencies;
using CharacterCreatorApp.Domain.Common.Results;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Proficiencies;
using CharacterCreatorApp.Domain.DomainModels.Races;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

using Microsoft.Extensions.Time.Testing;

using Moq;

namespace CharacterCreatorApp.Application.UnitTests.Handlers;

/// <summary>
/// What a subclass gives and lets the player pick, from the steps to the saved character and back
/// to its edit and level-up (#178), for a human soldier (Athletics and Intimidation) with the
/// grants Subclasses.json has: a Lore bard's three skills, a Knowledge cleric's two skills with
/// expertise and two languages, a Nature cleric's skill, a Tempest cleric's armour, a Scout's
/// expertise and an Armorer's tool. The class's own skills are counted by its level here too: a
/// barbarian's third, at level 3 (#205).
/// </summary>
public class SubclassGrantsTests : IDisposable
{
    private static readonly string[] AllSkills = [.. Skill.All.Select(s => s.Id)];

    private readonly Mock<ICharacterRepository> _characterRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ICharacterDraftRepository> _draftRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IRaceRepository> _raceRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IClassRepository> _classRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IBackgroundRepository> _backgroundRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IFeatRepository> _featRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ISpellRepository> _spellRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ILanguageRepository> _languageRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IProficiencyRepository> _proficiencyRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new(MockBehavior.Strict);
    private readonly Mock<IUserContext> _userContextMock = new(MockBehavior.Strict);
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));
    private readonly CancellationTokenSource _cts = new();

    private readonly Guid _userId = new("00000000-0000-0000-0000-000000000001");
    private Character? _created;
    private CharacterDraft? _opened;

    public SubclassGrantsTests()
    {
        _userContextMock.Setup(x => x.UserId).Returns(_userId);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(_cts.Token)).Returns(Task.CompletedTask);
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("human", _cts.Token)).ReturnsAsync(Human());
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("soldier", _cts.Token)).ReturnsAsync(Soldier());
        _languageRepositoryMock.Setup(r => r.GetChoosableAsync(RulesEdition.Edition2014, _cts.Token)).ReturnsAsync(Languages());
        _languageRepositoryMock.Setup(r => r.GetAllForEditionAsync(RulesEdition.Edition2014, _cts.Token)).ReturnsAsync(Languages());
        _featRepositoryMock.Setup(r => r.GetByIdsAsync(It.Is<IEnumerable<string>>(ids => !ids.Any()), _cts.Token)).ReturnsAsync([]);
        _characterRepositoryMock
            .Setup(r => r.Create(It.IsAny<Character>(), _cts.Token))
            .Callback<Character, CancellationToken>((character, _) => _created = character)
            .Returns(Task.CompletedTask);
        _draftRepositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<CharacterDraft>(), _cts.Token))
            .Callback<CharacterDraft, CancellationToken>((draft, _) => _opened = draft)
            .Returns(Task.CompletedTask);
    }

    [Fact]
    public async Task ChooseTools_ALoreBardsThreeSkillsAfterItsInstruments_SavesBothPicks()
    {
        // Arrange
        var draft = ArrangeDraft(Bard(), "lore", level: 3);

        // Act
        var result = await ChooseToolsAsync(draft, ["drum", "flute", "lute"], ["arcana", "history", "stealth"]);

        // Assert
        result.Should().BeNull();
        draft.ToolPicks.Should().BeEquivalentTo(
            new List<List<string>> { new() { "drum", "flute", "lute" }, new() { "arcana", "history", "stealth" } }, o => o.WithStrictOrdering());
    }

    [Theory]
    [InlineData("athletics", "Soldier")]
    [InlineData("deception", "the Bard proficiency picks")]
    [InlineData("perception", "a feat's skill or tool picks")]
    public async Task ChooseTools_ASkillTheLoreBardHasAlready_ReturnsProficiencyAlreadyGiven(string skill, string source)
    {
        // Arrange - from the background, the class's own picks, or the Skilled feat
        var draft = ArrangeDraft(Bard(), "lore", level: 3);
        draft.SetClassProficiencies(["deception", "performance", "persuasion"]);
        draft.SetFeats(["skilled"], proficiencyPicks: [new FeatProficiencyPick { FeatId = "skilled", ProficiencyIds = ["perception"] }]);

        // Act
        var result = await SendToolsAsync(draft, ["drum", "flute", "lute"], ["arcana", "history", skill]);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors[0].Code.Should().Be("CharacterDraft.ProficiencyAlreadyGiven");
        result.Errors[0].Description.Should().Be($"{skill} comes with {source} already; pick another in its place.");
        draft.ToolPicks.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("arcana history", "CharacterDraft.InvalidToolPick")]
    [InlineData("arcana history history", "CharacterDraft.InvalidToolPick")]
    [InlineData("arcana history drum", "CharacterDraft.InvalidToolPick")]
    [InlineData("", "Character.ToolChoicesIncomplete")]
    public async Task ChooseTools_NotThreeSkillsForTheLoreBard_ReturnsWhy(string skills, string expectedCode)
    {
        // Arrange
        var draft = ArrangeDraft(Bard(), "lore", level: 3);
        List<string> instruments = ["drum", "flute", "lute"];

        // Act
        var result = skills.Length == 0
            ? await ChooseToolsAsync(draft, instruments)
            : await ChooseToolsAsync(draft, instruments, [.. skills.Split(' ')]);

        // Assert
        result.Should().Be(expectedCode);
        draft.ToolPicks.Should().BeEmpty();
    }

    [Fact]
    public async Task ChooseTools_BeforeTheLevelOfTheFeature_TakesNoPickForIt()
    {
        // Arrange - Royal Envoy comes at 7, so at 6 the fighter picks nothing
        var draft = ArrangeDraft(PurpleDragonFighter(), "purple-dragon-knight", level: 6);

        // Act
        var result = await ChooseToolsAsync(draft);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task ChooseProficiencies_ASkillTheSubclassGives_ReturnsProficiencyAlreadyGiven()
    {
        // Arrange
        var draft = ArrangeDraft(Monk(), "mercy", level: 3);

        // Act
        var result = await SendProficienciesAsync(draft, "stealth", "insight");

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors[0].Code.Should().Be("CharacterDraft.ProficiencyAlreadyGiven");
        result.Errors[0].Description.Should().Be("insight comes with Way of Mercy already; pick another in its place.");
        draft.SelectedClassProficiencyIds.Should().BeEmpty();
    }

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public async Task GetToolChoices_ForALoreBard_ListsItsSkillsAfterTheInstrumentsLessWhatItHasFromOtherSteps(int level)
    {
        // Arrange
        var draft = ArrangeDraft(Bard(), "lore", level);
        ArrangeProficiencies();

        // Act
        var choices = await ToolChoicesAsync(draft);

        // Assert - every skill but the soldier's two
        choices.Select(c => (c.OfferedBy, c.Count, c.AreSkills)).Should().Equal(("Bard", 3, false), ("College of Lore", 3, true));
        choices[1].Options.Select(o => o.Id).Should().BeEquivalentTo(AllSkills.Except(["athletics", "intimidation"]));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task GetToolChoices_ForAnArmorer_OffersAnotherToolOnlyWhenItKnowsSmithsTools(bool knowsThem, int expected)
    {
        // Arrange
        var background = Soldier();

        if (knowsThem)
        {
            background.BackgroundProficiencies.Add(new BackgroundProficiency { BackgroundId = "soldier", ProficiencyId = "smith_tools" });
        }

        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("soldier", _cts.Token)).ReturnsAsync(background);
        var draft = ArrangeDraft(Artificer(), "armorer", level: 3);
        ArrangeProficiencies();

        // Act
        var choices = await ToolChoicesAsync(draft);

        // Assert
        choices.Should().HaveCount(expected);
        choices.Should().AllSatisfy(c =>
        {
            (c.OfferedBy, c.Count, c.AreSkills).Should().Be(("Armorer", 1, false));
            c.Options.Select(o => o.Id).Should().BeEquivalentTo("brewer_supplies", "mason_tools");
        });
    }

    [Theory]
    [InlineData(new string[0], 2)]
    [InlineData(new[] { "arcana", "history" }, 2)]
    [InlineData(new[] { "arcana", "history", "nature" }, 1)]
    [InlineData(new[] { "arcana", "history", "nature", "religion" }, 0)]
    public async Task GetToolChoices_WithFewerOfTheKnowledgeSkillsLeft_AsksForWhatIsLeft(string[] raceSkills, int expected)
    {
        // Arrange - no other step of a level-up could free a skill of the four
        var draft = ArrangeDraft(Cleric(), "knowledge", level: 1);
        draft.SetRaceSkills([.. raceSkills]);
        ArrangeProficiencies();

        // Act
        var choices = await ToolChoicesAsync(draft);

        // Assert
        choices.Sum(c => c.Count).Should().Be(expected);
        choices.SelectMany(c => c.Options).Select(o => o.Id).Intersect(raceSkills).Should().BeEmpty();
    }

    [Theory]
    [InlineData("insight,persuasion", "arcana,history", "medicine,religion", "nature")]
    [InlineData("arcana,medicine", "insight,religion", "history,persuasion", "nature")]
    public async Task KnowledgeSkills_WhenTheClassNeedsOneOfTheLastTwo_AsksForTheOtherAndFinalizes(
        string raceSkills, string backgroundSkills, string classPicks, string domainPick)
    {
        // Arrange - a half-elf sage or acolyte: of the cleric's five skills two are left, which it
        // needs both of, and one of them is among the domain's last two
        ArrangeHumanWithSkillPicks(2);
        ArrangeBackgroundGiving(backgroundSkills.Split(','));
        var cleric = Offering(Cleric(), "history", "insight", "medicine", "persuasion", "religion");
        var draft = ArrangeDraft(cleric, "knowledge", level: 1);
        draft.SetRaceSkills([.. raceSkills.Split(',')]);
        draft.SetClassProficiencies([.. classPicks.Split(',')]);
        draft.SetLanguages(["giant-phb", "orc-phb"]);
        ArrangeProficiencies();

        // Act
        var choices = await ToolChoicesAsync(draft);
        var saved = await ChooseToolsAsync(draft, [domainPick]);
        var finalized = await FinalizeAsync(draft);

        // Assert
        choices.Should().ContainSingle().Which.Count.Should().Be(1);
        saved.Should().BeNull();
        finalized.Should().BeNull();
        _created!.ExpertiseIds.Should().Equal(domainPick);
    }

    [Theory]
    [InlineData("giant-phb,orc-phb", null)]
    [InlineData("giant-phb", "CharacterDraft.InvalidLanguageCount")]
    [InlineData("giant-phb,common-phb", "CharacterDraft.LanguagesAlreadyKnown")]
    public async Task ChooseLanguages_ForAKnowledgeCleric_TakesTheTwoItsDomainGives(string picks, string? expectedCode)
    {
        // Arrange - neither the human nor the soldier here has a pick of its own
        var draft = ArrangeDraft(Cleric(), "knowledge", level: 1);

        // Act
        var result = await ChooseLanguagesAsync(draft, picks.Split(','));

        // Assert
        result.Should().Be(expectedCode);
        draft.SelectedLanguageIds.Should().Equal(expectedCode is null ? picks.Split(',') : []);
    }

    [Fact]
    public async Task ChooseLanguages_TheOneTheSubclassTeaches_ReturnsLanguagesAlreadyKnown()
    {
        // Arrange - a Rune Knight knows Giant, and this human picks one language
        ArrangeHumanWithALanguagePick();
        var draft = ArrangeDraft(Fighter(), "rune-knight", level: 3);

        // Act
        var result = await ChooseLanguagesAsync(draft, "giant-phb");

        // Assert
        result.Should().Be("CharacterDraft.LanguagesAlreadyKnown");
        draft.SelectedLanguageIds.Should().BeEmpty();
    }

    [Fact]
    public async Task GetChoicesOwed_ForASubclass_CountsItsLanguagesAndNamesWhatItGives()
    {
        // Arrange
        ArrangeHumanWithALanguagePick();
        var runeKnight = ArrangeDraft(Fighter(), "rune-knight", level: 3);
        var knowledge = ArrangeDraft(Cleric(), "knowledge", level: 1);
        var tempest = ArrangeDraft(Cleric(), "tempest", level: 1);

        // Act
        var giant = await ChoicesOwedAsync(runeKnight);
        var two = await ChoicesOwedAsync(knowledge);
        var armour = await ChoicesOwedAsync(tempest);

        // Assert - one for the human each time
        (giant.Languages, two.Languages, armour.Languages).Should().Be((1, 3, 1));
        giant.KnownLanguageIds.Should().Equal("common-phb", "giant-phb");
        giant.SubclassProficiencyIds.Should().Equal("smith_tools");
        two.SubclassProficiencyIds.Should().BeEmpty();
        armour.SubclassProficiencyIds.Should().Equal("heavy-armor", "martial-weapons");
    }

    [Fact]
    public async Task GetExpertiseChoices_ForAScout_LeavesOutWhatItsSubclassGivesExpertiseIn()
    {
        // Arrange - a rogue with Stealth and Perception, the soldier's two and the Scout's two
        var draft = ArrangeDraft(Rogue(), "scout", level: 3);
        draft.SetClassProficiencies(["stealth", "perception"]);
        ArrangeProficiencies();

        // Act
        var options = await ExpertiseOptionsAsync(draft);

        // Assert
        options.Should().BeEquivalentTo("athletics", "intimidation", "perception", "stealth");
    }

    [Fact]
    public async Task GetExpertiseChoices_WithSurvivalPickedBeforeTheScoutGaveIt_StillOffersIt()
    {
        // Arrange - picked at level 1; a level-up to 3 brings no expertise pick to change it with
        var draft = ArrangeDraft(Rogue(), "scout", level: 3);
        draft.SetClassProficiencies(["stealth", "perception"]);
        draft.ChooseExpertise([new ExpertisePick { SourceId = "rogue", ProficiencyIds = ["survival", "stealth"] }]);
        ArrangeProficiencies();

        // Act
        var options = await ExpertiseOptionsAsync(draft);

        // Assert
        options.Should().Contain("survival").And.NotContain("nature");
    }

    [Fact]
    public async Task ChooseExpertise_InASkillPickedWithExpertiseForTheSubclass_ReturnsExpertiseAlreadyPicked()
    {
        // Arrange - a Knowledge cleric whose class, for the test, lets it pick expertise too
        var cleric = Cleric();
        cleric.ExpertiseGrants = [new ClassExpertiseGrant { Level = 1, Count = 1, Options = [.. AllSkills] }];
        var draft = ArrangeDraft(cleric, "knowledge", level: 1);
        draft.ChooseTools([["arcana", "nature"]]);

        // Act
        var result = await new ChooseExpertiseCommandHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _classRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _featRepositoryMock.Object,
                _userContextMock.Object,
                _unitOfWorkMock.Object)
            .Handle(new ChooseExpertiseCommand(draft.Id, [new ExpertisePick { SourceId = "cleric", ProficiencyIds = ["arcana"] }]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors[0].Code.Should().Be("CharacterDraft.ExpertiseAlreadyPicked");
    }

    [Fact]
    public async Task Finalize_ATempestCleric_HasHeavyArmourAndMartialWeapons()
    {
        // Arrange
        var draft = ArrangeCleric("tempest");

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().BeNull();
        _created!.ProficiencyIds.Should().BeEquivalentTo(
            "athletics", "intimidation", "insight", "medicine", "heavy-armor", "martial-weapons");
        _created.ExpertiseIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Finalize_AKnowledgeCleric_HasItsSkillsWithExpertiseAndItsLanguages()
    {
        // Arrange
        var draft = ArrangeCleric("knowledge");
        draft.ChooseTools([["arcana", "nature"]]);
        draft.SetLanguages(["giant-phb", "orc-phb"]);

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().BeNull();
        _created!.ProficiencyIds.Should().BeEquivalentTo("athletics", "intimidation", "insight", "medicine", "arcana", "nature");
        _created.ExpertiseIds.Should().BeEquivalentTo("arcana", "nature");
        _created.LanguageIds.Should().BeEquivalentTo("common-phb", "giant-phb", "orc-phb");
    }

    [Theory]
    [InlineData(null, "giant-phb,orc-phb", "Character.ToolChoicesIncomplete")]
    [InlineData("arcana", "giant-phb,orc-phb", "CharacterDraft.InvalidToolPick")]
    [InlineData("arcana,insight", "giant-phb,orc-phb", "CharacterDraft.InvalidToolPick")]
    [InlineData("arcana,nature", "", "Character.LanguageChoicesIncomplete")]
    [InlineData("arcana,nature", "giant-phb,common-phb", "CharacterDraft.LanguagesAlreadyKnown")]
    public async Task Finalize_AKnowledgeClericWithoutItsPicks_ReturnsWhy(string? skills, string languages, string expectedCode)
    {
        // Arrange
        var draft = ArrangeCleric("knowledge");
        draft.ChooseTools(skills is null ? [] : [[.. skills.Split(',')]]);
        draft.SetLanguages([.. languages.Split(',', StringSplitOptions.RemoveEmptyEntries)]);

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().Be(expectedCode);
        _created.Should().BeNull();
    }

    [Theory]
    [InlineData("history")]
    [InlineData("religion")]
    public async Task Finalize_AKnowledgeSkillTheClassPicksHave_ReturnsProficiencyAlreadyGiven(string repeated)
    {
        // Arrange
        var draft = ArrangeCleric("knowledge");
        draft.SetClassProficiencies(["insight", repeated]);
        draft.ChooseTools([["arcana", repeated]]);
        draft.SetLanguages(["giant-phb", "orc-phb"]);

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().Be("CharacterDraft.ProficiencyAlreadyGiven");
        _created.Should().BeNull();
    }

    [Fact]
    public async Task Finalize_AScout_HasExpertiseInNatureAndSurvivalBesideItsPicks()
    {
        // Arrange - Survival was the race's pick first; the race step does not come with the level
        // that brings the subclass, so it may stay
        ArrangeHumanWithASkillPick();
        var draft = ArrangeDraft(Rogue(), "scout", level: 3);
        draft.SetRaceSkills(["survival"]);
        draft.SetClassProficiencies(["stealth", "perception"]);
        draft.ChooseExpertise([new ExpertisePick { SourceId = "rogue", ProficiencyIds = ["survival", "stealth"] }]);

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().BeNull();
        _created!.ProficiencyIds.Should().BeEquivalentTo("athletics", "intimidation", "stealth", "perception", "nature", "survival");
        _created.ExpertiseIds.Should().BeEquivalentTo("stealth", "nature", "survival");
    }

    [Fact]
    public async Task Finalize_APurpleDragonKnightWhoHasPersuasion_PicksAnotherSkillAndHasExpertiseInPersuasion()
    {
        // Arrange - Persuasion was the race's pick; as a class pick it would have to be another
        ArrangeHumanWithASkillPick();
        var draft = ArrangeDraft(PurpleDragonFighter(), "purple-dragon-knight", level: 7);
        draft.SetRaceSkills(["persuasion"]);
        draft.ChooseTools([["insight"]]);

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().BeNull();
        _created!.ProficiencyIds.Should().BeEquivalentTo("athletics", "intimidation", "persuasion", "insight");
        _created.ExpertiseIds.Should().Equal("persuasion");
    }

    // Saved before the picks were asked for, at a level whose next one brings no pick of its own
    [Theory]
    [InlineData("lore", 4, new[] { DraftChoice.Proficiencies })]
    [InlineData("knowledge", 2, new[] { DraftChoice.Languages, DraftChoice.Proficiencies })]
    [InlineData("nature", 2, new[] { DraftChoice.Proficiencies })]
    [InlineData("tempest", 2, new string[0])]
    public async Task EditAndLevelUp_ACharacterSavedWithoutItsSubclassPicks_HaveTheStepFinalizeNeeds(
        string subclassId, int level, string[] expected)
    {
        // Arrange
        var character = ArrangeSaved(subclassId, level);

        // Act
        await StartEditAsync(character);
        var edit = _opened!;
        await StartLevelUpAsync(character);

        // Assert
        edit.ChoicesNeeded.Should().BeEquivalentTo(expected);
        _opened!.Level.Should().Be(level + 1);
        _opened.LevelUpChoices.Should().BeEquivalentTo([DraftChoice.HitPoints, .. expected]);
    }

    [Theory]
    [InlineData("lore", 4)]
    [InlineData("knowledge", 2)]
    [InlineData("nature", 2)]
    public async Task LevelUp_ACharacterSavedWithoutItsSubclassPicks_SavesOnceTheyAreMade(string subclassId, int level)
    {
        // Arrange - the level-up refuses to save as it opens
        var character = ArrangeSaved(subclassId, level);
        await StartLevelUpAsync(character);
        var levelUp = _opened!;
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(levelUp.Id, _userId, _cts.Token)).ReturnsAsync(levelUp);
        levelUp.SetHitDieResults(new Dictionary<int, int> { [level + 1] = 5 });
        var before = await FinalizeAsync(levelUp);

        // Act - what the marked steps ask for
        var languages = subclassId == "knowledge" ? await ChooseLanguagesAsync(levelUp, "giant-phb", "orc-phb") : null;
        var picks = subclassId switch
        {
            "lore" => new List<string>[] { ["drum", "flute", "lute"], ["arcana", "history", "stealth"] },
            "knowledge" => [["arcana", "nature"]],
            _ => [["survival"]],
        };
        var tools = await ChooseToolsAsync(levelUp, picks);
        _draftRepositoryMock.Setup(r => r.DeleteAsync(It.IsAny<CharacterDraft>(), _cts.Token)).Returns(Task.CompletedTask);
        var after = await FinalizeAsync(levelUp);

        // Assert
        before.Should().BeOneOf("Character.ToolChoicesIncomplete", "Character.LanguageChoicesIncomplete");
        languages.Should().BeNull();
        tools.Should().BeNull();
        after.Should().BeNull();
        character.Level.Should().Be(level + 1);
        character.ProficiencyIds.Should().Contain(picks[^1]);
    }

    [Theory]
    [InlineData("insight", DraftChoice.Proficiencies)]
    [InlineData("acrobatics", null)]
    public async Task Edit_ASavedMercyMonk_AsksForAnotherSkillOnlyInPlaceOfOneItsSubclassGives(string skill, string? expected)
    {
        // Arrange
        var character = ArrangeSaved(Monk(), "mercy", 4, draft => draft.SetClassProficiencies([skill, "stealth"]));

        // Act
        await StartEditAsync(character);

        // Assert
        _opened!.ChoicesNeeded.Should().Equal(expected is null ? [] : [expected]);
    }

    // A 2024 monk has six skills to pick from. A sailor has Acrobatics, the race's and feats' picks
    // have most of the others, and the Way of Mercy came to give the Insight it had picked
    [Theory]
    [InlineData("athletics,history,stealth", "religion")]
    [InlineData("athletics,history,stealth,religion", "")]
    public async Task LevelUp_AMercyMonkWithFewerSkillsLeftThanItsClassAsksFor_PicksWhatIsLeftAndSaves(string otherPicks, string left)
    {
        // Arrange
        string[] elsewhere = otherPicks.Split(',');
        string[] expected = left.Split(',', StringSplitOptions.RemoveEmptyEntries);
        ArrangeHumanWithSkillPicks(elsewhere.Length);
        ArrangeBackgroundGiving("acrobatics", "perception");
        var monk = Offering(Monk(), "acrobatics", "athletics", "history", "insight", "religion", "stealth");
        var character = ArrangeSaved(monk, "mercy", 4, draft =>
        {
            draft.SetRaceSkills([.. elsewhere]);
            draft.SetClassProficiencies(["insight", "religion"]);
        });
        await StartLevelUpAsync(character);
        var levelUp = _opened!;
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(levelUp.Id, _userId, _cts.Token)).ReturnsAsync(levelUp);
        _draftRepositoryMock.Setup(r => r.GetByIdAsync(levelUp.Id, _userId, _cts.Token)).ReturnsAsync(levelUp);
        _draftRepositoryMock.Setup(r => r.DeleteAsync(It.IsAny<CharacterDraft>(), _cts.Token)).Returns(Task.CompletedTask);
        levelUp.SetHitDieResults(new Dictionary<int, int> { [5] = 5 });

        var asked = levelUp.LevelUpChoices.ToList();

        // Act
        var owed = await ChoicesOwedAsync(levelUp);
        var tooMany = await ChooseProficienciesAsync(levelUp, "insight", "religion");
        var saved = await ChooseProficienciesAsync(levelUp, expected);
        var finalized = await FinalizeAsync(levelUp);

        // Assert
        asked.Should().Contain(DraftChoice.Proficiencies);
        owed.ClassProficiencies.Should().Be(expected.Length);
        owed.ClassProficiencyIds.Should().Equal(expected);
        tooMany.Should().Be("CharacterDraft.InvalidProficiencyCount");
        saved.Should().BeNull();
        finalized.Should().BeNull();
        character.Level.Should().Be(5);
        character.ProficiencyIds.Should().Contain(["insight", "religion", .. elsewhere]);
    }

    [Fact]
    public async Task ClassSkills_WithOneAFeatPicked_AreCountedWithoutIt()
    {
        // Arrange - the class offers two and asks for two, and Skilled has one of them
        ArrangeBackgroundGiving();
        var draft = ArrangeDraft(Offering(Monk(), "history", "stealth"), subclassId: null, level: 1);
        draft.SetFeats(["skilled"], proficiencyPicks: [new FeatProficiencyPick { FeatId = "skilled", ProficiencyIds = ["history"] }]);

        // Act
        var owed = await ChoicesOwedAsync(draft);

        // Assert
        owed.ClassProficiencies.Should().Be(1);
        owed.ClassProficiencyIds.Should().Equal("stealth");
    }

    [Fact]
    public async Task Edit_ASavedRuneKnightWhoPickedGiant_AsksForAnotherLanguage()
    {
        // Arrange
        ArrangeHumanWithALanguagePick();
        var character = ArrangeSaved(Fighter(), "rune-knight", 4, draft => draft.SetLanguages(["giant-phb"]));

        // Act
        await StartEditAsync(character);

        // Assert
        _opened!.ChoicesNeeded.Should().Equal(DraftChoice.Languages);
    }

    [Fact]
    public async Task Edit_ASavedScoutWhoseRaceSkillItsSubclassGives_AsksForNothing()
    {
        // Arrange
        ArrangeHumanWithASkillPick();
        var character = ArrangeSaved(Rogue(), "scout", 4, draft =>
        {
            draft.SetRaceSkills(["survival"]);
            draft.SetClassProficiencies(["stealth", "perception"]);
            draft.ChooseExpertise([new ExpertisePick { SourceId = "rogue", ProficiencyIds = ["perception", "stealth"] }]);
        });

        // Act
        await StartEditAsync(character);

        // Assert
        _opened!.ChoicesNeeded.Should().BeEmpty();
    }

    [Fact]
    public async Task LevelUp_ABardReachingItsCollege_HasTheProficienciesStep()
    {
        // Arrange - level 2 to 3, where the subclass is picked and Lore gives three skills
        var character = ArrangeSaved(Bard(), subclassId: null, 2, draft =>
        {
            draft.SetClassProficiencies(["deception", "performance", "persuasion"]);
            draft.ChooseTools([["drum", "flute", "lute"]]);
        });

        // Act
        await StartLevelUpAsync(character);

        // Assert
        _opened!.LevelUpChoices.Should().BeEquivalentTo(DraftChoice.HitPoints, DraftChoice.Subclass, DraftChoice.Proficiencies);
    }

    // Primal Knowledge's skill comes from the class's own list, at level 3 (#205)
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(20, 3)]
    public async Task GetChoicesOwed_ABarbarian_PicksAThirdSkillFromLevel3(int level, int expected)
    {
        // Arrange
        var draft = ArrangeDraft(Barbarian(), level >= 3 ? "berserker" : null, level);

        // Act
        var owed = await ChoicesOwedAsync(draft);

        // Assert - the soldier's Athletics and Intimidation are not offered again
        owed.ClassProficiencies.Should().Be(expected);
        owed.ClassProficiencyIds.Should().Equal("animal_handling", "nature", "perception", "survival");
    }

    [Theory]
    [InlineData(2, "nature,survival", null)]
    [InlineData(2, "nature,survival,perception", "CharacterDraft.InvalidProficiencyCount")]
    [InlineData(3, "nature,survival", "CharacterDraft.InvalidProficiencyCount")]
    [InlineData(3, "nature,survival,perception", null)]
    public async Task ChooseProficiencies_ABarbarian_TakesTwoSkillsBeforeLevel3AndThreeFromIt(int level, string skills, string? expectedCode)
    {
        // Arrange
        var draft = ArrangeDraft(Barbarian(), level >= 3 ? "berserker" : null, level);

        // Act
        var code = await ChooseProficienciesAsync(draft, skills.Split(','));

        // Assert
        code.Should().Be(expectedCode);
        draft.SelectedClassProficiencyIds.Should().HaveCount(expectedCode is null ? skills.Split(',').Length : 0);
    }

    [Theory]
    [InlineData("nature,survival", "Character.ProficiencyChoicesIncomplete")]
    [InlineData("nature,survival,perception", null)]
    public async Task Finalize_ALevel3Barbarian_NeedsItsThirdSkill(string skills, string? expectedCode)
    {
        // Arrange
        var draft = ArrangeDraft(Barbarian(), "berserker", level: 3);
        draft.SetClassProficiencies([.. skills.Split(',')]);
        draft.SetHitDieResults(new Dictionary<int, int> { [2] = 5, [3] = 5 });
        _draftRepositoryMock.Setup(r => r.DeleteAsync(It.IsAny<CharacterDraft>(), _cts.Token)).Returns(Task.CompletedTask);

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().Be(expectedCode);
    }

    [Theory]
    [InlineData(2, new string[0])]
    [InlineData(3, new[] { DraftChoice.Proficiencies })]
    [InlineData(7, new[] { DraftChoice.Proficiencies })]
    public async Task Edit_ASavedBarbarianWithTwoSkills_AsksForTheThirdFromLevel3(int level, string[] expected)
    {
        // Arrange - saved before the app asked for Primal Knowledge's skill
        var character = ArrangeSaved(Barbarian(), level >= 3 ? "berserker" : null, level, draft => draft.SetClassProficiencies(["nature", "survival"]));

        // Act
        await StartEditAsync(character);
        var edit = _opened!;
        await StartLevelUpAsync(character);

        // Assert
        edit.ChoicesNeeded.Should().BeEquivalentTo(expected);
        _opened!.LevelUpChoices.Should().Contain(DraftChoice.Proficiencies);
    }

    [Fact]
    public async Task LevelUp_ABarbarianFrom2To3_AsksForTheThirdSkillAndKeepsTheTwoPicked()
    {
        // Arrange
        var character = ArrangeSaved(Barbarian(), subclassId: null, 2, draft => draft.SetClassProficiencies(["nature", "survival"]));
        await StartLevelUpAsync(character);
        var levelUp = _opened!;
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(levelUp.Id, _userId, _cts.Token)).ReturnsAsync(levelUp);
        _draftRepositoryMock.Setup(r => r.GetByIdAsync(levelUp.Id, _userId, _cts.Token)).ReturnsAsync(levelUp);
        _draftRepositoryMock.Setup(r => r.DeleteAsync(It.IsAny<CharacterDraft>(), _cts.Token)).Returns(Task.CompletedTask);
        var asked = levelUp.LevelUpChoices.ToList();
        var kept = levelUp.SelectedClassProficiencyIds.ToList();
        levelUp.SetSubclass("berserker");
        levelUp.SetHitDieResults(new Dictionary<int, int> { [3] = 5 });

        // Act
        var owed = await ChoicesOwedAsync(levelUp);
        var saved = await ChooseProficienciesAsync(levelUp, [.. kept, "perception"]);
        var finalized = await FinalizeAsync(levelUp);

        // Assert
        asked.Should().BeEquivalentTo(DraftChoice.HitPoints, DraftChoice.Subclass, DraftChoice.Proficiencies);
        kept.Should().Equal("nature", "survival");
        owed.ClassProficiencies.Should().Be(3);
        saved.Should().BeNull();
        finalized.Should().BeNull();
        character.Level.Should().Be(3);
        character.ProficiencyIds.Should().Contain(["nature", "survival", "perception"]);
    }

    public void Dispose()
    {
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }

    private Task<Response> SendProficienciesAsync(CharacterDraft draft, params string[] skills) =>
        new ChooseProficienciesCommandHandler(
                _draftRepositoryMock.Object,
                _classRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _unitOfWorkMock.Object,
                _userContextMock.Object)
            .Handle(new ChooseProficienciesCommand(draft.Id, [.. skills]), _cts.Token);

    private async Task<string?> ChooseProficienciesAsync(CharacterDraft draft, params string[] skills)
    {
        var result = await SendProficienciesAsync(draft, skills);

        return result.IsSuccess ? null : result.Errors[0].Code;
    }

    private Task<Response> SendToolsAsync(CharacterDraft draft, params List<string>[] picks) =>
        new ChooseToolsCommandHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _classRepositoryMock.Object,
                _unitOfWorkMock.Object,
                _userContextMock.Object)
            .Handle(new ChooseToolsCommand(draft.Id, [.. picks]), _cts.Token);

    private async Task<string?> ChooseToolsAsync(CharacterDraft draft, params List<string>[] picks)
    {
        var result = await SendToolsAsync(draft, picks);

        return result.IsSuccess ? null : result.Errors[0].Code;
    }

    private async Task<string?> ChooseLanguagesAsync(CharacterDraft draft, params string[] languageIds)
    {
        var result = await new ChooseLanguagesCommandHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _classRepositoryMock.Object,
                _languageRepositoryMock.Object,
                _unitOfWorkMock.Object,
                _userContextMock.Object)
            .Handle(new ChooseLanguagesCommand(draft.Id, [.. languageIds]), _cts.Token);

        return result.IsSuccess ? null : result.Errors[0].Code;
    }

    private async Task<List<ToolChoiceReadModel>> ToolChoicesAsync(CharacterDraft draft)
    {
        var result = await new GetToolChoicesQueryHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _classRepositoryMock.Object,
                _proficiencyRepositoryMock.Object,
                _userContextMock.Object)
            .Handle(new GetToolChoicesQuery(draft.Id), _cts.Token);

        return result.Value;
    }

    private async Task<DraftChoicesOwedReadModel> ChoicesOwedAsync(CharacterDraft draft)
    {
        var result = await new GetDraftChoicesOwedQueryHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _classRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _languageRepositoryMock.Object,
                _userContextMock.Object)
            .Handle(new GetDraftChoicesOwedQuery(draft.Id), _cts.Token);

        return result.Value;
    }

    private async Task<List<string>> ExpertiseOptionsAsync(CharacterDraft draft)
    {
        var result = await new GetExpertiseChoicesQueryHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _classRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _featRepositoryMock.Object,
                _proficiencyRepositoryMock.Object,
                _userContextMock.Object)
            .Handle(new GetExpertiseChoicesQuery(draft.Id, [], []), _cts.Token);

        return result.Value.Single().Options.ConvertAll(o => o.Id);
    }

    private async Task<string?> FinalizeAsync(CharacterDraft draft)
    {
        var result = await new FinalizeCharacterCommandHandler(
                _draftRepositoryMock.Object,
                _characterRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _classRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _languageRepositoryMock.Object,
                _featRepositoryMock.Object,
                _spellRepositoryMock.Object,
                _unitOfWorkMock.Object,
                _userContextMock.Object,
                _timeProvider)
            .Handle(new FinalizeCharacterCommand(draft.Id), _cts.Token);

        return result.IsSuccess ? null : result.Errors[0].Code;
    }

    private async Task StartEditAsync(Character character)
    {
        var result = await new StartCharacterEditCommandHandler(
                _characterRepositoryMock.Object,
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _classRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _featRepositoryMock.Object,
                _languageRepositoryMock.Object,
                _unitOfWorkMock.Object,
                _userContextMock.Object,
                _timeProvider)
            .Handle(new StartCharacterEditCommand(character.Id), _cts.Token);

        result.IsSuccess.Should().BeTrue();
    }

    private async Task StartLevelUpAsync(Character character)
    {
        var result = await new StartCharacterLevelUpCommandHandler(
                _characterRepositoryMock.Object,
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _classRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _featRepositoryMock.Object,
                _languageRepositoryMock.Object,
                _unitOfWorkMock.Object,
                _userContextMock.Object,
                _timeProvider)
            .Handle(new StartCharacterLevelUpCommand(character.Id), _cts.Token);

        result.IsSuccess.Should().BeTrue();
    }

    private CharacterDraft ArrangeDraft(Class @class, string? subclassId, int level)
    {
        var draft = CharacterDraft.CreateEmpty(_userId, _timeProvider);
        draft.ChooseEdition(RulesEdition.Edition2014);
        draft.SetNameAndLevel("Tamsin", level);
        draft.SetRace("human");
        draft.SetClass(@class.Id, subclassId);
        draft.SetBackground("soldier");
        draft.SetBaseAbilityScores(
            new Dictionary<string, int> { ["STR"] = 15, ["DEX"] = 14, ["CON"] = 13, ["INT"] = 12, ["WIS"] = 10, ["CHA"] = 8 },
            AbilityScoreMethod.StandardArray);

        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(draft.Id, _userId, _cts.Token)).ReturnsAsync(draft);
        _draftRepositoryMock.Setup(r => r.GetByIdAsync(draft.Id, _userId, _cts.Token)).ReturnsAsync(draft);
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync(@class.Id, _cts.Token)).ReturnsAsync(@class);

        return draft;
    }

    // A level 1 cleric with its class's two skills
    private CharacterDraft ArrangeCleric(string subclassId)
    {
        var draft = ArrangeDraft(Cleric(), subclassId, level: 1);
        draft.SetClassProficiencies(["insight", "medicine"]);

        return draft;
    }

    // The class's own picks made, and none of the subclass's
    private Character ArrangeSaved(string subclassId, int level) => subclassId == "lore"
        ? ArrangeSaved(Bard(), subclassId, level, draft =>
        {
            draft.SetClassProficiencies(["deception", "performance", "persuasion"]);
            draft.ChooseTools([["drum", "flute", "lute"]]);
        })
        : ArrangeSaved(Cleric(), subclassId, level, draft => draft.SetClassProficiencies(["insight", "medicine"]));

    private Character ArrangeSaved(Class @class, string? subclassId, int level, Action<CharacterDraft> choose)
    {
        var build = ArrangeDraft(@class, subclassId, level);
        choose(build);
        build.SetHitDieResults(Enumerable.Range(2, level - 1).ToDictionary(l => l, _ => 5));

        var character = Character.Create(
            _userId, "Tamsin", level, RulesEdition.Edition2014, "human", null, @class.Id, subclassId, "soldier", build.BaseAbilityScores, _timeProvider);
        build.MarkAsCompleted(character.Id);

        _characterRepositoryMock.Setup(r => r.GetByIdAsync(character.Id, _userId, _cts.Token)).ReturnsAsync(character);
        _draftRepositoryMock.Setup(r => r.GetEditAsync(character.Id, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(character.Id, _userId, _cts.Token)).ReturnsAsync(build);

        return character;
    }

    private void ArrangeProficiencies() =>
        _proficiencyRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.IsAny<List<string>>(), _cts.Token))
            .ReturnsAsync((List<string> ids, CancellationToken _) =>
                ids.ConvertAll(id => new ProficiencyReadModel { Id = id, Name = id, Type = Skill.IsSkill(id) ? "skill" : "tool" }));

    private void ArrangeBackgroundGiving(params string[] skills)
    {
        var background = Soldier();
        background.BackgroundProficiencies = [.. skills.Select(id => new BackgroundProficiency { BackgroundId = "soldier", ProficiencyId = id })];
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("soldier", _cts.Token)).ReturnsAsync(background);
    }

    private void ArrangeHumanWithASkillPick() => ArrangeHumanWithSkillPicks(1);

    private void ArrangeHumanWithSkillPicks(int count)
    {
        var human = Human();
        human.SkillChoiceCount = count;
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("human", _cts.Token)).ReturnsAsync(human);
    }

    private void ArrangeHumanWithALanguagePick()
    {
        var human = Human();
        human.LanguageChoiceCount = 1;
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("human", _cts.Token)).ReturnsAsync(human);
    }

    private static Race Human() => new()
    {
        Id = "human",
        Name = "Human",
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        Size = "Medium",
        Speed = 30,
        RaceLanguages = [new RaceLanguage { RaceId = "human", Language = "Common" }],
    };

    private static Background Soldier() => new()
    {
        Id = "soldier",
        Name = "Soldier",
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        BackgroundProficiencies =
        [
            new BackgroundProficiency { BackgroundId = "soldier", ProficiencyId = "athletics" },
            new BackgroundProficiency { BackgroundId = "soldier", ProficiencyId = "intimidation" },
        ],
    };

    private static Class Bard()
    {
        var bard = Class("bard", "Bard", subclassLevel: 3, skills: 3, Skills("lore", "College of Lore", 3, AllSkills));
        bard.ToolChoices = [new ToolChoice { Count = 3, Options = ["drum", "flute", "lute", "lyre"] }];

        return bard;
    }

    private static Class Cleric()
    {
        var knowledge = Skills("knowledge", "Knowledge Domain", 2, ["arcana", "history", "nature", "religion"]);
        knowledge.ProficiencyGrants[0].Level = 1;
        knowledge.ProficiencyGrants[0].GivesExpertise = true;
        knowledge.LanguageGrants = [new ClassLanguageGrant { Level = 1, ChoiceCount = 2 }];

        var nature = Skills("nature", "Nature Domain", 1, ["animal_handling", "nature", "survival"]);
        nature.ProficiencyGrants[0].Level = 1;
        nature.ProficiencyGrants.Add(new SubclassProficiencyGrant { Level = 1, ProficiencyIds = ["heavy-armor"] });

        return Class(
            "cleric",
            "Cleric",
            subclassLevel: 1,
            skills: 2,
            knowledge,
            nature,
            Giving("tempest", "Tempest Domain", new SubclassProficiencyGrant { Level = 1, ProficiencyIds = ["heavy-armor", "martial-weapons"] }));
    }

    private static Class Rogue()
    {
        var rogue = Class(
            "rogue",
            "Rogue",
            subclassLevel: 3,
            skills: 2,
            Giving("scout", "Scout", new SubclassProficiencyGrant { Level = 3, ProficiencyIds = ["nature", "survival"], GivesExpertise = true }));
        rogue.ExpertiseGrants = [new ClassExpertiseGrant { Level = 1, Count = 2, Options = [.. AllSkills] }];

        return rogue;
    }

    private static Class Offering(Class @class, params string[] skills)
    {
        @class.ProficiencyChoice!.Options = [.. skills.Select(id => new ProficiencyChoiceOption { ProficiencyId = id })];

        return @class;
    }

    // Primal Knowledge as the 2024 barbarian has it; the drafts' edition does not change the count
    private static Class Barbarian()
    {
        var barbarian = Offering(
            Class("barbarian", "Barbarian", subclassLevel: 3, skills: 2, new Subclass { Id = "berserker", Name = "Path of the Berserker", ClassId = string.Empty, Source = "PHB" }),
            "animal_handling",
            "athletics",
            "intimidation",
            "nature",
            "perception",
            "survival");
        barbarian.SkillGrants = [new ClassSkillGrant { Level = 3, Count = 1 }];

        return barbarian;
    }

    private static Class Monk() => Class(
        "monk",
        "Monk",
        subclassLevel: 3,
        skills: 2,
        Giving("mercy", "Way of Mercy", new SubclassProficiencyGrant { Level = 3, ProficiencyIds = ["herbalism-kit", "insight", "medicine"] }));

    private static Class Artificer() => Class(
        "artificer",
        "Artificer",
        subclassLevel: 3,
        skills: 0,
        Giving("armorer", "Armorer", new SubclassProficiencyGrant
        {
            Level = 3,
            ProficiencyIds = ["smith_tools"],
            ReplacementOptions = ["brewer_supplies", "mason_tools", "smith_tools"],
        }));

    private static Class Fighter()
    {
        var runeKnight = Giving("rune-knight", "Rune Knight", new SubclassProficiencyGrant { Level = 3, ProficiencyIds = ["smith_tools"] });
        runeKnight.LanguageGrants = [new ClassLanguageGrant { Level = 3, Languages = ["Giant"] }];

        return Class("fighter", "Fighter", subclassLevel: 3, skills: 0, runeKnight);
    }

    private static Class PurpleDragonFighter() => Class(
        "fighter",
        "Fighter",
        subclassLevel: 3,
        skills: 0,
        Giving("purple-dragon-knight", "Purple Dragon Knight", new SubclassProficiencyGrant
        {
            Level = 7,
            ProficiencyIds = ["persuasion"],
            ReplacementOptions = ["animal_handling", "insight", "intimidation", "performance"],
            GivesExpertise = true,
        }));

    private static Subclass Skills(string id, string name, int count, string[] options) =>
        Giving(id, name, new SubclassProficiencyGrant { Level = 3, Choice = new ToolChoice { Count = count, Options = [.. options] } });

    private static Subclass Giving(string id, string name, SubclassProficiencyGrant grant) =>
        new() { Id = id, Name = name, ClassId = string.Empty, Source = "PHB", ProficiencyGrants = [grant] };

    private static Class Class(string id, string name, int subclassLevel, int skills, params Subclass[] subclasses) => new()
    {
        Id = id,
        Name = name,
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        HitDie = "1d8",
        SubclassLevel = subclassLevel,
        Subclasses = [.. subclasses],
        ProficiencyChoice = skills == 0 ? null : new ProficiencyChoice
        {
            ClassId = id,
            Type = "skills",
            Count = skills,
            Options = [.. AllSkills.Select(skill => new ProficiencyChoiceOption { ProficiencyId = skill })],
        },
    };

    private static List<LanguageReadModel> Languages() =>
    [
        new() { Id = "common-phb", Name = "Common", Type = "standard" },
        new() { Id = "giant-phb", Name = "Giant", Type = "standard" },
        new() { Id = "orc-phb", Name = "Orc", Type = "standard" },
    ];
}
