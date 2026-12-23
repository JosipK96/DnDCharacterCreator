using CharacterCreatorApp.Application.Common.Interfaces;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseBonusSpells;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseFightingStyles;
using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseSpells;
using CharacterCreatorApp.Application.Features.CharacterCreation.FinalizeCharacter;
using CharacterCreatorApp.Application.Features.CharacterCreation.SetAbilityScoreImprovements;
using CharacterCreatorApp.Application.Features.CharacterCreation.SetClass;
using CharacterCreatorApp.Application.Features.CharacterManagement.LevelUpCharacter;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Feats;
using CharacterCreatorApp.Application.ReadModels.Spells;
using CharacterCreatorApp.Domain.Common.Results;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Feats;
using CharacterCreatorApp.Domain.DomainModels.Races;
using CharacterCreatorApp.Domain.DomainModels.Spells;
using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

using Microsoft.Extensions.Time.Testing;

using Moq;

namespace CharacterCreatorApp.Application.UnitTests.Handlers;

/// <summary>
/// The spells a level-up asks about, from opening it to the saved character (#202): the picks of
/// the feats a 2024 fighter keeps when it takes another feat or style, those a new feat owes, and
/// a pick the class or subclass has come to give.
/// </summary>
public class LevelUpSpellsTests : IDisposable
{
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

    private readonly Guid _userId = new("00000000-0000-0000-0000-000000000001");
    private CharacterDraft? _opened;

