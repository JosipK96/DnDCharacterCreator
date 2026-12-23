using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Features.CharacterManagement.EditCharacter;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Backgrounds;
using CharacterCreatorApp.Application.ReadModels.Feats;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

using Microsoft.Extensions.Time.Testing;

using Moq;

namespace CharacterCreatorApp.Application.UnitTests.Handlers;

public class StartCharacterEditCommandHandlerTests : IDisposable
{
    private readonly Mock<ICharacterRepository> _characterRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ICharacterDraftRepository> _draftRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IRaceRepository> _raceRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IClassRepository> _classRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IBackgroundRepository> _backgroundRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IFeatRepository> _featRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<ILanguageRepository> _languageRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new(MockBehavior.Strict);
    private readonly Mock<IUserContext> _userContextMock = new(MockBehavior.Strict);
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 10, 23, 9, 0, 0, TimeSpan.Zero));
    private readonly CancellationTokenSource _cts = new();
    private readonly StartCharacterEditCommandHandler _sut;

    private readonly Guid _userId = Guid.CreateVersion7();
    private readonly Character _character;
    private CharacterDraft? _created;

    public StartCharacterEditCommandHandlerTests()
    {
        _character = Character.Create(
            _userId, "Mirabel", 4, RulesEdition.Edition2014, "elf", "elf_high", "wizard", "wizard_bladesinging", "sage",
            new Dictionary<string, int> { ["STR"] = 8, ["DEX"] = 16, ["CON"] = 14, ["INT"] = 17, ["WIS"] = 12, ["CHA"] = 10 },
            _timeProvider);

        _userContextMock.Setup(x => x.UserId).Returns(_userId);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(_cts.Token)).Returns(Task.CompletedTask);
        _characterRepositoryMock.Setup(r => r.GetByIdAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(_character);
        _draftRepositoryMock.Setup(r => r.GetEditAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);
        _draftRepositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<CharacterDraft>(), _cts.Token))
            .Callback<CharacterDraft, CancellationToken>((draft, _) => _created = draft)
            .Returns(Task.CompletedTask);

        _raceRepositoryMock.Setup(r => r.GetByIdWithSubracesAsync("elf", _cts.Token)).ReturnsAsync(Elf());
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("elf", _cts.Token)).ReturnsAsync(Elf());
        _classRepositoryMock.Setup(r => r.GetByIdWithSubclassesAsync("wizard", _cts.Token)).ReturnsAsync(Wizard());
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("wizard", _cts.Token)).ReturnsAsync(Wizard());
        _languageRepositoryMock.Setup(r => r.GetAllForEditionAsync(RulesEdition.Edition2014, _cts.Token)).ReturnsAsync([]);
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("sage", _cts.Token)).ReturnsAsync(Sage());

        _sut = new StartCharacterEditCommandHandler(
            _characterRepositoryMock.Object,
            _draftRepositoryMock.Object,
            _raceRepositoryMock.Object,
            _classRepositoryMock.Object,
            _backgroundRepositoryMock.Object,
            _featRepositoryMock.Object,
            _languageRepositoryMock.Object,
            _unitOfWorkMock.Object,
            _userContextMock.Object,
            _timeProvider);
    }

    [Fact]
    public async Task Handle_WithABuild_OpensACopyOfItAndLeavesTheBuildAlone()
    {
        // Arrange
        var build = Build();
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(build);

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created.Should().NotBeNull();
        result.Value.Should().Be(_created!.Id);
        _created.CharacterId.Should().Be(_character.Id);
        _created.IsCompleted.Should().BeFalse();
        _created.BaseAbilityScores.Should().BeEquivalentTo(build.BaseAbilityScores);
        _created.SelectedSpellIds.Should().Equal("fire_bolt", "shield");
        _created.ChoicesNeeded.Should().BeEmpty();
        build.IsCompleted.Should().BeTrue();

        _draftRepositoryMock.Verify(r => r.DeleteAsync(It.IsAny<CharacterDraft>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(_cts.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_WithABuildThatNeverPickedItsRacesSpellAbility_MarksTheSpellsStep()
    {
        // Arrange - a character made before the race asked for it
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(Build());
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("elf", _cts.Token)).ReturnsAsync(Elf(["INT", "WIS", "CHA"]));

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.ChoicesNeeded.Should().Equal(DraftChoice.Spells);
    }

    [Fact]
    public async Task Handle_WithABuildThatNeverPickedItsClassesLanguage_MarksTheLanguagesStep()
    {
        // Arrange - a character made before the class asked for it
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(Build());
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("wizard", _cts.Token)).ReturnsAsync(
            Wizard(new ClassLanguageGrant { Level = 1, ChoiceCount = 1 }));

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.ChoicesNeeded.Should().Equal(DraftChoice.Languages);
    }

    [Fact]
    public async Task Handle_WithABuildThatNeverPickedItsClassesExpertise_MarksTheImprovementsStep()
    {
        // Arrange - a wizard made before Scholar was asked for
        var wizard = Wizard();
        wizard.ExpertiseGrants = [new ClassExpertiseGrant { Level = 2, Count = 1, Options = ["arcana"] }];
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(Build());
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("wizard", _cts.Token)).ReturnsAsync(wizard);

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.ChoicesNeeded.Should().Equal(DraftChoice.Improvements);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_WithABuildWhoseFeatGivesExpertise_MarksTheImprovementsStepOnlyWithoutThePick(bool isPicked)
    {
        // Arrange
        var build = Build(draft =>
        {
            draft.SetFeats(["skill_expert_2014"]);

            if (isPicked)
            {
                draft.ChooseExpertise([new ExpertisePick { SourceId = "skill_expert_2014", ProficiencyIds = ["arcana"] }]);
            }
        });
        var skillExpert = new FeatReadModel
        {
            Id = "skill_expert_2014", Name = "Skill Expert", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "TCE", ExpertiseCount = 1,
        };
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(build);
        _featRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { skillExpert.Id })), _cts.Token))
            .ReturnsAsync([skillExpert]);

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.ChoicesNeeded.Should().Equal(isPicked ? [] : [DraftChoice.Improvements]);
    }

    [Fact]
    public async Task Handle_WithABuildThatPickedTheExpertiseItsFeatGivesNow_TakesThePickBackAndMarksTheStep()
    {
        // Arrange - saved before Boon of Terror's expertise was counted, with the wizard's pick on the same skill
        var wizard = Wizard();
        wizard.ExpertiseGrants = [new ClassExpertiseGrant { Level = 2, Count = 1, Options = ["arcana", "history"] }];
        var build = Build(draft =>
        {
            draft.SetFeats(["boon_of_terror"]);
            draft.ChooseExpertise([new ExpertisePick { SourceId = "wizard", ProficiencyIds = ["arcana"] }]);
        });
        var boon = new FeatReadModel
        {
            Id = "boon_of_terror", Name = "Boon of Terror", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "TCE",
            GrantedProficiencyIds = ["arcana"], GrantedExpertiseIds = ["arcana"],
        };
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(build);
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("wizard", _cts.Token)).ReturnsAsync(wizard);
        _featRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { boon.Id })), _cts.Token))
            .ReturnsAsync([boon]);

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.ExpertisePicks.Should().BeEmpty();
        _created.ChoicesNeeded.Should().Equal(DraftChoice.Improvements);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_WithABuildWhoseClassOrBackgroundIsGone_OpensItWithNothingMarked(bool classIsGone)
    {
        // Arrange - what it owes can't be counted; finalize reports the one that is gone
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(Build());

        if (classIsGone)
        {
            _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("wizard", _cts.Token)).ReturnsAsync((Class?)null);
        }
        else
        {
            _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("sage", _cts.Token)).ReturnsAsync((Background?)null);
        }

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.ChoicesNeeded.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WithABuildWhoseRaceIsGone_OpensItWithNothingMarked()
    {
        // Arrange
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(Build());
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("elf", _cts.Token)).ReturnsAsync((Race?)null);

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.ChoicesNeeded.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WithAnEditLeftUnsaved_DropsItAndStartsOverFromTheBuild()
    {
        // Arrange
        var build = Build();
        var unsaved = CharacterDraft.StartEdit(build, _timeProvider);
        unsaved.SetSpells(["magic_missile"]);
        _draftRepositoryMock.Setup(r => r.GetEditAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(unsaved);
        _draftRepositoryMock.Setup(r => r.DeleteAsync(unsaved, _cts.Token)).Returns(Task.CompletedTask);
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync(build);

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.Id.Should().NotBe(unsaved.Id);
        _created.SelectedSpellIds.Should().Equal("fire_bolt", "shield");
        _draftRepositoryMock.Verify(r => r.DeleteAsync(unsaved, _cts.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_WithoutABuild_KeepsWhatTheCharacterStoresWithItsBooks()
    {
        // Arrange - a Bladesinger (Tasha's) high elf sage: the subclass's book has to be allowed
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);
        _classRepositoryMock.Setup(r => r.GetByIdWithSubclassesAsync("wizard", _cts.Token)).ReturnsAsync(new Class
        {
            Id = "wizard",
            Name = "Wizard",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            HitDie = "1d6",
            Subclasses = [new Subclass { Id = "wizard_bladesinging", ClassId = "wizard", Name = "Bladesinging", Source = "TCE", Features = [] }],
        });
        _backgroundRepositoryMock.Setup(r => r.GetByIdAsync("sage", _cts.Token))
            .ReturnsAsync(new BackgroundReadModel { Id = "sage", Name = "Sage", Edition = RulesEdition.Edition2014, Source = "PHB" });

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.CharacterId.Should().Be(_character.Id);
        _created.AllowedSources.Should().Equal("PHB", "TCE");
        _created.SubclassId.Should().Be("wizard_bladesinging");
        _created.ChoicesNeeded.Should().Equal(DraftChoice.NotKeptByCharacter);
    }

    [Fact]
    public async Task Handle_WithoutABuildWhoseRaceClassAndBackgroundAreGone_AllowsOnlyTheDefaultBook()
    {
        // Arrange - an older character the seed data no longer has any of; there are no books to add
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);
        _raceRepositoryMock.Setup(r => r.GetByIdWithSubracesAsync("elf", _cts.Token)).ReturnsAsync((Race?)null);
        _classRepositoryMock.Setup(r => r.GetByIdWithSubclassesAsync("wizard", _cts.Token)).ReturnsAsync((Class?)null);
        _backgroundRepositoryMock.Setup(r => r.GetByIdAsync("sage", _cts.Token)).ReturnsAsync((BackgroundReadModel?)null);

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.CharacterId.Should().Be(_character.Id);
        _created.AllowedSources.Should().Equal("PHB");
    }

    [Fact]
    public async Task Handle_WithoutABuildWhoseSubraceAndSubclassAreGone_AllowsTheBooksOfTheRest()
    {
        // Arrange - the race, class and background still exist but no longer list the subrace or subclass
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(_character.Id, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);
        _raceRepositoryMock.Setup(r => r.GetByIdWithSubracesAsync("elf", _cts.Token)).ReturnsAsync(new Race
        {
            Id = "elf",
            Name = "Elf",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            Size = "Medium",
            Subraces = [],
        });
        _classRepositoryMock.Setup(r => r.GetByIdWithSubclassesAsync("wizard", _cts.Token)).ReturnsAsync(new Class
        {
            Id = "wizard",
            Name = "Wizard",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            HitDie = "1d6",
            Subclasses = [],
        });
        _backgroundRepositoryMock.Setup(r => r.GetByIdAsync("sage", _cts.Token))
            .ReturnsAsync(new BackgroundReadModel { Id = "sage", Name = "Sage", Edition = RulesEdition.Edition2014, Source = "PHB" });

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(_character.Id), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _created!.AllowedSources.Should().Equal("PHB");
    }
    [Fact]
    public async Task Handle_SomeoneElsesCharacter_ReturnsNotFoundAndOpensNothing()
    {
        // Arrange - the repository finds only the user's own characters
        var someoneElses = Guid.CreateVersion7();
        _characterRepositoryMock.Setup(r => r.GetByIdAsync(someoneElses, _userId, _cts.Token)).ReturnsAsync((Character?)null);

        // Act
        var result = await _sut.Handle(new StartCharacterEditCommand(someoneElses), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors[0].Code.Should().Be("Character.NotFound");
        _draftRepositoryMock.Verify(r => r.CreateAsync(It.IsAny<CharacterDraft>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    public void Dispose()
    {
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }

    private static Race Elf(List<string>? abilityOptions = null) => new()
    {
        Id = "elf",
        Name = "Elf",
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        Size = "Medium",
        Subraces = [new Subrace { Id = "elf_high", RaceId = "elf", Name = "High Elf", Source = "PHB", SpellcastingAbilityOptions = abilityOptions ?? [] }],
    };

    private static Class Wizard(params ClassLanguageGrant[] languages) => new()
    {
        Id = "wizard",
        Name = "Wizard",
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        HitDie = "1d6",
        LanguageGrants = [.. languages],
    };

    private static Background Sage() => new() { Id = "sage", Name = "Sage", Edition = RulesEdition.Edition2014, Source = "PHB" };

    // The completed draft Mirabel was made from
    private CharacterDraft Build(Action<CharacterDraft>? choose = null)
    {
        var build = CharacterDraft.CreateEmpty(_userId, _timeProvider);
        build.ChooseEdition(RulesEdition.Edition2014);
        build.SetNameAndLevel("Mirabel", 4);
        build.SetRace("elf", "elf_high");
        build.SetClass("wizard", "wizard_bladesinging");
        build.SetBackground("sage");
        build.SetBaseAbilityScores(
            new Dictionary<string, int> { ["STR"] = 8, ["DEX"] = 15, ["CON"] = 14, ["INT"] = 15, ["WIS"] = 12, ["CHA"] = 10 },
            AbilityScoreMethod.PointBuy);
        build.SetSpells(["fire_bolt", "shield"]);
        choose?.Invoke(build);
        build.MarkAsCompleted(_character.Id);
        return build;
    }
}
