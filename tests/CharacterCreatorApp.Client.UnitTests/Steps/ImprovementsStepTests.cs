using AngleSharp.Dom;

using Bunit;

using CharacterCreatorApp.Client.Pages.CharacterCreation.Components.Improvements;
using CharacterCreatorApp.Client.UnitTests.Fixtures;
using CharacterCreatorApp.Contracts.Requests.CharacterDrafts;
using CharacterCreatorApp.Contracts.Responses.Backgrounds;
using CharacterCreatorApp.Contracts.Responses.Characters;
using CharacterCreatorApp.Contracts.Responses.Classes;
using CharacterCreatorApp.Contracts.Responses.Feats;
using CharacterCreatorApp.Contracts.Responses.Proficiencies;
using CharacterCreatorApp.Contracts.Responses.Races;

using FluentAssertions;

using static CharacterCreatorApp.Client.UnitTests.Fixtures.TestData;

namespace CharacterCreatorApp.Client.UnitTests.Steps;

public class ImprovementsStepTests : WizardStepTestBase
{
    private static readonly string ImprovementsRoute = SaveRoute("ability-score-improvements");
    private static readonly string StylesRoute = SaveRoute("fighting-styles");
    private static readonly string ExpertiseRoute = SaveRoute("expertise");

    private static readonly ClassApiResponse Fighter = Class("fighter-phb", "Fighter", 4, 6, 8, 12, 14, 16, 19);
    private static readonly FeatApiResponse Alert = Feat("alert-phb", "Alert");
    private static readonly FeatApiResponse Athlete = Feat("athlete-phb", "Athlete", increase: new(["STR", "DEX"], 1, 20));
    private static readonly FeatApiResponse Skilled = Feat("skilled-phb", "Skilled", choice: new(FeatChoiceApiResponse.Skills, 2, ["arcana", "history", "stealth"]));
    private static readonly FeatApiResponse Archery = Feat("archery-xphb", "Archery", category: "FS");
    private static readonly FeatApiResponse Defense = Feat("defense-xphb", "Defense", category: "FS");

    private static readonly List<ProficiencyApiResponse> Skills =
        [Skill("arcana", "Arcana"), Skill("history", "History"), Skill("stealth", "Stealth")];

    private int _movedOn;

