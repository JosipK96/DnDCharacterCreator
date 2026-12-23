using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseLanguages;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Languages;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

using Microsoft.Extensions.Time.Testing;

using Moq;

namespace CharacterCreatorApp.Application.UnitTests.Handlers;

public class ChooseLanguagesCommandHandlerTests : IDisposable
{
    private readonly Mock<ICharacterDraftRepository> _draftRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IRaceRepository> _raceRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IBackgroundRepository> _backgroundRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IClassRepository> _classRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ILanguageRepository> _languageRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new(MockBehavior.Strict);
    private readonly Mock<IUserContext> _userContextMock = new(MockBehavior.Strict);
    private readonly CancellationTokenSource _cts = new();
    private readonly ChooseLanguagesCommandHandler _sut;

    private readonly Guid _userId = new("00000000-0000-0000-0000-000000000001");
    private readonly Guid _draftId = new("00000000-0000-0000-0000-000000000002");

    public ChooseLanguagesCommandHandlerTests()
    {
        _userContextMock.Setup(x => x.UserId).Returns(_userId);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(_cts.Token)).Returns(Task.CompletedTask);

        // What GetChoosableAsync returns for 2014: the PHB list without Druidic and Thieves' Cant
        _languageRepositoryMock
            .Setup(r => r.GetChoosableAsync(RulesEdition.Edition2014, _cts.Token))
            .ReturnsAsync(
            [
                Language("celestial-phb", "Celestial", "exotic"),
                Language("common-phb", "Common", "standard"),
                Language("dwarvish-phb", "Dwarvish", "standard"),
                Language("elvish-phb", "Elvish", "standard"),
                Language("gnomish-phb", "Gnomish", "standard"),
                Language("goblin-phb", "Goblin", "standard"),
                Language("sylvan-phb", "Sylvan", "exotic"),
            ]);

        // And for 2024: the 2024 book's standard languages only
        _languageRepositoryMock
            .Setup(r => r.GetChoosableAsync(RulesEdition.Edition2024, _cts.Token))
            .ReturnsAsync(
            [
                Language("common-xphb", "Common", "standard"),
                Language("draconic-xphb", "Draconic", "standard"),
                Language("dwarvish-xphb", "Dwarvish", "standard"),
                Language("elvish-xphb", "Elvish", "standard"),
                Language("giant-xphb", "Giant", "standard"),
            ]);

        // The rare ones, which only a class's own picks may take
        _languageRepositoryMock
            .Setup(r => r.GetRareAsync(RulesEdition.Edition2024, _cts.Token))
            .ReturnsAsync(
            [
                Language("celestial-xphb", "Celestial", "exotic"),
                Language("sylvan-xphb", "Sylvan", "exotic"),
                Language("thieves-cant-xphb", "Thieves' Cant", "exotic"),
            ]);

