using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Features.CharacterCreation.GetExpertiseChoices;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Feats;
using CharacterCreatorApp.Application.ReadModels.Proficiencies;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Feats;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

using Microsoft.Extensions.Time.Testing;

using Moq;

namespace CharacterCreatorApp.Application.UnitTests.Handlers;

/// <summary>A 2014 bard, a criminal (stealth), who picked perception for the class.</summary>
public class GetExpertiseChoicesQueryHandlerTests : IDisposable
{
    private readonly Mock<ICharacterDraftRepository> _draftRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IClassRepository> _classRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IBackgroundRepository> _backgroundRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IFeatRepository> _featRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IProficiencyRepository> _proficiencyRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IUserContext> _userContextMock = new(MockBehavior.Strict);
    private readonly CancellationTokenSource _cts = new();
    private readonly GetExpertiseChoicesQueryHandler _sut;

    private readonly Guid _userId = new("00000000-0000-0000-0000-000000000001");
    private readonly Guid _draftId = new("00000000-0000-0000-0000-000000000002");

    public GetExpertiseChoicesQueryHandlerTests()
    {
        _userContextMock.Setup(x => x.UserId).Returns(_userId);
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("bard", _cts.Token)).ReturnsAsync(new Class
        {
            Id = "bard",
            Name = "Bard",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            HitDie = "1d8",
            ExpertiseGrants = [new ClassExpertiseGrant { Level = 3, Count = 2, Options = ["arcana", "perception", "stealth"] }],
        });
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("criminal", _cts.Token)).ReturnsAsync(new Background
        {
            Id = "criminal",
            Name = "Criminal",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            BackgroundProficiencies = [new BackgroundProficiency { BackgroundId = "criminal", ProficiencyId = "stealth" }],
        });

        // Whichever proficiencies are asked for, so a test sees exactly which ones were
        _proficiencyRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.IsAny<List<string>>(), _cts.Token))
            .ReturnsAsync((List<string> ids, CancellationToken _) => ids.ConvertAll(id => new ProficiencyReadModel { Id = id, Name = id, Type = "skill" }));

        _sut = new GetExpertiseChoicesQueryHandler(
            _draftRepositoryMock.Object,
            new Mock<IRaceRepository>(MockBehavior.Strict).Object,
            _classRepositoryMock.Object,
            _backgroundRepositoryMock.Object,
            _featRepositoryMock.Object,
            _proficiencyRepositoryMock.Object,
            _userContextMock.Object);
    }

    [Fact]
    public async Task Handle_ForABardReachingThree_OffersTheSkillsItIsProficientInByName()
    {
        // Arrange
        ArrangeDraft(level: 3);

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, [], []), _cts.Token);

        // Assert - not Arcana, which it isn't proficient in
        result.IsSuccess.Should().BeTrue();
        var choice = result.Value.Should().ContainSingle().Subject;
        (choice.SourceId, choice.OfferedBy, choice.Count).Should().Be(("bard", "Bard", 2));
        choice.Options.Select(o => o.Id).Should().Equal("perception", "stealth");
    }

    [Fact]
    public async Task Handle_BeforeTheClassGivesAny_OffersNone()
    {
        // Arrange
        ArrangeDraft(level: 2);

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, [], []), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_WithAFeatAndItsSkillNotSavedYet_AddsItsPickAndOffersThatSkill()
    {
        // Arrange - the step asks before it saves Skill Expert and the Arcana picked for it
        ArrangeDraft(level: 4);
        var skillExpert = new FeatReadModel
        {
            Id = "skill_expert_2014", Name = "Skill Expert", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "TCE", ExpertiseCount = 1,
        };
        _featRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { skillExpert.Id })), _cts.Token))
            .ReturnsAsync([skillExpert]);

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, [skillExpert.Id], ["arcana"]), _cts.Token);

        // Assert
        result.Value.Select(c => (c.OfferedBy, c.Count)).Should().Equal(("Bard", 2), ("Skill Expert", 1));
        result.Value.Should().AllSatisfy(c => c.Options.Select(o => o.Id).Should().Equal("arcana", "perception", "stealth"));
    }

    [Fact]
    public async Task Handle_WithABackgroundFeatThatGivesExpertise_AddsItsPickThoughTheStepDoesNotNameIt()
    {
        // Arrange - the step sends only the feats taken in it; the background gives this one
        ArrangeDraft(level: 1);
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("criminal", _cts.Token)).ReturnsAsync(new Background
        {
            Id = "criminal",
            Name = "Criminal",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            FeatId = "prodigy",
            BackgroundProficiencies = [new BackgroundProficiency { BackgroundId = "criminal", ProficiencyId = "stealth" }],
        });
        _featRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { "prodigy" })), _cts.Token))
            .ReturnsAsync([new FeatReadModel { Id = "prodigy", Name = "Prodigy", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "XGE", ExpertiseCount = 1 }]);

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, [], []), _cts.Token);

        // Assert
        var choice = result.Value.Should().ContainSingle().Subject;
        (choice.SourceId, choice.Count).Should().Be(("prodigy", 1));
        choice.Options.Select(o => o.Id).Should().Equal("perception", "stealth");
    }

    [Theory]
    // Perception is the class's pick, so Keen Mind's pick of it is expertise; arcana is new, so it is only proficiency
    [InlineData("perception", new[] { "stealth" })]
    [InlineData("arcana", new[] { "arcana", "perception", "stealth" })]
    public async Task Handle_WithAKeenMindPick_LeavesOutTheSkillItGaveExpertiseIn(string pick, string[] expected)
    {
        // Arrange
        ArrangeDraft(level: 3);
        ArrangeFeat(new FeatReadModel
        {
            Id = "keen_mind_2024", Name = "Keen Mind", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "XPHB",
            Choice = new FeatChoice { Type = FeatChoice.Skills, Count = 1, Options = ["arcana", "perception"], ExpertiseWhenProficient = true },
        });

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, ["keen_mind_2024"], [pick]), _cts.Token);

        // Assert
        result.Value.Should().ContainSingle().Which.Options.Select(o => o.Id).Should().Equal(expected);
    }

    [Fact]
    public async Task Handle_WithAFeatThatNamesItsExpertise_LeavesThatSkillOut()
    {
        // Arrange - Boon of Terror gives Intimidation and its expertise; the test's feat names stealth, a skill the bard has
        ArrangeDraft(level: 3);
        ArrangeFeat(new FeatReadModel
        {
            Id = "boon_of_terror", Name = "Boon of Terror", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "FRHoF",
            GrantedProficiencyIds = ["stealth"], GrantedExpertiseIds = ["stealth"],
        });

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, ["boon_of_terror"], []), _cts.Token);

        // Assert
        result.Value.Should().ContainSingle().Which.Options.Select(o => o.Id).Should().Equal("perception");
    }

    [Fact]
    public async Task Handle_WhenTheDraftIsNotTheirs_ReturnsNotFound()
    {
        // Arrange
        _draftRepositoryMock.Setup(r => r.GetByIdAsync(_draftId, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, [], []), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.NotFound");
    }

    [Fact]
    public async Task Handle_BeforeAClassIsChosen_ReturnsClassAndLevelRequired()
    {
        // Arrange
        ArrangeDraft(level: 3, hasClass: false);

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, [], []), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.ClassAndLevelRequired");
    }

    [Fact]
    public async Task Handle_WhenTheClassIsGone_ReturnsClassNotFound()
    {
        // Arrange
        ArrangeDraft(level: 3);
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("bard", _cts.Token)).ReturnsAsync((Class?)null);

        // Act
        var result = await _sut.Handle(new GetExpertiseChoicesQuery(_draftId, [], []), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("Class.NotFound");
    }

    public void Dispose()
    {
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }

    private void ArrangeFeat(FeatReadModel feat) =>
        _featRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { feat.Id })), _cts.Token))
            .ReturnsAsync([feat]);

    private void ArrangeDraft(int level, bool hasClass = true)
    {
        var draft = CharacterDraft.CreateEmpty(_userId, new FakeTimeProvider(new DateTimeOffset(2025, 1, 5, 14, 30, 0, TimeSpan.Zero)));
        draft.ChooseEdition(RulesEdition.Edition2014);
        draft.SetNameAndLevel("Scanlan", level);

        if (hasClass)
        {
            draft.SetClass("bard");
            draft.SetClassProficiencies(["perception"]);
        }

        draft.SetBackground("criminal");
        _draftRepositoryMock.Setup(r => r.GetByIdAsync(_draftId, _userId, _cts.Token)).ReturnsAsync(draft);
    }
}
