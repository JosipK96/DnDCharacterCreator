using AngleSharp.Dom;

using Bunit;

using CharacterCreatorApp.Client.Pages.CharacterCreation.Components;
using CharacterCreatorApp.Client.UnitTests.Fixtures;
using CharacterCreatorApp.Contracts.Requests.CharacterDrafts;
using CharacterCreatorApp.Contracts.Responses.Books;
using CharacterCreatorApp.Contracts.Responses.Characters;
using CharacterCreatorApp.Contracts.Responses.Classes;
using CharacterCreatorApp.Contracts.Responses.Feats;
using CharacterCreatorApp.Contracts.Responses.Spells;

using FluentAssertions;

using static CharacterCreatorApp.Client.UnitTests.Fixtures.TestData;

namespace CharacterCreatorApp.Client.UnitTests.Steps;

public class SpellsStepTests : WizardStepTestBase
{
    private static readonly string Saved = SaveRoute("spells");

    private static readonly List<SpellApiResponse> WizardSpells =
    [
        Spell("fire-bolt-phb", "Fire Bolt", 0),
        Spell("light-phb", "Light", 0, "Evocation"),
        Spell("mage-hand-phb", "Mage Hand", 0, "Conjuration"),
        Spell("magic-missile-phb", "Magic Missile", 1),
        Spell("shield-phb", "Shield", 1, "Abjuration"),
        Spell("sleep-phb", "Sleep", 1, "Enchantment"),
    ];

    private int _movedOn;

    [Fact]
    public void Render_ForACaster_ShowsTheCountsTheServerAllows()
    {
        // Arrange
        ArrangeWizard(Allowance(true, 3, 6, 1, false, [], WizardSpells));

        // Act
        var cut = RenderStep();

        // Assert
        cut.Markup.Should().Contain("Choose 3 cantrips and 6 spells.");
        Counts(cut).Should().Equal("0 of 3 chosen: choose 3 more", "0 of 6 chosen: choose 6 more");
        cut.Markup.Should().NotContain("Prepared Spells");
    }

    [Fact]
    public void ToggleCantrip_AtTheAllowedCount_DisablesTheOthers()
    {
        // Arrange
        ArrangeWizard(Allowance(true, 2, 1, 1, false, [], WizardSpells));
        var cut = RenderStep();

        // Act
        SpellButton(cut, "Fire Bolt").Click();
        SpellButton(cut, "Light").Click();

        // Assert
        SpellButton(cut, "Mage Hand").HasAttribute("disabled").Should().BeTrue();
        SpellButton(cut, "Fire Bolt").HasAttribute("disabled").Should().BeFalse();
        Counts(cut)[0].Should().Be("2 of 2 chosen");
    }