    public LevelUpSpellsTests()
    {
        _userContextMock.Setup(x => x.UserId).Returns(_userId);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(_cts.Token)).Returns(Task.CompletedTask);
        _raceRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("orc", _cts.Token)).ReturnsAsync(Orc());
        _raceRepositoryMock.Setup(r => r.GetByIdWithSubracesAsync("orc", _cts.Token)).ReturnsAsync(Orc());
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("sage", _cts.Token)).ReturnsAsync(Background("sage", "magic_initiate"));
        _backgroundRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync("soldier", _cts.Token)).ReturnsAsync(Background("soldier", featId: null));
        _languageRepositoryMock.Setup(r => r.GetAllForEditionAsync(RulesEdition.Edition2024, _cts.Token)).ReturnsAsync([]);
        _featRepositoryMock
            .Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<string>>(), _cts.Token))
            .ReturnsAsync((IEnumerable<string> ids, CancellationToken _) => Feats().FindAll(f => ids.Contains(f.Id)));
        _draftRepositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<CharacterDraft>(), _cts.Token))
            .Callback<CharacterDraft, CancellationToken>((draft, _) => _opened = draft)
            .Returns(Task.CompletedTask);

        ArrangeSpellList("wizard", Spell("fire_bolt", 0), Spell("mage_hand", 0), Spell("shield", 1));
        ArrangeSpellList("cleric", Spell("light", 0), Spell("guidance", 0), Spell("bless", 1), Spell("command", 1), Spell("sanctuary", 1));
        ArrangeSpellList("ranger", Spell("hunters_mark", 1), Spell("cure_wounds", 1), Spell("goodberry", 1));
    }

    [Fact]
    public async Task LevelUp_AFighterTakingAFeatAtFour_KeepsTheSpellsOfItsBackgroundsMagicInitiate()
    {
        // Arrange - the feat's spells were picked when the character was made
        var character = ArrangeSaved(Fighter(), "champion", level: 3, "sage", build =>
        {
            build.ChooseFightingStyles(["defense"]);
            build.ChooseBonusSpells([], [WizardPick()]);
        });
        var levelUp = await StartLevelUpAsync(character);
        levelUp.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Improvements, DraftChoice.Spells);

        // Act - the spells step has nothing new to ask, so nothing is saved there
        var feat = await ImproveAsync(levelUp, improvements: [], "alert");
        var code = await FinalizeAsync(levelUp);

        // Assert
        feat.Should().BeNull();
        code.Should().BeNull();
        character.Level.Should().Be(4);
        character.FeatIds.Should().Equal("magic_initiate", "defense", "alert");
        character.FeatSpells.Should().BeEquivalentTo([WizardPick()]);
        character.SpellIds.Should().BeEquivalentTo("fire_bolt", "mage_hand", "shield");
    }

    [Fact]
    public async Task LevelUp_AChampionPickingItsSecondStyleAtSeven_KeepsTheSpellsOfItsBackgroundsMagicInitiate()
    {
        // Arrange
        List<Dictionary<string, int>> improvements = [new() { ["STR"] = 2 }, new() { ["CON"] = 2 }];
        var character = ArrangeSaved(Fighter(), "champion", level: 6, "sage", build =>
        {
            build.SetAbilityScoreImprovements(improvements);
            build.ChooseFightingStyles(["defense"]);
            build.ChooseBonusSpells([], [WizardPick()]);
        });
        var levelUp = await StartLevelUpAsync(character);
        levelUp.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Improvements, DraftChoice.Spells);

        // Act - the improvements step saves its improvements first, then the styles
        var improved = await ImproveAsync(levelUp, improvements);
        var styles = await ChooseStylesAsync(levelUp, "defense", "archery");
        var code = await FinalizeAsync(levelUp);

        // Assert
        improved.Should().BeNull();
        styles.Should().BeNull();
        code.Should().BeNull();
        character.Level.Should().Be(7);
        character.FeatIds.Should().Equal("magic_initiate", "defense", "archery");
        character.FeatSpells.Should().BeEquivalentTo([WizardPick()]);
    }

    [Fact]
    public async Task LevelUp_AFighterTakingMagicInitiateAtFour_IsAskedForItsSpellsAndSavesThem()
    {
        // Arrange - its first feat with spells, at a level that changes none of the class's
        var character = ArrangeSaved(Fighter(), "champion", level: 3, "soldier", build => build.ChooseFightingStyles(["defense"]));
        var levelUp = await StartLevelUpAsync(character);
        levelUp.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Improvements, DraftChoice.Spells);
        await ImproveAsync(levelUp, improvements: [], "magic_initiate");
        var before = await FinalizeAsync(levelUp);

        // Act
        var spells = await ChooseBonusSpellsAsync(levelUp, WizardPick());
        var after = await FinalizeAsync(levelUp);

        // Assert
        before.Should().Be("CharacterDraft.BonusSpellPicksMismatch");
        spells.Should().BeNull();
        after.Should().BeNull();
        character.Level.Should().Be(4);
        character.FeatSpells.Should().BeEquivalentTo([WizardPick()]);
    }

    [Fact]
    public async Task LevelUp_AFighterRaisingAScoreAtFour_FinishesWithNothingSavedOnTheSpellsStep()
    {
        // Arrange - no feat of its own or its background's has spells
        var character = ArrangeSaved(Fighter(), "champion", level: 3, "soldier", build => build.ChooseFightingStyles(["defense"]));
        var levelUp = await StartLevelUpAsync(character);
        levelUp.LevelUpChoices.Should().Contain(DraftChoice.Spells);

        // Act
        var improved = await ImproveAsync(levelUp, [new() { ["STR"] = 2 }]);
        var code = await FinalizeAsync(levelUp);

        // Assert
        improved.Should().BeNull();
        code.Should().BeNull();
        character.Level.Should().Be(4);
        character.AbilityScores["STR"].Should().Be(17);
        character.SpellIds.Should().BeEmpty();
    }

    [Fact]
    public async Task LevelUp_ARangerWhoPickedHuntersMark_IsSavedWithAnotherSpellInItsPlace()
    {
        // Arrange - picked before the class data came to give it; level 6 changes no spell count
        var character = ArrangeSaved(Ranger(), "hunter", level: 5, "soldier", build => build.SetSpells(["hunters_mark", "cure_wounds"]));
        var levelUp = await StartLevelUpAsync(character);
        levelUp.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Spells);
        var before = await FinalizeAsync(levelUp);

        // Act - the step shows one free pick, and the player takes Goodberry
        var spells = await ChooseSpellsAsync(levelUp, "cure_wounds", "goodberry");
        var after = await FinalizeAsync(levelUp);

        // Assert
        before.Should().Be("Spell.AlwaysPrepared");
        spells.Should().BeNull();
        after.Should().BeNull();
        character.Level.Should().Be(6);
        character.SpellIds.Should().BeEquivalentTo("cure_wounds", "goodberry", "hunters_mark");
    }

    [Fact]
    public async Task LevelUp_AClericWhoPickedBlessTakingTheLifeDomain_IsSavedWithAnotherSpellInItsPlace()
    {
        // Arrange - the domain picked at 3 always has Bless prepared; a first subclass keeps the picks
        var character = ArrangeSaved(Cleric(), subclassId: null, level: 2, "soldier", build => build.SetSpells(["light", "bless", "command"]));
        var levelUp = await StartLevelUpAsync(character);
        levelUp.LevelUpChoices.Should().Equal(DraftChoice.HitPoints, DraftChoice.Subclass, DraftChoice.Spells);
        var subclass = await SetClassAsync(levelUp, "life");
        var before = await FinalizeAsync(levelUp);

        // Act
        var spells = await ChooseSpellsAsync(levelUp, "light", "command", "sanctuary");
        var after = await FinalizeAsync(levelUp);

        // Assert
        subclass.Should().BeNull();
        before.Should().Be("Spell.AlwaysPrepared");
        spells.Should().BeNull();
        after.Should().BeNull();
        character.SubclassId.Should().Be("life");
        character.SpellIds.Should().BeEquivalentTo("light", "command", "sanctuary", "bless");
    }

    public void Dispose()
    {
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }

    // Opens the level-up and keeps its hit points, which every level-up asks for first
    private async Task<CharacterDraft> StartLevelUpAsync(Character character)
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

        var levelUp = _opened!;
        levelUp.SetHitDieResults(new Dictionary<int, int> { [levelUp.Level!.Value] = 5 });
        _draftRepositoryMock.Setup(r => r.GetByIdForUpdateAsync(levelUp.Id, _userId, _cts.Token)).ReturnsAsync(levelUp);

        return levelUp;
    }

    private async Task<string?> ImproveAsync(CharacterDraft draft, List<Dictionary<string, int>> improvements, params string[] featIds) =>
        CodeOf(await new SetAbilityScoreImprovementsCommandHandler(
                _draftRepositoryMock.Object,
                _classRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _featRepositoryMock.Object,
                _unitOfWorkMock.Object,
                _userContextMock.Object)
            .Handle(new SetAbilityScoreImprovementsCommand(draft.Id, improvements, [.. featIds]), _cts.Token));

    private async Task<string?> ChooseStylesAsync(CharacterDraft draft, params string[] featIds) =>
        CodeOf(await new ChooseFightingStylesCommandHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _classRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _featRepositoryMock.Object,
                _userContextMock.Object,
                _unitOfWorkMock.Object)
            .Handle(new ChooseFightingStylesCommand(draft.Id, [.. featIds]), _cts.Token));

    private async Task<string?> SetClassAsync(CharacterDraft draft, string subclassId) =>
        CodeOf(await new SetCharacterClassCommandHandler(
                _draftRepositoryMock.Object,
                _userContextMock.Object,
                _classRepositoryMock.Object,
                _unitOfWorkMock.Object)
            .Handle(new SetCharacterClassCommand(draft.Id, draft.ClassId!, subclassId), _cts.Token));

    private async Task<string?> ChooseSpellsAsync(CharacterDraft draft, params string[] spellIds) =>
        CodeOf(await new ChooseSpellsCommandHandler(
                _draftRepositoryMock.Object,
                _spellRepositoryMock.Object,
                _classRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _languageRepositoryMock.Object,
                _featRepositoryMock.Object,
                _userContextMock.Object,
                _unitOfWorkMock.Object,
                _timeProvider)
            .Handle(new ChooseSpellsCommand(draft.Id, [.. spellIds]), _cts.Token));

    private async Task<string?> ChooseBonusSpellsAsync(CharacterDraft draft, params FeatSpellPick[] featSpells) =>
        CodeOf(await new ChooseBonusSpellsCommandHandler(
                _draftRepositoryMock.Object,
                _raceRepositoryMock.Object,
                _backgroundRepositoryMock.Object,
                _featRepositoryMock.Object,
                _spellRepositoryMock.Object,
                _userContextMock.Object,
                _unitOfWorkMock.Object)
            .Handle(new ChooseBonusSpellsCommand(draft.Id, [], [.. featSpells]), _cts.Token));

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

    private static string? CodeOf(Response result) => result.IsSuccess ? null : result.Errors[0].Code;

    // A 2024 character saved at this level, with the draft that made it as its build
    private Character ArrangeSaved(Class @class, string? subclassId, int level, string backgroundId, Action<CharacterDraft> choose)
    {
        var build = CharacterDraft.CreateEmpty(_userId, _timeProvider);
        build.ChooseEdition(RulesEdition.Edition2024);
        build.SetNameAndLevel("Shump", level);
        build.SetRace("orc");
        build.SetClass(@class.Id, subclassId);
        build.SetBackground(backgroundId);
        build.SetBaseAbilityScores(
            new Dictionary<string, int> { ["STR"] = 15, ["DEX"] = 14, ["CON"] = 13, ["INT"] = 12, ["WIS"] = 10, ["CHA"] = 8 },
            AbilityScoreMethod.StandardArray);
        choose(build);

        var character = Character.Create(
            _userId, "Shump", level, RulesEdition.Edition2024, "orc", null, @class.Id, subclassId, backgroundId, build.BaseAbilityScores, _timeProvider);
        build.MarkAsCompleted(character.Id);

        _classRepositoryMock.Setup(r => r.GetByIdWithDetailsAsync(@class.Id, _cts.Token)).ReturnsAsync(@class);
        _classRepositoryMock.Setup(r => r.GetByIdWithSubclassesAsync(@class.Id, _cts.Token)).ReturnsAsync(@class);
        _characterRepositoryMock.Setup(r => r.GetByIdAsync(character.Id, _userId, _cts.Token)).ReturnsAsync(character);
        _draftRepositoryMock.Setup(r => r.GetEditAsync(character.Id, _userId, _cts.Token)).ReturnsAsync((CharacterDraft?)null);
        _draftRepositoryMock.Setup(r => r.GetBuildAsync(character.Id, _userId, _cts.Token)).ReturnsAsync(build);
        _draftRepositoryMock.Setup(r => r.DeleteAsync(build, _cts.Token)).Returns(Task.CompletedTask);

        return character;
    }

    private void ArrangeSpellList(string classId, params SpellReadModel[] spells) =>
        _spellRepositoryMock.Setup(r => r.GetByClassIdAsync(classId, _cts.Token)).ReturnsAsync([.. spells]);

    private static FeatSpellPick WizardPick() =>
        new() { FeatId = "magic_initiate", ClassId = "wizard", SpellIds = ["fire_bolt", "mage_hand", "shield"] };

    private static Race Orc() => new()
    {
        Id = "orc",
        Name = "Orc",
        Edition = RulesEdition.Edition2024,
        Source = "XPHB",
        Size = "Medium",
        Speed = 30,
    };

    private static Background Background(string id, string? featId) =>
        new() { Id = id, Name = id, Edition = RulesEdition.Edition2024, Source = "XPHB", FeatId = featId };

    // The fighter's style at 1 and the Champion's second one at 7
    private static Class Fighter()
    {
        var fighter = Class("fighter", "Fighter", new Subclass { Id = "champion", ClassId = "fighter", Name = "Champion", Source = "XPHB" });
        fighter.AsiLevels = [4, 6, 8, 12, 14, 16, 19];
        fighter.Features = [Feature("fighter_fighting_style", "Fighting Style", 1)];
        fighter.Subclasses[0].Features = [Feature("champion_additional_fighting_style", "Additional Fighting Style", 7, "champion")];
        return fighter;
    }

    // Two spells at both 5 and 6, and Hunter's Mark on top of them from 1
    private static Class Ranger()
    {
        var ranger = Class("ranger", "Ranger", new Subclass { Id = "hunter", ClassId = "ranger", Name = "Hunter", Source = "XPHB" });
        ranger.SpellProgression =
        [
            new ClassSpellProgression { ClassId = "ranger", CharacterLevel = 5, SpellsKnown = 2, MaxSpellLevel = 1 },
            new ClassSpellProgression { ClassId = "ranger", CharacterLevel = 6, SpellsKnown = 2, MaxSpellLevel = 1 },
        ];
        ranger.AlwaysPreparedSpells = [new ClassSpell { SpellId = "hunters_mark", Level = 1 }];
        return ranger;
    }

    private static Class Cleric()
    {
        var life = new Subclass { Id = "life", ClassId = "cleric", Name = "Life Domain", Source = "XPHB" };
        life.Spells = [new SpellSubclass { SpellId = "bless", SubclassId = "life", Level = 3, IsAlwaysPrepared = true }];
        var cleric = Class("cleric", "Cleric", life);
        cleric.SpellProgression =
        [
            new ClassSpellProgression { ClassId = "cleric", CharacterLevel = 2, CantripsKnown = 1, SpellsKnown = 2, MaxSpellLevel = 1 },
            new ClassSpellProgression { ClassId = "cleric", CharacterLevel = 3, CantripsKnown = 1, SpellsKnown = 2, MaxSpellLevel = 1 },
        ];
        return cleric;
    }

    private static Class Class(string id, string name, Subclass subclass) => new()
    {
        Id = id,
        Name = name,
        Edition = RulesEdition.Edition2024,
        Source = "XPHB",
        HitDie = "1d10",
        SubclassLevel = 3,
        Subclasses = [subclass],
    };

    private static Feature Feature(string id, string name, int level, string? subclassId = null) =>
        new() { Id = id, Name = name, Description = "A feature.", Level = level, SubclassId = subclassId, Type = "class" };

    private static List<FeatReadModel> Feats() =>
    [
        Feat("alert", "Alert", "Origin"),
        Feat("defense", "Defense", FeatCategory.FightingStyle),
        Feat("archery", "Archery", FeatCategory.FightingStyle),
        Feat("magic_initiate", "Magic Initiate", "Origin", new BonusSpellChoice { ClassIds = ["cleric", "wizard"], Cantrips = 2, FirstLevelSpells = 1 }),
    ];

    private static FeatReadModel Feat(string id, string name, string category, BonusSpellChoice? spellChoice = null) => new()
    {
        Id = id,
        Name = name,
        Description = "A feat.",
        Edition = RulesEdition.Edition2024,
        Source = "XPHB",
        Category = category,
        SpellChoice = spellChoice,
    };

    private static SpellReadModel Spell(string id, int level) => new()
    {
        Id = id,
        Name = id,
        Source = "XPHB",
        Level = level,
        School = "Evocation",
        CastingTimeUnit = "action",
        RangeType = "point",
        DurationType = "instant",
        Description = "A spell.",
    };
}