        _sut = new ChooseLanguagesCommandHandler(
            _draftRepositoryMock.Object,
            _raceRepositoryMock.Object,
            _backgroundRepositoryMock.Object,
            _classRepositoryMock.Object,
            _languageRepositoryMock.Object,
            _unitOfWorkMock.Object,
            _userContextMock.Object);
    }

    [Fact]
    public async Task Handle_WithLanguagesTheCharacterDoesNotKnowYet_SavesThem()
    {
        // Arrange - a hill dwarf acolyte: Common and Dwarvish from the race, two free picks
        var draft = ArrangeHillDwarfAcolyte();

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        draft.SelectedLanguageIds.Should().Equal("celestial-phb", "elvish-phb");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(_cts.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_WithALanguageTheRaceAlreadyGrants_ReturnsLanguagesAlreadyKnown()
    {
        // Arrange - the character would be a language short: the builder keeps each one once
        var draft = ArrangeHillDwarfAcolyte();

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["dwarvish-phb", "celestial-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.LanguagesAlreadyKnown");
        result.Errors[0].Description.Should().Contain("Dwarvish").And.NotContain("Celestial");
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WithALanguageTheBackgroundAlreadyGrants_ReturnsLanguagesAlreadyKnown()
    {
        // Arrange - Feylost names Elvish, Gnomish, Goblin and Sylvan, plus one free pick; a
        // human adds Common and one more
        var draft = ArrangeDraft(raceId: "human", backgroundId: "feylost");
        ArrangeRace(RaceWithLanguages("human", "Human", ["Common"], languageChoiceCount: 1));
        ArrangeBackground(new Background
        {
            Id = "feylost",
            Name = "Feylost",
            Edition = RulesEdition.Edition2014,
            Languages = ["Elvish", "Gnomish", "Goblin", "Sylvan", "any"],
        });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.LanguagesAlreadyKnown");
        result.Errors[0].Description.Should().Contain("Elvish").And.NotContain("Celestial");
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WithASecretLanguage_ReturnsInvalidLanguageIds()
    {
        // Arrange - Druidic comes with the druid class and is not on the choosable list
        var draft = ArrangeHillDwarfAcolyte();

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["druidic-phb", "celestial-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.InvalidLanguageIds");
        result.Errors[0].Description.Should().Contain("druidic-phb").And.NotContain("celestial-phb");
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(new[] { "celestial-phb", "dwarvish-phb", "goblin-phb" }, true)]
    [InlineData(new[] { "celestial-phb", "dwarvish-phb" }, false)]
    public async Task Handle_ForAHighElf_CountsTheSubracesExtraLanguage(string[] languageIds, bool accepted)
    {
        // Arrange - an elf acolyte picks two, a high elf acolyte three
        var draft = ArrangeDraft(raceId: "elf", backgroundId: "acolyte", subraceId: "high_elf");
        var elf = RaceWithLanguages("elf", "Elf", ["Common", "Elvish"]);
        elf.Subraces = [new Subrace { Id = "high_elf", Name = "High Elf", Source = "PHB", RaceId = "elf", LanguageChoiceCount = 1 }];
        ArrangeRace(elf);
        ArrangeBackground(new Background { Id = "acolyte", Name = "Acolyte", Edition = RulesEdition.Edition2014, Languages = ["any", "any"] });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, [.. languageIds]), _cts.Token);

        // Assert
        result.IsSuccess.Should().Be(accepted);
        draft.SelectedLanguageIds.Should().Equal(accepted ? languageIds : []);

        if (!accepted)
        {
            result.Errors.Should().ContainSingle().Which.Description.Should().Be("Must choose exactly 3 language(s). You selected 2.");
        }
    }

    [Fact]
    public async Task Handle_For2024Character_SavesTwoStandardLanguagesBesideCommon()
    {
        // Arrange - the 2024 rules give Common and two picks, which the 2024 background carries
        var draft = ArrangeDwarfAcolyte2024();

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["draconic-xphb", "giant-xphb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        draft.SelectedLanguageIds.Should().Equal("draconic-xphb", "giant-xphb");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(_cts.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_For2024CharacterWithARareLanguage_ReturnsInvalidLanguageIds()
    {
        // Arrange - Celestial is on the 2024 book's rare list, which a class feature gives
        var draft = ArrangeDwarfAcolyte2024();

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["draconic-xphb", "celestial-xphb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.InvalidLanguageIds");
        result.Errors[0].Description.Should().Contain("celestial-xphb").And.NotContain("draconic-xphb");
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(1, new[] { "draconic-xphb", "giant-xphb" }, true)]
    [InlineData(2, new[] { "draconic-xphb", "giant-xphb" }, false)]
    [InlineData(2, new[] { "draconic-xphb", "giant-xphb", "elvish-xphb", "dwarvish-xphb" }, true)]
    public async Task Handle_ForA2024Ranger_CountsItsTwoPicksFromLevelTwo(int level, string[] languageIds, bool accepted)
    {
        // Arrange - the background's two, and Deft Explorer's two at level 2
        var draft = ArrangeDwarfAcolyte2024(level, new ClassLanguageGrant { Level = 2, ChoiceCount = 2 });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, [.. languageIds]), _cts.Token);

        // Assert
        result.IsSuccess.Should().Be(accepted);
        draft.SelectedLanguageIds.Should().Equal(accepted ? languageIds : []);

        if (!accepted)
        {
            result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.InvalidLanguageCount");
        }
    }

    [Theory]
    [InlineData(new[] { "draconic-xphb", "giant-xphb", "celestial-xphb" }, true)]
    [InlineData(new[] { "draconic-xphb", "sylvan-xphb", "celestial-xphb" }, false)]
    public async Task Handle_ForA2024Rogue_AllowsOneRareLanguage(string[] languageIds, bool accepted)
    {
        // Arrange - the background's two and the rogue's one: only the rogue's may be rare
        var draft = ArrangeDwarfAcolyte2024(level: 1, new ClassLanguageGrant { Level = 1, Languages = ["Thieves' Cant"], ChoiceCount = 1 });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, [.. languageIds]), _cts.Token);

        // Assert
        result.IsSuccess.Should().Be(accepted);
        draft.SelectedLanguageIds.Should().Equal(accepted ? languageIds : []);

        if (!accepted)
        {
            result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.TooManyRareLanguages");
            result.Errors[0].Description.Should().Contain("Sylvan").And.Contain("Celestial").And.NotContain("Draconic");
        }
    }

    [Theory]
    [InlineData(new[] { "draconic-xphb", "giant-xphb", "celestial-xphb", "sylvan-xphb" }, true)]
    [InlineData(new[] { "draconic-xphb", "celestial-xphb", "sylvan-xphb", "thieves-cant-xphb" }, false)]
    public async Task Handle_ForA2024Ranger_AllowsTwoRareLanguages(string[] languageIds, bool accepted)
    {
        // Arrange - the background's two, and Deft Explorer's two at level 2
        var draft = ArrangeDwarfAcolyte2024(level: 2, new ClassLanguageGrant { Level = 2, ChoiceCount = 2 });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, [.. languageIds]), _cts.Token);

        // Assert
        result.IsSuccess.Should().Be(accepted);
        draft.SelectedLanguageIds.Should().Equal(accepted ? languageIds : []);

        if (!accepted)
        {
            result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.TooManyRareLanguages");
        }
    }

    [Theory]
    [InlineData(new[] { "draconic-xphb", "giant-xphb", "celestial-xphb" }, true)]
    [InlineData(new[] { "draconic-xphb", "sylvan-xphb", "celestial-xphb" }, false)]
    public async Task Handle_ForA2024SubclassWithAPick_AllowsOneRareLanguage(string[] languageIds, bool accepted)
    {
        // Arrange - the background's two, and a Banneret's one at level 3
        var draft = ArrangeDwarfAcolyte2024(level: 3);
        draft.SetSubclass("banneret-2024");
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("fighter", _cts.Token)).ReturnsAsync(new Class
        {
            Id = "fighter",
            Name = "Fighter",
            Edition = RulesEdition.Edition2024,
            HitDie = "1d10",
            Subclasses =
            [
                new Subclass
                {
                    Id = "banneret-2024",
                    Name = "Banneret",
                    ClassId = "fighter",
                    LanguageGrants = [new ClassLanguageGrant { Level = 3, ChoiceCount = 1 }],
                },
            ],
        });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, [.. languageIds]), _cts.Token);

        // Assert
        result.IsSuccess.Should().Be(accepted);

        if (!accepted)
        {
            result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.TooManyRareLanguages");
        }
    }

    [Fact]
    public async Task Handle_ForA2024RogueWithALanguageItAlreadyKnows_ReturnsLanguagesAlreadyKnown()
    {
        // Arrange - Thieves' Cant and one more pick beside the background's Common and two
        var draft = ArrangeDwarfAcolyte2024(level: 1, new ClassLanguageGrant { Level = 1, Languages = ["Thieves' Cant"], ChoiceCount = 1 });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["draconic-xphb", "giant-xphb", "common-xphb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.LanguagesAlreadyKnown");
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WithALanguageTheClassAlreadyTeaches_ReturnsLanguagesAlreadyKnown()
    {
        // Arrange - no book's class names a language a player may pick, but one that did would waste it
        var draft = ArrangeDwarfAcolyte2024(level: 1, new ClassLanguageGrant { Level = 1, Languages = ["Giant"] });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["draconic-xphb", "giant-xphb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.LanguagesAlreadyKnown");
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(false, true, "CharacterDraft.ClassRequired")]
    [InlineData(true, false, "CharacterDraft.LevelRequired")]
    public async Task Handle_BeforeTheClassOrLevelIsChosen_AsksForIt(bool hasClass, bool hasLevel, string expectedCode)
    {
        // Arrange - how many languages a ranger picks follows both
        var draft = NewDraft();
        draft.SetRace("dwarf");
        draft.SetBackground("acolyte");

        if (hasClass)
        {
            draft.SetClass("fighter");
        }

        if (hasLevel)
        {
            draft.SetNameAndLevel("Thorin", 1);
        }

        ArrangeRace(RaceWithLanguages("dwarf", "Dwarf", ["Common", "Dwarvish"]));
        ArrangeBackground(new Background { Id = "acolyte", Name = "Acolyte", Edition = RulesEdition.Edition2014, Languages = ["any", "any"] });
        ArrangeClass(RulesEdition.Edition2014);
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(_draftId, _userId, _cts.Token)).ReturnsAsync(draft);

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be(expectedCode);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenTheClassIsGone_ReturnsClassNotFound()
    {
        // Arrange
        ArrangeHillDwarfAcolyte();
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("fighter", _cts.Token)).ReturnsAsync((Class?)null);

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("Class.NotFound");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenTheDraftIsNotTheirs_ReturnsNotFound()
    {
        // Arrange
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(_draftId, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.NotFound");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_BeforeARaceIsChosen_ReturnsRaceRequired()
    {
        // Arrange
        var draft = NewDraft();
        draft.SetBackground("acolyte");
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(_draftId, _userId, _cts.Token)).ReturnsAsync(draft);

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.RaceRequired");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_BeforeABackgroundIsChosen_ReturnsBackgroundRequired()
    {
        // Arrange
        var draft = NewDraft();
        draft.SetRace("dwarf");
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(_draftId, _userId, _cts.Token)).ReturnsAsync(draft);

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.BackgroundRequired");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenTheRaceIsGone_ReturnsRaceNotFound()
    {
        // Arrange
        ArrangeDraft(raceId: "dwarf", backgroundId: "acolyte");
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("dwarf", _cts.Token)).ReturnsAsync((Race?)null);

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("Race.NotFound");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenTheBackgroundIsGone_ReturnsBackgroundNotFound()
    {
        // Arrange
        ArrangeDraft(raceId: "dwarf", backgroundId: "acolyte");
        ArrangeRace(RaceWithLanguages("dwarf", "Dwarf", ["Common", "Dwarvish"]));
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("acolyte", _cts.Token)).ReturnsAsync((Background?)null);

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("Background.NotFound");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WhenNeitherGivesAChoice_SavesNone()
    {
        // Arrange
        var draft = ArrangeDraft(raceId: "dwarf", backgroundId: "soldier");
        draft.SetLanguages(["celestial-phb"]);
        ArrangeRace(RaceWithLanguages("dwarf", "Dwarf", ["Common", "Dwarvish"]));
        ArrangeBackground(new Background { Id = "soldier", Name = "Soldier", Edition = RulesEdition.Edition2014, Languages = [] });

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["elvish-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(_cts.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_WithTooFewLanguages_ReturnsInvalidLanguageCount()
    {
        // Arrange
        var draft = ArrangeHillDwarfAcolyte();

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.InvalidLanguageCount");
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_WithTheSameLanguageTwice_ReturnsDuplicateLanguages()
    {
        // Arrange
        var draft = ArrangeHillDwarfAcolyte();

        // Act
        var result = await _sut.Handle(new ChooseLanguagesCommand(_draftId, ["celestial-phb", "celestial-phb"]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.DuplicateLanguages");
        draft.SelectedLanguageIds.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private CharacterDraft NewDraft()
    {
        var draft = CharacterDraft.CreateEmpty(_userId, new FakeTimeProvider(new DateTimeOffset(2025, 1, 5, 14, 30, 0, TimeSpan.Zero)));
        draft.ChooseEdition(RulesEdition.Edition2014);

        return draft;
    }
    private CharacterDraft ArrangeHillDwarfAcolyte()
    {
        var draft = ArrangeDraft(raceId: "dwarf", backgroundId: "acolyte");
        ArrangeRace(RaceWithLanguages("dwarf", "Dwarf", ["Common", "Dwarvish"]));
        ArrangeBackground(new Background { Id = "acolyte", Name = "Acolyte", Edition = RulesEdition.Edition2014, Languages = ["any", "any"] });
        return draft;
    }

    // A 2024 species has no languages; the background names Common and leaves two picks
    private CharacterDraft ArrangeDwarfAcolyte2024(int level = 1, params ClassLanguageGrant[] classLanguages)
    {
        var draft = ArrangeDraft(raceId: "dwarf_2024", backgroundId: "acolyte_2024", edition: RulesEdition.Edition2024, level: level);
        ArrangeClass(RulesEdition.Edition2024, classLanguages);
        ArrangeRace(new Race { Id = "dwarf_2024", Name = "Dwarf", Edition = RulesEdition.Edition2024, Source = "XPHB", Size = "Medium", Speed = 30 });
        ArrangeBackground(new Background
        {
            Id = "acolyte_2024",
            Name = "Acolyte",
            Edition = RulesEdition.Edition2024,
            Source = "XPHB",
            Languages = ["Common", "any", "any"],
        });
        return draft;
    }

    // A fighter, whose class gives no language unless a test says
    private CharacterDraft ArrangeDraft(
        string raceId, string backgroundId, string? subraceId = null, string edition = RulesEdition.Edition2014, int level = 1)
    {
        var draft = CharacterDraft.CreateEmpty(
            _userId,
            new FakeTimeProvider(new DateTimeOffset(2025, 1, 5, 14, 30, 0, TimeSpan.Zero)));
        draft.ChooseEdition(edition);
        draft.SetNameAndLevel("Thorin", level);
        draft.SetRace(raceId, subraceId);
        draft.SetClass("fighter");
        draft.SetBackground(backgroundId);
        ArrangeClass(edition);

        _draftRepositoryMock
            .Setup(r => r.GetByIdForUpdateAsync(_draftId, _userId, _cts.Token))
            .ReturnsAsync(draft);

        return draft;
    }

    private void ArrangeClass(string edition, params ClassLanguageGrant[] languages) =>
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("fighter", _cts.Token)).ReturnsAsync(new Class
        {
            Id = "fighter",
            Name = "Fighter",
            Edition = edition,
            HitDie = "1d10",
            LanguageGrants = [.. languages],
        });

    private void ArrangeRace(Race race) =>
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync(race.Id, _cts.Token)).ReturnsAsync(race);

    private static Race RaceWithLanguages(string id, string name, string[] languages, int languageChoiceCount = 0) => new()
    {
        Id = id,
        Name = name,
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        Size = "Medium",
        Speed = 30,
        LanguageChoiceCount = languageChoiceCount,
        RaceLanguages = languages.Select(language => new RaceLanguage { RaceId = id, Language = language }).ToList(),
    };

    private void ArrangeBackground(Background background) =>
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync(background.Id, _cts.Token)).ReturnsAsync(background);

    private static LanguageReadModel Language(string id, string name, string type) =>
        new() { Id = id, Name = name, Type = type };

    public void Dispose()
    {
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }
}
