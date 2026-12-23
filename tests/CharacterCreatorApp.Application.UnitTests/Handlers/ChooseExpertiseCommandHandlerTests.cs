using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseExpertise;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Feats;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Feats;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

using Microsoft.Extensions.Time.Testing;

using Moq;

namespace CharacterCreatorApp.Application.UnitTests.Handlers;

/// <summary>
/// A 2014 rogue, a criminal: stealth and deception from the background, light armor and thieves'
/// tools from the class, and perception and insight picked for the class.
/// </summary>
public class ChooseExpertiseCommandHandlerTests : IDisposable
{
    private readonly Mock<ICharacterDraftRepository> _draftRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IClassRepository> _classRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IBackgroundRepository> _backgroundRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IFeatRepository> _featRepositoryMock = new(MockBehavior.Strict);
    private readonly Mock<IUserContext> _userContextMock = new(MockBehavior.Strict);
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new(MockBehavior.Strict);
    private readonly CancellationTokenSource _cts = new();
    private readonly ChooseExpertiseCommandHandler _sut;

    private readonly Guid _userId = new("00000000-0000-0000-0000-000000000001");
    private readonly Guid _draftId = new("00000000-0000-0000-0000-000000000002");

    public ChooseExpertiseCommandHandlerTests()
    {
        _userContextMock.Setup(x => x.UserId).Returns(_userId);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(_cts.Token)).Returns(Task.CompletedTask);
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("rogue", _cts.Token)).ReturnsAsync(Rogue());
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("criminal", _cts.Token)).ReturnsAsync(Criminal());

        _sut = new ChooseExpertiseCommandHandler(
            _draftRepositoryMock.Object,
            new Mock<IRaceRepository>(MockBehavior.Strict).Object,
            _classRepositoryMock.Object,
            _backgroundRepositoryMock.Object,
            _featRepositoryMock.Object,
            _userContextMock.Object,
            _unitOfWorkMock.Object);
    }

    [Theory]
    [InlineData(1, new[] { "stealth", "perception" })]
    [InlineData(1, new[] { "stealth", "thieves-tools" })]
    [InlineData(6, new[] { "stealth", "perception", "insight", "deception" })]
    public async Task Handle_WithTheRoguesPicksFromWhatItIsProficientIn_SavesThem(int level, string[] picks)
    {
        // Arrange
        var draft = ArrangeDraft(level);

        // Act
        var result = await _sut.Handle(new ChooseExpertiseCommand(_draftId, [Pick("rogue", picks)]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue(because: string.Join("; ", result.Errors.Select(e => e.Description)));
        draft.ExpertisePicks.Should().ContainSingle().Which.ProficiencyIds.Should().Equal(picks);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(_cts.Token), Times.Once);
    }

    [Fact]
    public async Task Handle_WithSkillExpertsOwnNewSkill_SavesItBesideTheClassesPicks()
    {
        // Arrange - the feat gives a skill, then expertise in any skill, that one included
        var draft = ArrangeDraft(level: 4);
        ArrangeSkillExpert(draft, "arcana");

        // Act
        var result = await _sut.Handle(
            new ChooseExpertiseCommand(_draftId, [Pick("skill_expert_2014", "arcana"), Pick("rogue", "stealth", "perception")]), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeTrue(because: string.Join("; ", result.Errors.Select(e => e.Description)));
        draft.ExpertisePicks.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(1, new[] { "stealth" })]
    [InlineData(1, new[] { "stealth", "perception", "insight" })]
    [InlineData(1, new[] { "stealth", "stealth" })]
    // Light armor is a proficiency the rogue has, but no skill
    [InlineData(1, new[] { "stealth", "light-armor" })]
    [InlineData(6, new[] { "stealth", "perception" })]
    public async Task Handle_WithAnotherCountARepeatOrNoSkill_ReturnsInvalidExpertisePick(int level, string[] picks)
    {
        // Arrange
        var draft = ArrangeDraft(level);

        // Act
        var result = await _sut.Handle(new ChooseExpertiseCommand(_draftId, [Pick("rogue", picks)]), _cts.Token);

        // Assert
        AssertRefused(result, draft, "CharacterDraft.InvalidExpertisePick");
    }

    [Fact]
    public async Task Handle_WithASkillTheCharacterIsNotProficientIn_ReturnsExpertiseNotProficient()
    {
        // Arrange
        var draft = ArrangeDraft(level: 1);

        // Act
        var result = await _sut.Handle(new ChooseExpertiseCommand(_draftId, [Pick("rogue", "stealth", "arcana")]), _cts.Token);

        // Assert
        AssertRefused(result, draft, "CharacterDraft.ExpertiseNotProficient");
    }

    [Fact]
    public async Task Handle_WithASkillThatHasExpertiseAlready_ReturnsExpertiseAlreadyPicked()
    {
        // Arrange
        var draft = ArrangeDraft(level: 4);
        ArrangeSkillExpert(draft, "arcana");

        // Act
        var result = await _sut.Handle(
            new ChooseExpertiseCommand(_draftId, [Pick("rogue", "stealth", "perception"), Pick("skill_expert_2014", "stealth")]), _cts.Token);

        // Assert
        AssertRefused(result, draft, "CharacterDraft.ExpertiseAlreadyPicked");
    }

    [Fact]
    public async Task Handle_WithASkillAFeatGivesExpertiseIn_ReturnsExpertiseAlreadyPicked()
    {
        // Arrange - a feat like Boon of Terror gives deception and its expertise; the rogue has it from the background
        var draft = ArrangeDraft(level: 1);
        ArrangeFeat(draft, new FeatReadModel
        {
            Id = "boon_of_terror", Name = "Boon of Terror", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "FRHoF",
            GrantedProficiencyIds = ["deception"], GrantedExpertiseIds = ["deception"],
        });

        // Act
        var result = await _sut.Handle(new ChooseExpertiseCommand(_draftId, [Pick("rogue", "stealth", "deception")]), _cts.Token);

        // Assert
        AssertRefused(result, draft, "CharacterDraft.ExpertiseAlreadyPicked");
    }

    [Theory]
    // Stealth is the background's, so Keen Mind's pick of it is expertise; arcana is new, so it is only proficiency
    [InlineData("stealth", "stealth", "CharacterDraft.ExpertiseAlreadyPicked")]
    [InlineData("arcana", "arcana", null)]
    public async Task Handle_WithTheSkillOfAKeenMindPick_RefusesItOnlyWhenThePickGaveExpertise(string keenMindPick, string rogueSecondPick, string? refusal)
    {
        // Arrange
        var draft = ArrangeDraft(level: 1);
        ArrangeFeat(
            draft,
            new FeatReadModel
            {
                Id = "keen_mind_2024", Name = "Keen Mind", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "XPHB",
                Choice = new FeatChoice { Type = FeatChoice.Skills, Count = 1, Options = ["stealth", "arcana"], ExpertiseWhenProficient = true },
            },
            keenMindPick);

        // Act
        var result = await _sut.Handle(new ChooseExpertiseCommand(_draftId, [Pick("rogue", "perception", rogueSecondPick)]), _cts.Token);

        // Assert
        if (refusal is null)
        {
            result.IsSuccess.Should().BeTrue(because: string.Join("; ", result.Errors.Select(e => e.Description)));
            draft.ExpertisePicks.Should().ContainSingle();
        }
        else
        {
            AssertRefused(result, draft, refusal);
        }
    }

    [Theory]
    // None, another class's, and a feat's the character has not taken beside its own
    [InlineData]
    [InlineData("bard")]
    [InlineData("rogue", "prodigy")]
    public async Task Handle_WithPicksForAnythingButWhatGivesThem_ReturnsExpertiseIncomplete(params string[] sourceIds)
    {
        // Arrange
        var draft = ArrangeDraft(level: 1);

        // Act
        var result = await _sut.Handle(
            new ChooseExpertiseCommand(_draftId, [.. sourceIds.Select(id => Pick(id, "stealth", "perception"))]), _cts.Token);

        // Assert
        AssertRefused(result, draft, "Character.ExpertiseIncomplete");
    }

    [Fact]
    public async Task Handle_WhenTheDraftIsNotTheirs_ReturnsNotFound()
    {
        // Arrange
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(_draftId, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);

        // Act
        var result = await _sut.Handle(new ChooseExpertiseCommand(_draftId, []), _cts.Token);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be("CharacterDraft.NotFound");
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Handle_BeforeTheClassOrLevelIsChosen_ReturnsClassAndLevelRequired(bool hasClass, bool hasLevel)
    {
        // Arrange
        var draft = ArrangeDraft(hasLevel ? 1 : null, hasClass);

        // Act
        var result = await _sut.Handle(new ChooseExpertiseCommand(_draftId, [Pick("rogue", "stealth", "perception")]), _cts.Token);

        // Assert
        AssertRefused(result, draft, "CharacterDraft.ClassAndLevelRequired");
    }

    [Fact]
    public async Task Handle_WhenTheClassIsGone_ReturnsClassNotFound()
    {
        // Arrange
        var draft = ArrangeDraft(level: 1);
        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("rogue", _cts.Token)).ReturnsAsync((Class?)null);

        // Act
        var result = await _sut.Handle(new ChooseExpertiseCommand(_draftId, [Pick("rogue", "stealth", "perception")]), _cts.Token);

        // Assert
        AssertRefused(result, draft, "Class.NotFound");
    }

    public void Dispose()
    {
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }

    private static ExpertisePick Pick(string sourceId, params string[] proficiencyIds) =>
        new() { SourceId = sourceId, ProficiencyIds = [.. proficiencyIds] };

    private void AssertRefused(Domain.Common.Results.Response result, CharacterDraft draft, string code)
    {
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Code.Should().Be(code);
        draft.ExpertisePicks.Should().BeEmpty();
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private CharacterDraft ArrangeDraft(int? level, bool hasClass = true)
    {
        var draft = CharacterDraft.CreateEmpty(_userId, new FakeTimeProvider(new DateTimeOffset(2025, 1, 5, 14, 30, 0, TimeSpan.Zero)));
        draft.ChooseEdition(RulesEdition.Edition2014);

        if (level is { } chosen)
        {
            draft.SetNameAndLevel("Vex", chosen);
        }

        if (hasClass)
        {
            draft.SetClass("rogue");
            draft.SetClassProficiencies(["perception", "insight"]);
        }

        draft.SetBackground("criminal");
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(_draftId, _userId, _cts.Token)).ReturnsAsync(draft);

        return draft;
    }

    private void ArrangeSkillExpert(CharacterDraft draft, string skillId)
    {
        draft.SetFeats(["skill_expert_2014"], null, [new FeatProficiencyPick { FeatId = "skill_expert_2014", ProficiencyIds = [skillId] }]);
        var skillExpert = new FeatReadModel
        {
            Id = "skill_expert_2014", Name = "Skill Expert", Description = "A feat.", Edition = RulesEdition.Edition2014, Source = "TCE", ExpertiseCount = 1,
        };
        _featRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { skillExpert.Id })), _cts.Token))
            .ReturnsAsync([skillExpert]);
    }

    private void ArrangeFeat(CharacterDraft draft, FeatReadModel feat, params string[] proficiencyPicks)
    {
        draft.SetFeats(
            [feat.Id],
            null,
            proficiencyPicks.Length == 0 ? null : [new FeatProficiencyPick { FeatId = feat.Id, ProficiencyIds = [.. proficiencyPicks] }]);
        _featRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.Is<IEnumerable<string>>(ids => ids.SequenceEqual(new[] { feat.Id })), _cts.Token))
            .ReturnsAsync([feat]);
    }

    private static Class Rogue()
    {
        string[] options = ["stealth", "perception", "insight", "deception", "arcana", "thieves-tools"];

        return new Class
        {
            Id = "rogue",
            Name = "Rogue",
            Edition = RulesEdition.Edition2014,
            Source = "PHB",
            HitDie = "1d8",
            ClassProficiencies =
            [
                new ClassProficiency { ClassId = "rogue", ProficiencyId = "light-armor" },
                new ClassProficiency { ClassId = "rogue", ProficiencyId = "thieves-tools" },
            ],
            ExpertiseGrants =
            [
                new ClassExpertiseGrant { Level = 1, Count = 2, Options = [.. options] },
                new ClassExpertiseGrant { Level = 6, Count = 2, Options = [.. options] },
            ],
        };
    }

    private static Background Criminal() => new()
    {
        Id = "criminal",
        Name = "Criminal",
        Edition = RulesEdition.Edition2014,
        Source = "PHB",
        BackgroundProficiencies =
        [
            new BackgroundProficiency { BackgroundId = "criminal", ProficiencyId = "stealth" },
            new BackgroundProficiency { BackgroundId = "criminal", ProficiencyId = "deception" },
        ],
    };
}