    [Fact]
    public void Next_WithExactlyTheAllowedPicks_SavesThemAndMovesOn()
    {
        // Arrange
        ArrangeWizard(Allowance(true, 1, 2, 1, false, [], WizardSpells));
        Api.Put(DraftPath("spells"));
        var cut = RenderStep();
        SpellButton(cut, "Mage Hand").Click();
        SpellButton(cut, "Shield").Click();
        Button(cut, "Next: Review").HasAttribute("disabled").Should().BeTrue();

        // Act
        SpellButton(cut, "Sleep").Click();
        Button(cut, "Next: Review").Click();

        // Assert
        Api.BodyOf<ChooseSpellsApiRequest>(Saved).SpellIds.Should().Equal("mage-hand-phb", "shield-phb", "sleep-phb");
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Render_ForA2014PreparedCaster_ExplainsTheCountAndDoesNotOfferTheAlwaysPreparedSpells()
    {
        // Arrange: a level 1 life cleric with Wisdom 16 prepares 3 + 1, and its domain spells on top
        var draft = Draft("cleric-phb", "life-domain-phb");
        Api.Get(DraftPath(), draft);
        Api.Get("/api/classes/cleric-phb", Class("cleric-phb", "Cleric"));
        Api.Get("/api/subclasses/life-domain-phb", new SubclassApiResponse("life-domain-phb", "Life Domain", "cleric-phb", "PHB", null, []));
        Api.Get(DraftPath("spell-allowance"), Allowance(true, 3, 4, 1, true, ["bless-phb", "cure-wounds-phb"],
        [
            Spell("guidance-phb", "Guidance", 0), Spell("bless-phb", "Bless", 1), Spell("cure-wounds-phb", "Cure Wounds", 1),
            Spell("guiding-bolt-phb", "Guiding Bolt", 1), Spell("healing-word-phb", "Healing Word", 1),
        ]));
        Api.Get(DraftPath("bonus-spells"), new List<BonusSpellChoiceApiResponse>());

        // Act
        var cut = RenderStep();

        // Assert
        var note = Squash(cut.Find("[role=note]").TextContent);
        note.Should().Contain("Cleric prepares 4 spells from the Cleric spell list");
        note.Should().Contain("Your class's and subclass's spells are always prepared on top of these: Bless, Cure Wounds.");
        RowNames(cut).Should().Equal("Guidance", "Guiding Bolt", "Healing Word");
    }

    [Fact]
    public void Render_ForA2024ClassWithSpellsItAlwaysHasPrepared_NamesThemAndDoesNotOfferThem()
    {
        // Arrange: a level 1 2024 ranger picks two spells and always has Hunter's Mark prepared
        Api.Get(DraftPath(), Draft("ranger-xphb"));
        Api.Get("/api/classes/ranger-xphb", Class("ranger-xphb", "Ranger"));
        Api.Get(DraftPath("spell-allowance"), Allowance(true, 0, 2, 1, false, ["hunters-mark-xphb"],
        [
            Spell("hunters-mark-xphb", "Hunter's Mark", 1), Spell("cure-wounds-xphb", "Cure Wounds", 1), Spell("goodberry-xphb", "Goodberry", 1),
        ]));
        Api.Get(DraftPath("bonus-spells"), new List<BonusSpellChoiceApiResponse>());

        // Act
        var cut = RenderStep();

        // Assert
        Squash(cut.Find("[role=note]").TextContent).Should().Contain("always prepared and don't count against your picks: Hunter's Mark.");
        RowNames(cut).Should().Equal("Cure Wounds", "Goodberry");
    }

    [Fact]
    public void Next_ForARangerWhoPickedHuntersMarkBeforeTheClassGaveIt_SaysWhyAPickIsFreeAndSavesAnother()
    {
        // Arrange - saved with two picks, one of them the class's own by now
        var draft = Draft("ranger-xphb");
        draft.SelectedSpellIds = ["hunters-mark-xphb", "cure-wounds-xphb"];
        Api.Get(DraftPath(), draft);
        Api.Get("/api/classes/ranger-xphb", Class("ranger-xphb", "Ranger"));
        Api.Get(DraftPath("spell-allowance"), Allowance(true, 0, 2, 1, false, ["hunters-mark-xphb"],
        [
            Spell("hunters-mark-xphb", "Hunter's Mark", 1), Spell("cure-wounds-xphb", "Cure Wounds", 1), Spell("goodberry-xphb", "Goodberry", 1),
        ]));
        Api.Get(DraftPath("bonus-spells"), new List<BonusSpellChoiceApiResponse>());
        Api.Put(DraftPath("spells"));
        var cut = RenderStep();
        Counts(cut).Should().Equal("1 of 2 chosen: choose 1 more");
        DroppedNote(cut).Should().Be("Hunter's Mark is always prepared now, so its pick is free again.");
        Button(cut, "Next: Review").HasAttribute("disabled").Should().BeTrue();

        // Act
        SpellButton(cut, "Goodberry").Click();
        Button(cut, "Next: Review").Click();

        // Assert
        Api.BodyOf<ChooseSpellsApiRequest>(Saved).SpellIds.Should().Equal("cure-wounds-xphb", "goodberry-xphb");
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Render_ForAClericWhosePicksTheNewDomainGives_FreesThemAndNamesThem()
    {
        // Arrange - a level-up that took the Life domain keeps the spells picked before it
        var draft = Draft("cleric-phb", "life-domain-phb");
        draft.SelectedSpellIds = ["guidance-phb", "bless-phb", "cure-wounds-phb", "healing-word-phb"];
        Api.Get(DraftPath(), draft);
        Api.Get("/api/classes/cleric-phb", Class("cleric-phb", "Cleric"));
        Api.Get("/api/subclasses/life-domain-phb", new SubclassApiResponse("life-domain-phb", "Life Domain", "cleric-phb", "PHB", null, []));
        Api.Get(DraftPath("spell-allowance"), Allowance(true, 1, 3, 1, true, ["bless-phb", "cure-wounds-phb"],
        [
            Spell("guidance-phb", "Guidance", 0), Spell("bless-phb", "Bless", 1), Spell("cure-wounds-phb", "Cure Wounds", 1),
            Spell("guiding-bolt-phb", "Guiding Bolt", 1), Spell("healing-word-phb", "Healing Word", 1), Spell("sanctuary-phb", "Sanctuary", 1),
        ]));
        Api.Get(DraftPath("bonus-spells"), new List<BonusSpellChoiceApiResponse>());

        // Act
        var cut = RenderStep();

        // Assert
        Counts(cut).Should().Equal("1 of 1 chosen", "1 of 3 chosen: choose 2 more");
        DroppedNote(cut).Should().Be("Bless, Cure Wounds are always prepared now, so their picks are free again.");
    }

    [Fact]
    public void Render_WithAPickTheListNoLongerOffers_FreesItAndSaysSo()
    {
        // Arrange - a spell the lists no longer hold, whose name the step can't know
        var draft = Draft("wizard-phb");
        draft.SelectedSpellIds = ["light-phb", "shield-phb", "retired-phb"];
        ArrangeWizard(Allowance(true, 1, 2, 1, false, [], WizardSpells), draft: draft);

        // Act
        var cut = RenderStep();

        // Assert
        Counts(cut).Should().Equal("1 of 1 chosen", "1 of 2 chosen: choose 1 more");
        DroppedNote(cut).Should().Be("1 spell picked earlier is no longer offered, so its pick is free again.");
    }

    [Fact]
    public void Render_WithEveryPickStillOffered_ShowsNoNote()
    {
        // Arrange
        var draft = Draft("wizard-phb");
        draft.SelectedSpellIds = ["light-phb", "shield-phb"];
        ArrangeWizard(Allowance(true, 1, 1, 1, false, [], WizardSpells), draft: draft);

        // Act
        var cut = RenderStep();

        // Assert
        Counts(cut).Should().Equal("1 of 1 chosen", "1 of 1 chosen");
        cut.FindAll("[role=status]").Should().BeEmpty();
    }

    [Fact]
    public void Next_WithAFeatsPickItsListNoLongerOffers_FreesItAndSavesAnother()
    {
        // Arrange - a fighter's Magic Initiate, whose list came to lose one of its cantrips
        var draft = Draft("wizard-phb");
        draft.FeatSpells = [new FeatSpellPickApiModel { FeatId = "magic-initiate", ClassId = "cleric-phb", SpellIds = ["light-phb", "retired-phb"] }];
        ArrangeWizard(Allowance(false, 0, 0, 0, false, [], []), [MagicInitiate()], draft);
        Api.Put(DraftPath("bonus-spells"));
        var cut = RenderStep();
        Counts(cut).Should().Equal("1 of 2 chosen: choose 1 more");
        DroppedNote(cut).Should().Be("1 spell picked earlier is no longer offered, so its pick is free again.");

        // Act
        SpellButton(cut, "Guidance").Click();
        Button(cut, "Next: Review").Click();

        // Assert
        Api.BodyOf<ChooseBonusSpellsApiRequest>(SaveRoute("bonus-spells")).FeatSpells.Should().ContainSingle()
            .Which.SpellIds.Should().Equal("light-phb", "guidance-phb");
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Render_WithANewFeatAfterOneWhoseSpellsArePicked_ShowsThosePicksAndAsksForTheNewOnes()
    {
        // Arrange - a level-up's second Magic Initiate, after the background's
        var draft = Draft("wizard-phb");
        draft.FeatSpells = [new FeatSpellPickApiModel { FeatId = "magic-initiate", ClassId = "cleric-phb", SpellIds = ["light-phb", "guidance-phb"] }];
        ArrangeWizard(Allowance(false, 0, 0, 0, false, [], []), [MagicInitiate(), MagicInitiate()], draft);

        // Act
        var cut = RenderStep();

        // Assert
        Counts(cut).Should().Equal("2 of 2 chosen", "0 of 2 chosen: choose 2 more");
        Button(cut, "Next: Review").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void Next_ForANonCaster_SaysSoAndMovesOnWithoutSavingSpells()
    {
        // Arrange
        Api.Get(DraftPath(), Draft("fighter-phb"));
        Api.Get("/api/classes/fighter-phb", Class("fighter-phb", "Fighter"));
        Api.Get(DraftPath("spell-allowance"), Allowance(false, 0, 0, 0, false, [], []));
        Api.Get(DraftPath("bonus-spells"), new List<BonusSpellChoiceApiResponse>());
        var cut = RenderStep();
        cut.Markup.Should().Contain("No Spells Available");

        // Act
        Button(cut, "Next: Review").Click();

        // Assert
        Api.Requests.Should().NotContain(Saved);
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Next_WhenTheServerRefusesTheSpells_ShowsItsMessageAndStays()
    {
        // Arrange
        ArrangeWizard(Allowance(true, 1, 1, 1, false, [], WizardSpells));
        Api.RefusePut(DraftPath("spells"), "Shield is not on the Wizard spell list");
        var cut = RenderStep();
        SpellButton(cut, "Light").Click();
        SpellButton(cut, "Shield").Click();

        // Act
        Button(cut, "Next: Review").Click();

        // Assert
        cut.Find("[role=alert] p").TextContent.Should().Be("Failed to save spells: Shield is not on the Wizard spell list");
        _movedOn.Should().Be(0);
    }

    [Fact]
    public void ToggleSpell_WithPicksStillOpen_ShowsAnAmberCountOfWhatIsLeft()
    {
        // Arrange
        ArrangeWizard(Allowance(true, 2, 1, 1, false, [], WizardSpells));
        var cut = RenderStep();

        // Act
        SpellButton(cut, "Fire Bolt").Click();

        // Assert
        var incomplete = CountBox(cut, 0);
        incomplete.ClassList.Should().Contain("border-amber");
        Squash(incomplete.TextContent).Should().Be("1 of 2 chosen: choose 1 more");
        incomplete.QuerySelector("svg").Should().BeNull("only a complete count shows a check");
    }

    [Fact]
    public void ToggleSpell_UntilTheSectionIsFull_ShowsAGreenCountWithACheck()
    {
        // Arrange
        ArrangeWizard(Allowance(true, 2, 1, 1, false, [], WizardSpells));
        var cut = RenderStep();
        SpellButton(cut, "Fire Bolt").Click();

        // Act
        SpellButton(cut, "Light").Click();

        // Assert
        var complete = CountBox(cut, 0);
        complete.ClassList.Should().Contain("border-green");
        Squash(complete.TextContent).Should().Be("2 of 2 chosen");
        complete.QuerySelector("svg").Should().NotBeNull("a complete count shows its check");
    }

    [Fact]
    public void Render_ForACaster_ShowsTheSpellbookWithThePicksAndTheSlotsStillOpen()
    {
        // Arrange
        ArrangeWizard(Allowance(true, 2, 2, 1, false, [], WizardSpells));
        var cut = RenderStep();

        // Act
        SpellButton(cut, "Light").Click();
        SpellButton(cut, "Shield").Click();
        SpellButton(cut, "Sleep").Click();

        // Assert
        var sections = cut.FindAll("[data-testid=spellbook] [data-testid=spellbook-section]");
        sections.Select(s => s.QuerySelector("h4")!.TextContent.Trim()).Should().Equal("Cantrips", "Spells");
        sections[0].QuerySelectorAll("li").Select(li => li.TextContent.Trim()).Should().Equal("Light", "Not chosen yet");
        sections[1].QuerySelectorAll("li").Select(li => li.TextContent.Trim()).Should().Equal("Shield", "Sleep");
    }

    [Fact]
    public void Filter_ByASchool_ShowsOnlyThatSchoolsRows()
    {
        // Arrange
        ArrangeWizard(Allowance(true, 1, 1, 1, false, [], WizardSpells));
        var cut = RenderStep();

        // Act
        cut.FindAll("button.chip").Single(b => b.TextContent.Trim() == "Abjuration").Click();

        // Assert
        RowNames(cut).Should().Equal("Shield");
        cut.FindAll("button.chip").Single(b => b.TextContent.Trim() == "Abjuration").GetAttribute("aria-pressed").Should().Be("true");
    }

    [Fact]
    public void Next_ForARaceCantripCastWithAnAbilityToPick_WaitsForTheAbilityAndSavesIt()
    {
        // Arrange - a 2024 high elf's wizard cantrip, cast with Intelligence, Wisdom or Charisma
        ArrangeWizard(Allowance(true, 1, 1, 1, false, [], WizardSpells), [HighElfCantrip()]);
        Api.Put(DraftPath("spells"));
        Api.Put(DraftPath("bonus-spells"));
        var cut = RenderStep();
        SpellButton(cut, "Light").Click();
        SpellButton(cut, "Shield").Click();
        SpellButton(cut, "Ray of Frost").Click();
        Button(cut, "Next: Review").HasAttribute("disabled").Should().BeTrue();

        // Act
        cut.Find("select[aria-label='Spellcasting ability']").Change("WIS");
        Button(cut, "Next: Review").Click();

        // Assert
        var saved = Api.BodyOf<ChooseBonusSpellsApiRequest>(SaveRoute("bonus-spells"));
        saved.RaceSpellIds.Should().Equal("ray-of-frost-phb");
        saved.RaceSpellAbilityId.Should().Be("WIS");
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Render_ForARaceCantripWithItsAbilityPicked_ShowsThePick()
    {
        // Arrange - coming back to the step, or editing a saved character
        var draft = Draft("wizard-phb");
        draft.RaceSpellIds = ["ray-of-frost-phb"];
        draft.RaceSpellAbilityId = "CHA";
        ArrangeWizard(Allowance(true, 1, 1, 1, false, [], WizardSpells), [HighElfCantrip()], draft);

        // Act
        var cut = RenderStep();

        // Assert
        cut.Find("select[aria-label='Spellcasting ability']").GetAttribute("value").Should().Be("CHA");
    }

    [Fact]
    public void Next_ForANonCasterWhoseRaceOnlyAsksForItsSpellsAbility_WaitsForTheAbilityAndSavesIt()
    {
        // Arrange - a 2024 tiefling without class spells: the legacy's are fixed, their ability is a pick
        ArrangeWizard(Allowance(false, 0, 0, 0, false, [], []), [InfernalLegacyAbility()]);
        Api.Put(DraftPath("bonus-spells"));
        var cut = RenderStep();
        Counts(cut).Should().Equal("0 of 1 chosen: choose 1 more");
        cut.FindAll("[data-testid=spellbook]").Should().BeEmpty("there is no spell to list in it");
        cut.Markup.Should().NotContain("Choose a spell list");
        Button(cut, "Next: Review").HasAttribute("disabled").Should().BeTrue();

        // Act
        cut.Find("select[aria-label='Spellcasting ability']").Change("CHA");
        Counts(cut).Should().Equal("1 of 1 chosen");
        Button(cut, "Next: Review").Click();

        // Assert
        var saved = Api.BodyOf<ChooseBonusSpellsApiRequest>(SaveRoute("bonus-spells"));
        saved.RaceSpellIds.Should().BeEmpty();
        saved.RaceSpellAbilityId.Should().Be("CHA");
        saved.FeatSpells.Should().BeEmpty();
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Render_ForARaceThatOnlyAsksForItsSpellsAbility_ShowsThePickTheDraftHolds()
    {
        // Arrange
        var draft = Draft("wizard-phb");
        draft.RaceSpellAbilityId = "WIS";
        ArrangeWizard(Allowance(false, 0, 0, 0, false, [], []), [InfernalLegacyAbility()], draft);

        // Act
        var cut = RenderStep();

        // Assert
        cut.Find("select[aria-label='Spellcasting ability']").GetAttribute("value").Should().Be("WIS");
        Button(cut, "Next: Review").HasAttribute("disabled").Should().BeFalse();
    }

    // An allowance with nothing in the unticked books, as most tests here need
    private static SpellAllowanceApiResponse Allowance(
        bool castsSpells, int cantrips, int spells, int maxSpellLevel, bool spellsFollowScores, List<string> alwaysPrepared, List<SpellApiResponse> spellList) =>
        new(castsSpells, cantrips, spells, maxSpellLevel, spellsFollowScores, alwaysPrepared, spellList, new HiddenOptionsApiResponse(0, []));

    private static BonusSpellChoiceApiResponse HighElfCantrip() => new(
        null, "High Elf", 1, 0, [new BonusSpellListApiResponse("wizard-phb", "Wizard", [Spell("ray-of-frost-phb", "Ray of Frost", 0)])], ["INT", "WIS", "CHA"]);

    // The cleric's list only, with two cantrips to pick
    private static BonusSpellChoiceApiResponse MagicInitiate() => new(
        "magic-initiate", "Magic Initiate", 2, 0,
        [new BonusSpellListApiResponse("cleric-phb", "Cleric", [Spell("guidance-phb", "Guidance", 0), Spell("light-phb", "Light", 0), Spell("thaumaturgy-phb", "Thaumaturgy", 0)])], []);

    private static BonusSpellChoiceApiResponse InfernalLegacyAbility() => new(null, "Infernal Legacy", 0, 0, [], ["INT", "WIS", "CHA"]);

    private static CharacterDraftDetailsApiResponse Draft(string classId, string? subclassId = null) => new()
    {
        Id = DraftId,
        Level = 1,
        Edition = "2014",
        AllowedSources = ["PHB"],
        ClassId = classId,
        SubclassId = subclassId,
    };

    private static string Squash(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // The note that says which saved picks were taken back
    private static string DroppedNote(IRenderedComponent<SpellsStep> cut) => Squash(cut.Find("[role=status]").TextContent);

    private static List<string> Counts(IRenderedComponent<SpellsStep> cut) =>
        cut.FindAll("[data-testid=choice-count]").Select(c => Squash(c.TextContent)).ToList();

    private static IElement CountBox(IRenderedComponent<SpellsStep> cut, int index) =>
        cut.FindAll("[data-testid=choice-count]")[index];

    private static List<string> RowNames(IRenderedComponent<SpellsStep> cut) =>
        cut.FindAll("[data-testid=choice-row] span.font-semibold").Select(s => s.TextContent.Trim()).ToList();
    private static IElement SpellButton(IRenderedComponent<SpellsStep> cut, string name) =>
        cut.FindAll("[data-testid=choice-row]").Single(b => b.QuerySelector("span.font-semibold")?.TextContent.Trim() == name);

    private void ArrangeWizard(
        SpellAllowanceApiResponse allowance, List<BonusSpellChoiceApiResponse>? bonusChoices = null, CharacterDraftDetailsApiResponse? draft = null)
    {
        Api.Get(DraftPath(), draft ?? Draft("wizard-phb"));
        Api.Get("/api/classes/wizard-phb", Class("wizard-phb", "Wizard"));
        Api.Get(DraftPath("spell-allowance"), allowance);
        Api.Get(DraftPath("bonus-spells"), bonusChoices ?? []);
    }

    private IRenderedComponent<SpellsStep> RenderStep()
    {
        var cut = Render<SpellsStep>(parameters => parameters
            .Add(p => p.DraftId, DraftId)
            .Add(p => p.Step, 9)
            .Add(p => p.OnNext, () => _movedOn++));

        cut.WaitForAssertion(() => cut.Markup.Should().NotContain("Loading spell options..."));
        return cut;
    }
}
