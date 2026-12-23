using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseLanguages;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseTools;
using CharacterCreatorApp.Application.Features.CharacterCreation.FinalizeCharacter;
using CharacterCreatorApp.Application.Features.CharacterCreation.SetClass;
using CharacterCreatorApp.Application.Features.CharacterManagement.EditCharacter;
using CharacterCreatorApp.Application.Features.CharacterManagement.LevelUpCharacter;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Languages;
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
/// A Cavalier's Bonus Proficiency (#200): one skill from its list, or one language of the player's
/// choice in its place, as the player says in the class step. The languages and proficiencies
/// steps and finalize owe what that answer leaves, so they refuse both and neither; a character
/// saved with the skill keeps it. A human soldier (Common; Athletics and Intimidation) fighter.
/// </summary>
public class LanguageInsteadOfSkillTests : IDisposable
{
    private static readonly string[] CavalierSkills = ["animal_handling", "history", "insight", "performance", "persuasion"];

    private readonly Mock<ICharacterRepository> _characterRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ICharacterDraftRepository> _draftRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IRaceRepository> _raceRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IClassRepository> _classRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IBackgroundRepository> _backgroundRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IFeatRepository> _featRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ISpellRepository> _spellRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ILanguageRepository> _languageRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new(MockBehavior.Strict);
    private readonly Mock<IUserContext> _userContextMock = new(MockBehavior.Strict);
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));
    private readonly CancellationTokenSource _cts = new();
    private readonly Class _fighter = Fighter();

    private readonly Guid _userId = new("00000000-0000-0000-0000-000000000001");
    private Character? _created;
    private CharacterDraft? _opened;

    public LanguageInsteadOfSkillTests()
    {
        _userContextMock.Setup(x => x.UserId).Returns(_userId);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(_cts.Token)).Returns(Task.CompletedTask);
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("human", _cts.Token)).ReturnsAsync(Human());
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("soldier", _cts.Token)).ReturnsAsync(Soldier());
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("fighter", _cts.Token)).ReturnsAsync(_fighter);
        _classRepositoryMock.Setup(r => r.GetByIdWithSubclassesAsync("fighter", _cts.Token)).ReturnsAsync(_fighter);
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
        _draftRepositoryMock.Setup(r => r.DeleteAsync(It.IsAny<CharacterDraft>(), _cts.Token)).Returns(Task.CompletedTask);
    }

    [Theory]
    [InlineData(false, "history", null)]
    [InlineData(false, null, "Character.ToolChoicesIncomplete")]
    [InlineData(true, null, null)]
    [InlineData(true, "history", "Character.ToolChoicesIncomplete")]
    public async Task ChooseTools_ACavalier_TakesTheSkillOnlyWhenItIsNotTakingTheLanguage(bool takesLanguage, string? skill, string? expectedCode)
    {
        // Arrange
        var draft = ArrangeDraft(takesLanguage);

        // Act
        var code = await ChooseToolsAsync(draft, skill is null ? [] : [[skill]]);

        // Assert
        code.Should().Be(expectedCode);
        draft.ToolPicks.Should().HaveCount(expectedCode is null && skill is not null ? 1 : 0);
    }

    [Theory]
    [InlineData(true, "orc-phb", null)]
    [InlineData(true, null, "CharacterDraft.InvalidLanguageCount")]
    [InlineData(true, "orc-phb giant-phb", "CharacterDraft.InvalidLanguageCount")]
    public async Task ChooseLanguages_ACavalierTakingTheLanguage_TakesExactlyOne(bool takesLanguage, string? languages, string? expectedCode)
    {
        // Arrange
        var draft = ArrangeDraft(takesLanguage);

        // Act
        var code = await ChooseLanguagesAsync(draft, languages?.Split(' ') ?? []);

        // Assert
        code.Should().Be(expectedCode);
        draft.SelectedLanguageIds.Should().HaveCount(expectedCode is null ? 1 : 0);
    }

    [Fact]
    public async Task Finalize_ACavalierTakingTheLanguage_HasItAndNoSkillOfItsList()
    {
        // Arrange
        var draft = ArrangeDraft(takesLanguage: true);
        draft.SetLanguages(["orc-phb"]);

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().BeNull();
        _created!.LanguageIds.Should().BeEquivalentTo("common-phb", "orc-phb");
        _created.ProficiencyIds.Should().BeEquivalentTo("athletics", "intimidation");
    }

    [Theory]
    [InlineData(false, "history", "orc-phb", "Character.LanguageChoicesIncomplete")]
    [InlineData(false, null, null, "Character.ToolChoicesIncomplete")]
    [InlineData(true, "history", "orc-phb", "Character.ToolChoicesIncomplete")]
    [InlineData(true, null, null, "Character.LanguageChoicesIncomplete")]
    public async Task Finalize_ACavalierWithBothOrNeither_ReturnsWhy(bool takesLanguage, string? skill, string? language, string expectedCode)
    {
        // Arrange
        var draft = ArrangeDraft(takesLanguage);
        draft.ChooseTools(skill is null ? [] : [[skill]]);
        draft.SetLanguages(language is null ? [] : [language]);

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().Be(expectedCode);
        _created.Should().BeNull();
    }

    [Fact]
    public async Task Finalize_TheLanguageOnceTheSubclassNoLongerOffersIt_ReturnsLanguageInsteadOfSkillNotOffered()
    {
        // Arrange - a reseed took the language away after it was picked
        var draft = ArrangeDraft(takesLanguage: true);
        draft.SetLanguages(["orc-phb"]);
        _fighter.Subclasses[0].ProficiencyGrants[0].LanguagesInstead = 0;

        // Act
        var code = await FinalizeAsync(draft);

        // Assert
        code.Should().Be("CharacterDraft.LanguageInsteadOfSkillNotOffered");
        _created.Should().BeNull();
    }

    [Fact]
    public async Task EditAndLevelUp_ACavalierSavedWithTheSkill_KeepIt()
    {
        // Arrange
        var character = ArrangeSaved(level: 3, draft => draft.ChooseTools([["history"]]));

        // Act
        await StartEditAsync(character);
        var edit = _opened!;
        await StartLevelUpAsync(character);
        var levelUp = _opened!;
        var levelUpChoices = levelUp.LevelUpChoices.ToList();
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(levelUp.Id, _userId, _cts.Token)).ReturnsAsync(levelUp);
        levelUp.SetHitDieResults(new Dictionary<int, int> { [4] = 6 });
        var code = await FinalizeAsync(levelUp);

        // Assert
        edit.TakesLanguageInsteadOfSkill.Should().BeFalse();
        edit.ToolPicks.Should().BeEquivalentTo(new List<List<string>> { new() { "history" } });
        edit.ChoicesNeeded.Should().BeEmpty();
        levelUpChoices.Should().Equal(DraftChoice.HitPoints);
        code.Should().BeNull();
        character.Level.Should().Be(4);
        character.ProficiencyIds.Should().Contain("history");
    }

    [Fact]
    public async Task Edit_ACavalierSavedWithTheSkill_ChangesToTheLanguage()
    {
        // Arrange
        var character = ArrangeSaved(level: 3, draft => draft.ChooseTools([["history"]]));
        await StartEditAsync(character);
        var edit = _opened!;
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(edit.Id, _userId, _cts.Token)).ReturnsAsync(edit);

        // Act - the class step says so, and the two steps it marks are saved again
        var classResult = await SetClassAsync(edit, takesLanguage: true);
        var marked = edit.ChoicesNeeded.ToList();
        var languages = await ChooseLanguagesAsync(edit, "orc-phb");
        var tools = await ChooseToolsAsync(edit, []);
        var code = await FinalizeAsync(edit);

        // Assert
        classResult.Should().BeNull();
        marked.Should().BeEquivalentTo(DraftChoice.Languages, DraftChoice.Proficiencies);
        languages.Should().BeNull();
        tools.Should().BeNull();
        code.Should().BeNull();
        character.LanguageIds.Should().BeEquivalentTo("common-phb", "orc-phb");
        character.ProficiencyIds.Should().NotContain("history");
    }

    [Fact]
    public async Task LevelUp_AFighterReachingItsArchetype_HasTheLanguagesStepForTheCavaliersLanguage()
    {
        // Arrange - level 2 to 3, where the subclass is picked
        var character = ArrangeSaved(level: 2, _ => { }, subclassId: null);

        // Act
        await StartLevelUpAsync(character);

        // Assert
        _opened!.LevelUpChoices.Should().BeEquivalentTo(
            DraftChoice.HitPoints, DraftChoice.Subclass, DraftChoice.Languages, DraftChoice.Proficiencies);
    }

    public void Dispose()
    {
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<string?> SetClassAsync(CharacterDraft draft, bool takesLanguage)
    {
        var result = await new SetCharacterClassCommandHandler(
                _draftRepositoryMock.Object,
                _userContextMock.Object,
                _classRepositoryMock.Object,
                _unitOfWorkMock.Object)
            .Handle(new SetCharacterClassCommand(draft.Id, "fighter", "cavalier", takesLanguage), _cts.Token);

        return result.IsSuccess ? null : result.Errors[0].Code;
    }

    private async Task<string?> ChooseToolsAsync(CharacterDraft draft, List<List<string>> picks)
    {
        var result = await new ChooseToolsCommandHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _classRepositoryMock.Object,
                _unitOfWorkMock.Object,
                _userContextMock.Object)
            .Handle(new ChooseToolsCommand(draft.Id, picks), _cts.Token);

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

    // A level 3 Cavalier with everything but its Bonus Proficiency picked
    private CharacterDraft ArrangeDraft(bool takesLanguage, int level = 3, string? subclassId = "cavalier")
    {
        var draft = CharacterDraft.CreateEmpty(_userId, _timeProvider);
        draft.ChooseEdition(RulesEdition.Edition2014);
        draft.SetNameAndLevel("Tamsin", level);
        draft.SetRace("human");
        draft.SetClass("fighter", subclassId, takesLanguage);
        draft.SetBackground("soldier");
        draft.SetBaseAbilityScores(
            new Dictionary<string, int> { ["STR"] = 15, ["DEX"] = 14, ["CON"] = 13, ["INT"] = 12, ["WIS"] = 10, ["CHA"] = 8 },
            AbilityScoreMethod.StandardArray);

        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(draft.Id, _userId, _cts.Token)).ReturnsAsync(draft);

        return draft;
    }

    private Character ArrangeSaved(int level, Action<CharacterDraft> choose, string? subclassId = "cavalier")
    {
        var build = ArrangeDraft(takesLanguage: false, level, subclassId);
        choose(build);
        build.SetHitDieResults(Enumerable.Range(2, level - 1).ToDictionary(l => l, _ => 6));

        var character = Character.Create(
            _userId, "Tamsin", level, RulesEdition.Edition2014, "human", null, "fighter", subclassId, "soldier", build.BaseAbilityScores, _timeProvider);
        build.MarkAsCompleted(character.Id);

        _characterRepositoryMock.Setup(r => r.GetByIdAsync(character.Id, _userId, _cts.Token)).ReturnsAsync(character);
        _draftRepositoryMock.Setup(r => r.GetEditAsync(character.Id, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(character.Id, _userId, _cts.Token)).ReturnsAsync(build);

        return character;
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

    // The Cavalier's Bonus Proficiency as Subclasses.json has it; the fighter's own picks are left out
    private static Class Fighter() => new()
    {
        Id = "fighter",
        Name = "Fighter",
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        HitDie = "1d10",
        SubclassLevel = 3,
        Subclasses =
        [
            new Subclass
            {
                Id = "cavalier",
                Name = "Cavalier",
                ClassId = "fighter",
                Source = "PHB",
                ProficiencyGrants =
                [
                    new SubclassProficiencyGrant
                    {
                        Level = 3,
                        Choice = new ToolChoice { Count = 1, Options = [.. CavalierSkills] },
                        LanguagesInstead = 1,
                    },
                ],
            },
        ],
    };

    private static List<LanguageReadModel> Languages() =>
    [
        new() { Id = "common-phb", Name = "Common", Type = "standard" },
        new() { Id = "giant-phb", Name = "Giant", Type = "standard" },
        new() { Id = "orc-phb", Name = "Orc", Type = "standard" },
    ];
}