    [Fact]
    public void Render_ForALevel6Fighter_OffersOneImprovementPerAsiLevelReached()
    {
        // Arrange
        ArrangeLoad(Draft(level: 6), [Alert]);

        // Act
        var cut = RenderStep();

        // Assert
        cut.FindAll("[data-testid=improvement] > h2").Select(h => h.TextContent.Trim()).Should().Equal("Improvement #1", "Improvement #2");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void Increase_WithTwoPointsSpent_DisablesEveryIncrease()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert]);
        var cut = RenderStep();

        // Act
        PlusOf(cut, "Strength").Click();
        PlusOf(cut, "Dexterity").Click();

        // Assert
        cut.Markup.Should().Contain("0 point(s) remaining");
        cut.FindAll("button").Where(b => b.TextContent.Trim() == "+").Should().OnlyContain(b => b.HasAttribute("disabled"));
    }

    [Fact]
    public void Increase_TwiceInOneAbility_StopsAtTwo()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert]);
        var cut = RenderStep();

        // Act
        PlusOf(cut, "Strength").Click();
        PlusOf(cut, "Strength").Click();

        // Assert
        PlusOf(cut, "Strength").HasAttribute("disabled").Should().BeTrue();
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Next_WithTwoPointsInAnAbility_SavesTheImprovementAndMovesOn()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert]);
        Api.Put(DraftPath("ability-score-improvements"));
        var cut = RenderStep();
        PlusOf(cut, "Strength").Click();
        PlusOf(cut, "Strength").Click();

        // Act
        Button(cut, "Next: Spells").Click();

        // Assert
        var sent = Api.BodyOf<SetAbilityScoreImprovementsApiRequest>(ImprovementsRoute);
        sent.Improvements.Should().ContainSingle().Which.Should().Equal(new Dictionary<string, int> { ["STR"] = 2 });
        sent.FeatIds.Should().BeEmpty();
        sent.FeatAbilityIncreases.Should().BeEmpty();
        sent.FeatProficiencyPicks.Should().BeEmpty();
        Api.Requests.Should().NotContain(StylesRoute);
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Next_InALevelUpToANewImprovement_KeepsTheEarlierOneAndSendsBoth()
    {
        // Arrange - a fighter levelled up to 6 took Strength at 4; the slot for 6 is new
        var draft = Draft(level: 6);
        draft.AbilityScoreImprovements = [new Dictionary<string, int> { ["STR"] = 2 }];
        ArrangeLoad(draft, [Alert]);
        Api.Put(DraftPath("ability-score-improvements"));
        var cut = RenderStep();
        var secondSlotDexterity = cut.FindAll("p").Where(p => p.TextContent.Trim() == "Dexterity").ElementAt(1).ParentElement!
            .QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "+");

        // Act
        secondSlotDexterity.Click();
        cut.FindAll("p").Where(p => p.TextContent.Trim() == "Dexterity").ElementAt(1).ParentElement!
            .QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "+").Click();
        Button(cut, "Next: Spells").Click();

        // Assert
        var sent = Api.BodyOf<SetAbilityScoreImprovementsApiRequest>(ImprovementsRoute);
        sent.Improvements.Should().HaveCount(2);
        sent.Improvements[0].Should().Equal(new Dictionary<string, int> { ["STR"] = 2 });
        sent.Improvements[1].Should().Equal(new Dictionary<string, int> { ["DEX"] = 2 });
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Next_WithTheSlotTakingAFeat_SendsTheFeatInsteadOfAnImprovement()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert, Athlete]);
        Api.Put(DraftPath("ability-score-improvements"));
        var cut = RenderStep();
        ModeButton(cut, "Feat").Click();
        Button(cut, "Alert").Click();

        // Act
        Button(cut, "Next: Spells").Click();

        // Assert
        var sent = Api.BodyOf<SetAbilityScoreImprovementsApiRequest>(ImprovementsRoute);
        sent.Improvements.Should().BeEmpty();
        sent.FeatIds.Should().Equal("alert-phb");
        sent.FeatAbilityIncreases.Should().ContainSingle().Which.Should().BeEmpty();
    }

    [Fact]
    public void Next_WithAthlete_WaitsForTheAbilityItRaisesAndSendsIt()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert, Athlete]);
        Api.Put(DraftPath("ability-score-improvements"));
        var cut = RenderStep();
        ModeButton(cut, "Feat").Click();
        Button(cut, "Athlete").Click();
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();

        // Act
        cut.Find("select").Change("DEX");
        Button(cut, "Next: Spells").Click();

        // Assert
        var sent = Api.BodyOf<SetAbilityScoreImprovementsApiRequest>(ImprovementsRoute);
        sent.FeatIds.Should().Equal("athlete-phb");
        sent.FeatAbilityIncreases.Should().ContainSingle().Which.Should().Equal(new Dictionary<string, int> { ["DEX"] = 1 });
    }

    [Fact]
    public void Next_WithSkilled_WaitsForEverySkillAndSendsThePicks()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert, Skilled]);
        Api.Put(DraftPath("ability-score-improvements"));
        var cut = RenderStep();
        ModeButton(cut, "Feat").Click();
        Button(cut, "Skilled").Click();

        // Act
        cut.FindAll("select")[0].Change("stealth");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();
        cut.FindAll("select")[1].Change("arcana");
        Button(cut, "Next: Spells").Click();

        // Assert
        var sent = Api.BodyOf<SetAbilityScoreImprovementsApiRequest>(ImprovementsRoute);
        sent.FeatIds.Should().Equal("skilled-phb");
        sent.FeatProficiencyPicks.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new FeatProficiencyPickApiModel { FeatId = "skilled-phb", ProficiencyIds = ["stealth", "arcana"] });
    }

    [Fact]
    public void Render_WithASkillPickedInOneSelect_LeavesItOutOfTheOthers()
    {
        // Arrange
        ArrangeLoad(Draft(), [Skilled]);
        var cut = RenderStep();
        ModeButton(cut, "Feat").Click();
        Button(cut, "Skilled").Click();

        // Act
        cut.FindAll("select")[0].Change("history");

        // Assert
        OptionValues(cut.FindAll("select")[1]).Should().Equal("arcana", "stealth");
    }

    [Fact]
    public void Next_ForAVariantHuman_SendsTheRaceFeatWithNoImprovementToChoose()
    {
        // Arrange
        var human = Race("human-phb", "Human", subraces: Subrace("human-variant-phb", "Variant Human", "human-phb", featChoiceCount: 1));
        ArrangeLoad(Draft(level: 1, raceId: "human-phb", subraceId: "human-variant-phb"), [Alert], races: [human], bonusFeats: 1);
        Api.Put(DraftPath("ability-score-improvements"));
        var cut = RenderStep();
        cut.FindAll("[data-testid=improvement] > h2").Select(h => h.TextContent.Trim()).Should().Equal("Variant Human Feat");
        Buttons(cut, "Ability Scores").Should().BeEmpty();

        // Act
        Button(cut, "Alert").Click();
        Button(cut, "Next: Spells").Click();

        // Assert
        var sent = Api.BodyOf<SetAbilityScoreImprovementsApiRequest>(ImprovementsRoute);
        sent.Improvements.Should().BeEmpty();
        sent.FeatIds.Should().Equal("alert-phb");
    }

    [Fact]
    public void Next_WhileTheStepIsStillLoading_IsDisabled()
    {
        // Arrange - a click before the styles had loaded once saved a fighter's edit with none
        ArrangeLoad(Draft(level: 1), [Alert], stylesOwed: 1, styles: [Archery, Defense]);
        var styles = Api.Hold(DraftPath("fighting-styles"));

        // Act
        var cut = Render<ImprovementsStep>(parameters => parameters
            .Add(p => p.DraftId, DraftId)
            .Add(p => p.Step, 8)
            .Add(p => p.OnNext, () => _movedOn++));

        // Assert
        cut.WaitForAssertion(() => Api.Requests.Should().Contain($"GET {DraftPath("fighting-styles")}"));
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();
        styles.SetResult();
    }

    [Fact]
    public void Next_ForAFighterOwedAStyle_WaitsForItThenSavesTheImprovementsBeforeTheStyle()
    {
        // Arrange
        ArrangeLoad(Draft(level: 1), [Alert], stylesOwed: 1, styles: [Archery, Defense]);
        Api.Put(DraftPath("ability-score-improvements"));
        Api.Put(DraftPath("fighting-styles"));
        var cut = RenderStep();
        cut.FindAll("h2.room-title").Select(h => h.TextContent.Trim()).Should().Equal("Fighting Style");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();

        // Act
        cut.Find("select").Change("defense-xphb");
        Button(cut, "Next: Spells").Click();

        // Assert
        Api.Requests.TakeLast(2).Should().Equal(ImprovementsRoute, StylesRoute);
        Api.BodyOf<ChooseFightingStylesApiRequest>(StylesRoute).FeatIds.Should().Equal("defense-xphb");
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Render_WithAStyleTakenAsTheImprovementsFeat_LeavesItOutOfTheStyles()
    {
        // Arrange: a 2024 fighter may take another Fighting Style as a feat
        ArrangeLoad(Draft(level: 4), [Archery, Defense], stylesOwed: 1, styles: [Archery, Defense]);
        var cut = RenderStep();

        // Act
        ModeButton(cut, "Feat").Click();
        Button(cut, "Archery").Click();

        // Assert
        OptionValues(cut.Find("select")).Should().Equal("defense-xphb");
    }

    [Fact]
    public void Render_WithAFeatTheApiSaysAnImprovementCannotBuy_LeavesItOutWhateverItIsCalled()
    {
        // Arrange: the API flags one feat of this name; the other of the same name it leaves alone
        var flagged = TestData.Feat("improvement-xphb", "Ability Score Improvement", canBeTakenForImprovement: false);
        var unflagged = TestData.Feat("improvement-phb", "Ability Score Improvement");
        ArrangeLoad(Draft(level: 4), [flagged, unflagged, Archery]);
        var cut = RenderStep();

        // Act
        ModeButton(cut, "Feat").Click();

        // Assert: told apart by the API's flag, not by the name
        Buttons(cut, "Ability Score Improvement").Should().HaveCount(1);
        Buttons(cut, "Archery").Should().HaveCount(1);
    }

    [Fact]
    public void Render_ForAFeatAskingForSkills_LeavesOutTheOnesTheSubclassGives()
    {
        // Arrange - a background that gives History and Skilled, and a subclass that gives Arcana
        var background = Background("scholar-xphb", "Scholar", new("skilled-phb", "Skilled", true), new BackgroundProficiencyApiResponse("history", "History", "skill"));
        ArrangeLoad(Draft(level: 4, backgroundId: "scholar-xphb"), [Alert, Skilled], background: background, subclassGives: ["arcana"]);

        // Act
        var cut = RenderStep();

        // Assert
        OptionValues(cut.FindAll("select")[0]).Should().Equal("stealth");
    }

    [Fact]
    public void Render_ForABackgroundFeatAskingForSkills_OffersOnlySkillsTheCharacterLacksAndSendsThemFirst()
    {
        // Arrange: a background that gives History and Skilled
        var background = Background("scholar-xphb", "Scholar", new("skilled-phb", "Skilled", true), new BackgroundProficiencyApiResponse("history", "History", "skill"));
        ArrangeLoad(Draft(level: 4, backgroundId: "scholar-xphb"), [Alert, Skilled], background: background);
        Api.Put(DraftPath("ability-score-improvements"));
        var cut = RenderStep();
        cut.Markup.Should().Contain("Background Feat: Skilled");
        OptionValues(cut.FindAll("select")[0]).Should().Equal("arcana", "stealth");

        // Act
        cut.FindAll("select")[0].Change("arcana");
        cut.FindAll("select")[1].Change("stealth");
        PlusOf(cut, "Constitution").Click();
        PlusOf(cut, "Constitution").Click();
        Button(cut, "Next: Spells").Click();

        // Assert
        var sent = Api.BodyOf<SetAbilityScoreImprovementsApiRequest>(ImprovementsRoute);
        sent.Improvements.Should().ContainSingle().Which.Should().Equal(new Dictionary<string, int> { ["CON"] = 2 });
        sent.FeatProficiencyPicks.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new FeatProficiencyPickApiModel { FeatId = "skilled-phb", ProficiencyIds = ["arcana", "stealth"] });
    }

    [Fact]
    public void Next_WhenTheServerRefusesTheImprovements_ShowsItsMessageAndSavesNoStyle()
    {
        // Arrange
        ArrangeLoad(Draft(level: 4), [Alert], stylesOwed: 1, styles: [Archery, Defense]);
        Api.RefusePut(DraftPath("ability-score-improvements"), "You don't meet the feat's prerequisites");
        var cut = RenderStep();
        cut.Find("select").Change("archery-xphb");
        PlusOf(cut, "Wisdom").Click();
        PlusOf(cut, "Wisdom").Click();

        // Act
        Button(cut, "Next: Spells").Click();

        // Assert
        cut.Find("[role=alert] p").TextContent.Should().Be("Failed to save improvements: You don't meet the feat's prerequisites");
        Api.Requests.Should().NotContain(StylesRoute);
        _movedOn.Should().Be(0);
    }

    [Fact]
    public void Render_WithAFeatTheCharacterCannotTake_MutesItSaysWhatItNeedsAndKeepsItFromBeingPicked()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert, Athlete], eligibility: [new("athlete-phb", "Strength 13", "Strength 13", false)]);
        var cut = RenderStep();

        // Act
        ModeButton(cut, "Feat").Click();

        // Assert - listed, not hidden, and not picked
        var athlete = Button(cut, "Athlete");
        athlete.HasAttribute("disabled").Should().BeTrue();
        athlete.QuerySelector("[data-testid=feat-needs]")!.TextContent.Should().Be("Needs: Strength 13");
        athlete.GetAttribute("aria-pressed").Should().Be("false");
        Button(cut, "Alert").HasAttribute("disabled").Should().BeFalse();
        Button(cut, "Alert").QuerySelector("[data-testid=feat-needs]").Should().BeNull();
    }

    [Fact]
    public void Render_WithAPrerequisiteTheAppCannotCheck_SaysToCheckWithTheDm()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert], eligibility: [new("alert-phb", null, null, true)]);
        var cut = RenderStep();

        // Act
        ModeButton(cut, "Feat").Click();

        // Assert
        var alert = Button(cut, "Alert");
        alert.HasAttribute("disabled").Should().BeFalse();
        alert.QuerySelector("[data-testid=feat-check-dm]")!.TextContent.Should().Be("Check with your DM");
    }

    [Fact]
    public void Increase_ThatMeetsAFeatsMinimum_AsksAgainAndLetsTheFeatBePicked()
    {
        // Arrange - a level 6 fighter: Strength from the first improvement opens Athlete to the second
        ArrangeLoad(Draft(level: 6), [Athlete], eligibility: [new("athlete-phb", "Strength 13", "Strength 13", false)]);
        Api.Get($"{DraftPath("feat-eligibility")}?increase=STR", new List<FeatEligibilityApiResponse> { new("athlete-phb", null, "Strength 13", false) });
        var cut = RenderStep();
        cut.FindAll("button").Where(b => b.TextContent.Trim() == "Feat").ElementAt(1).Click();
        Button(cut, "Athlete").HasAttribute("disabled").Should().BeTrue();

        // Act
        PlusOf(cut, "Strength").Click();

        // Assert
        Api.Requests[^1].Should().Be($"GET {DraftPath("feat-eligibility")}?increase=STR");
        Button(cut, "Athlete").HasAttribute("disabled").Should().BeFalse();
        Button(cut, "Athlete").QuerySelector("[data-testid=feat-needs]").Should().BeNull();
    }

    [Fact]
    public void Render_WithASavedFeatTheCharacterNoLongerMeets_KeepsItPickedSaysWhatItNeedsAndBlocksNext()
    {
        // Arrange - Alert was saved, then a score was lowered
        var draft = Draft();
        draft.SelectedFeatIds = ["alert-phb"];
        ArrangeLoad(draft, [Alert], eligibility: [new("alert-phb", "Dexterity 13", "Dexterity 13", false)]);

        // Act
        var cut = RenderStep();

        // Assert - it can still be clicked, to unpick it
        var alert = Button(cut, "Alert");
        alert.GetAttribute("aria-pressed").Should().Be("true");
        alert.HasAttribute("disabled").Should().BeFalse();
        alert.QuerySelector("[data-testid=feat-needs]")!.TextContent.Should().Be("Needs: Dexterity 13");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void Render_ForTheRacesFeat_ReadsWhatItNeedsWithoutTheImprovements()
    {
        // Arrange - Athlete could be an improvement's feat, but the variant human takes its own at level 1
        var human = Race("human-phb", "Human", subraces: Subrace("human-variant-phb", "Variant Human", "human-phb", featChoiceCount: 1));
        ArrangeLoad(
            Draft(level: 1, raceId: "human-phb", subraceId: "human-variant-phb"),
            [Athlete],
            races: [human],
            bonusFeats: 1,
            eligibility: [new("athlete-phb", null, "Strength 13", false)]);

        // Act
        var cut = RenderStep();

        // Assert
        Button(cut, "Athlete").HasAttribute("disabled").Should().BeTrue();
        Button(cut, "Athlete").QuerySelector("[data-testid=feat-needs]")!.TextContent.Should().Be("Needs: Strength 13");
    }

    [Fact]
    public void Next_ForALevel1Rogue_WaitsForBothPicksThenSavesThemAfterTheImprovements()
    {
        // Arrange
        ArrangeLoad(Draft(level: 1), [Alert], expertise: [RogueExpertise(2)]);
        Api.Put(DraftPath("ability-score-improvements"));
        Api.Put(DraftPath("expertise"));
        var cut = RenderStep();
        cut.FindAll("h2.room-title").Select(h => h.TextContent.Trim()).Should().Equal("Expertise");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();

        // Act
        cut.FindAll("select")[0].Change("stealth");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();
        cut.FindAll("select")[1].Change("history");
        Button(cut, "Next: Spells").Click();

        // Assert
        Api.Requests.TakeLast(2).Should().Equal(ImprovementsRoute, ExpertiseRoute);
        Api.BodyOf<ChooseExpertiseApiRequest>(ExpertiseRoute).Picks.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new ExpertisePickApiModel { SourceId = "rogue", ProficiencyIds = ["stealth", "history"] });
        _movedOn.Should().Be(1);
    }

    [Fact]
    public void Render_WithASkillPickedForExpertise_LeavesItOutOfEveryOtherSelect()
    {
        // Arrange - the class's two and Skill Expert's one
        ArrangeLoad(Draft(level: 1), [Alert], expertise: [RogueExpertise(2), new("skill-expert-tce", "Skill Expert", 1, Skills)]);
        var cut = RenderStep();

        // Act
        cut.FindAll("select")[0].Change("stealth");

        // Assert
        OptionValues(cut.FindAll("select")[0]).Should().Equal("arcana", "history", "stealth");
        OptionValues(cut.FindAll("select")[1]).Should().Equal("arcana", "history");
        OptionValues(cut.FindAll("select")[2]).Should().Equal("arcana", "history");
    }

    [Fact]
    public void Render_ALevelUpWithMoreExpertise_KeepsTheEarlierPicksAndWaitsForTheNewOnes()
    {
        // Arrange - a rogue reaching 6 picks two more beside its two from level 1
        var draft = Draft(level: 1);
        draft.ExpertisePicks = [new ExpertisePickApiModel { SourceId = "rogue", ProficiencyIds = ["stealth", "arcana"] }];
        ArrangeLoad(draft, [Alert], expertise: [RogueExpertise(3)]);

        // Act
        var cut = RenderStep();

        // Assert
        cut.FindAll("select").Select(s => s.GetAttribute("value") ?? string.Empty).Should().Equal("stealth", "arcana", string.Empty);
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void Render_WithASavedPickTheCharacterIsNoLongerProficientIn_AsksForItAgain()
    {
        // Arrange - an edit took Religion back in an earlier step, so the API no longer offers it
        var draft = Draft(level: 1);
        draft.ExpertisePicks = [new ExpertisePickApiModel { SourceId = "rogue", ProficiencyIds = ["religion", "arcana"] }];
        ArrangeLoad(draft, [Alert], expertise: [RogueExpertise(2)]);

        // Act
        var cut = RenderStep();

        // Assert
        cut.FindAll("select").Select(s => s.GetAttribute("value") ?? string.Empty).Should().Equal("arcana", string.Empty);
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void PickFeat_ThatGivesExpertise_AsksAgainWithItAndKeepsTheClassesPicks()
    {
        // Arrange
        var prodigy = Feat("prodigy", "Prodigy");
        ArrangeLoad(Draft(), [prodigy], expertise: [RogueExpertise(2)]);
        Api.Get($"{DraftPath("expertise-choices")}?feat=prodigy", new List<ExpertiseChoiceApiResponse> { RogueExpertise(2), new("prodigy", "Prodigy", 1, Skills) });
        var cut = RenderStep();
        cut.FindAll("select")[0].Change("stealth");
        cut.FindAll("select")[1].Change("arcana");

        // Act
        ModeButton(cut, "Feat").Click();
        Button(cut, "Prodigy").Click();

        // Assert
        cut.WaitForAssertion(() => cut.FindAll("[data-testid=expertise] legend").Select(l => l.TextContent.Trim()).Should().Equal("Rogue: pick 2", "Prodigy: pick 1"));
        cut.FindAll("[data-testid=expertise] select").Select(s => s.GetAttribute("value") ?? string.Empty).Should().Equal("stealth", "arcana", string.Empty);
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();

        // Act - taking the feat back takes its pick with it
        ModeButton(cut, "Ability Scores").Click();

        // Assert
        cut.WaitForAssertion(() => cut.FindAll("[data-testid=expertise]").Should().ContainSingle());
    }

    [Fact]
    public void PickProficiency_ForAFeat_AsksAgainWithTheSkillItGives()
    {
        // Arrange
        ArrangeLoad(Draft(), [Skilled], expertise: [RogueExpertise(1)]);
        var cut = RenderStep();
        ModeButton(cut, "Feat").Click();
        Button(cut, "Skilled").Click();

        // Act
        cut.FindAll("select")[0].Change("stealth");

        // Assert
        Api.Requests[^1].Should().Be($"GET {DraftPath("expertise-choices")}?feat=skilled-phb&proficiency=stealth");
    }

    [Fact]
    public void Next_WhileTheExpertiseOfAFeatIsStillChecked_IsDisabled()
    {
        // Arrange - the answer may ask for one more pick
        ArrangeLoad(Draft(), [Alert]);
        Api.Get($"{DraftPath("expertise-choices")}?feat=alert-phb", new List<ExpertiseChoiceApiResponse>());
        var answer = Api.Hold($"{DraftPath("expertise-choices")}?feat=alert-phb");
        var cut = RenderStep();
        ModeButton(cut, "Feat").Click();

        // Act
        Button(cut, "Alert").Click();

        // Assert
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();
        answer.SetResult();
        cut.WaitForAssertion(() => Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeFalse());
    }

    [Fact]
    public void Next_AfterTheExpertiseCheckOfAFeatFailed_IsDisabledUntilOneSucceeds()
    {
        // Arrange - Prodigy gives a pick the step could not learn of
        ArrangeLoad(Draft(), [Feat("prodigy", "Prodigy")]);
        Api.Unreachable("GET", $"{DraftPath("expertise-choices")}?feat=prodigy");
        var cut = RenderStep();
        ModeButton(cut, "Feat").Click();

        // Act
        Button(cut, "Prodigy").Click();

        // Assert
        cut.WaitForAssertion(() => cut.Find("[role=alert]").TextContent.Should().Contain("Failed to check the expertise you can pick"));
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();

        // Act - the API is back when the player picks the feat again
        Api.Get($"{DraftPath("expertise-choices")}?feat=prodigy", new List<ExpertiseChoiceApiResponse> { new("prodigy", "Prodigy", 1, Skills) });
        Button(cut, "Prodigy").Click();
        Button(cut, "Prodigy").Click();
        cut.WaitForElement("[data-testid=expertise] select").Change("stealth");

        // Assert
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Next_WhenTheExpertiseFailsToLoad_StaysDisabledKeepsTheMessageAndTriesAgain()
    {
        // Arrange - the expertise owed is not known as the step opens; a fighter's improvement is
        ArrangeLoad(Draft(), [Alert]);
        Api.Unreachable("GET", DraftPath("expertise-choices"));
        var cut = RenderStep();
        PlusOf(cut, "Strength").Click();

        // Act - a point spent asks the API again, which once cleared the message
        PlusOf(cut, "Strength").Click();

        // Assert
        NotLoaded(cut).Should().Contain("Failed to check the expertise you can pick");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();

        // Act - the API is back, and owes a rogue's pick
        Api.Get(DraftPath("expertise-choices"), new List<ExpertiseChoiceApiResponse> { RogueExpertise(1) });
        Button(cut, "Try again").Click();
        cut.WaitForElement("[data-testid=expertise] select").Change("stealth");

        // Assert
        cut.FindAll("[data-testid=not-loaded]").Should().BeEmpty();
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Next_WhenTheFightingStylesFailToLoad_StaysDisabledUntilATryLoadsThem()
    {
        // Arrange - a fighter owes a style the step could not learn of
        ArrangeLoad(Draft(level: 1), [Alert], stylesOwed: 1, styles: [Archery, Defense]);
        Api.Unreachable("GET", DraftPath("fighting-styles"));

        // Act
        var cut = RenderStep();

        // Assert
        NotLoaded(cut).Should().Contain("Failed to load the fighting styles");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();

        // Act
        Api.Get(DraftPath("fighting-styles"), new FightingStylesApiResponse(1, [Archery, Defense]));
        Button(cut, "Try again").Click();
        cut.WaitForElement("select").Change("defense-xphb");

        // Assert
        cut.FindAll("[data-testid=not-loaded]").Should().BeEmpty();
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Next_WhenTheStepFailsToLoad_StaysDisabledUntilATryLoadsIt()
    {
        // Arrange
        ArrangeLoad(Draft(), [Alert]);
        Api.Unreachable("GET", DraftPath("choices-owed"));

        // Act
        var cut = RenderStep();

        // Assert
        NotLoaded(cut).Should().Contain("Failed to load ASI data");
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeTrue();

        // Act
        ArrangeLoad(Draft(), [Alert]);
        Button(cut, "Try again").Click();
        cut.WaitForAssertion(() => cut.FindAll("[data-testid=improvement]").Should().ContainSingle());
        PlusOf(cut, "Strength").Click();
        PlusOf(cut, "Strength").Click();

        // Assert
        Button(cut, "Next: Spells").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Next_WhenTheServerRefusesTheExpertise_ShowsItsMessageAndStays()
    {
        // Arrange
        ArrangeLoad(Draft(level: 1), [Alert], expertise: [RogueExpertise(1)]);
        Api.Put(DraftPath("ability-score-improvements"));
        Api.RefusePut(DraftPath("expertise"), "The character has expertise in stealth already");
        var cut = RenderStep();
        cut.Find("select").Change("stealth");

        // Act
        Button(cut, "Next: Spells").Click();

        // Assert
        cut.Find("[role=alert] p").TextContent.Should().Contain("The character has expertise in stealth already");
        _movedOn.Should().Be(0);
    }

    private static ExpertiseChoiceApiResponse RogueExpertise(int count) => new("rogue", "Rogue", count, Skills);

    private static CharacterDraftDetailsApiResponse Draft(int level = 4, string? raceId = null, string? subraceId = null, string? backgroundId = null) => new()
    {
        Id = DraftId,
        Level = level,
        Edition = "2014",
        AllowedSources = ["PHB"],
        ClassId = Fighter.Id,
        RaceId = raceId,
        SubraceId = subraceId,
        BackgroundId = backgroundId,
    };

    private static IElement PlusOf(IRenderedComponent<ImprovementsStep> cut, string ability) =>
        cut.FindAll("p").First(p => p.TextContent.Trim() == ability).ParentElement!
            .QuerySelectorAll("button").Single(b => b.TextContent.Trim() == "+");

    private static string NotLoaded(IRenderedComponent<ImprovementsStep> cut) =>
        cut.WaitForElement("[data-testid=not-loaded]").TextContent;

    private static IElement ModeButton(IRenderedComponent<ImprovementsStep> cut, string mode) =>
        cut.FindAll("button").Single(b => b.TextContent.Trim() == mode);

    private static IEnumerable<string> OptionValues(IElement select) =>
        select.QuerySelectorAll("option").Select(o => o.GetAttribute("value")!).Where(v => v.Length > 0);

    private void ArrangeLoad(
        CharacterDraftDetailsApiResponse draft,
        List<FeatApiResponse> feats,
        int stylesOwed = 0,
        List<FeatApiResponse>? styles = null,
        List<RaceApiResponse>? races = null,
        BackgroundApiResponse? background = null,
        List<FeatEligibilityApiResponse>? eligibility = null,
        int bonusFeats = 0,
        List<ExpertiseChoiceApiResponse>? expertise = null,
        List<string>? subclassGives = null)
    {
        Api.Get(DraftPath(), draft);

        // Every feat can be taken, whatever the points spent, unless a test says otherwise
        Api.GetAnyQuery(DraftPath("feat-eligibility"), eligibility ?? []);

        // What the API owes a fighter of the draft's level: an improvement at each AsiLevel reached
        Api.Get(DraftPath("choices-owed"), Owed(
            improvements: Fighter.AsiLevels.Count(l => l <= draft.Level),
            improvementLevels: Fighter.AsiLevels,
            bonusFeats: bonusFeats,
            backgroundFeatId: background?.Feat?.Id,
            subclassProficiencyIds: subclassGives));
        Api.Get("/api/feats?edition=2014&sources=PHB", feats);
        Api.Get("/api/proficiencies", Skills);
        Api.Get(DraftPath("fighting-styles"), new FightingStylesApiResponse(stylesOwed, styles ?? []));

        // The same expertise, or none, whatever feats are picked, unless a test says otherwise
        Api.GetAnyQuery(DraftPath("expertise-choices"), expertise ?? []);

        if (races is not null)
        {
            Api.Get("/api/races/get-list?edition=2014", races);
        }

        if (background is not null)
        {
            Api.Get($"/api/backgrounds/{background.Id}", background);
        }
    }

    private IRenderedComponent<ImprovementsStep> RenderStep()
    {
        var cut = Render<ImprovementsStep>(parameters => parameters
            .Add(p => p.DraftId, DraftId)
            .Add(p => p.Step, 8)
            .Add(p => p.OnNext, () => _movedOn++));

        cut.WaitForAssertion(() => cut.FindAll("div.animate-spin").Should().BeEmpty());
        return cut;
    }
}
