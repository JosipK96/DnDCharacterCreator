using AngleSharp.Dom;

using Bunit;

using CharacterCreatorApp.Client.Pages.CharacterCreation.Components.Classes;
using CharacterCreatorApp.Client.UnitTests.Fixtures;
using CharacterCreatorApp.Contracts.Requests.CharacterDrafts;
using CharacterCreatorApp.Contracts.Responses.Characters;
using CharacterCreatorApp.Contracts.Responses.Classes;

using FluentAssertions;

using static CharacterCreatorApp.Client.UnitTests.Fixtures.TestData;

namespace CharacterCreatorApp.Client.UnitTests.Steps;

/// <summary>The class step drawn as rooms: the grid of classes and the picked one's key beside it.</summary>
public class ClassStepTests : WizardStepTestBase
{
    private static readonly ClassApiResponse Fighter = Class("fighter", "Fighter") with
    {
        ClassProficiencies =
        [
            new("light-armor", "Light Armor", "armor"),
            new("shields", "Shields", "armor"),
            new("martial-weapons", "Martial Weapons", "weapon"),
            new("dice-set", "Dice Set", "gaming_set"),
        ],
        ProficiencyChoice = new("skills", 2, [Skill("athletics", "Athletics"), Skill("intimidation", "Intimidation"), Skill("survival", "Survival")]),
    };

    private static readonly ClassApiResponse Wizard = Class("wizard", "Wizard") with { HitDie = "1d6", SavingThrowAbilityIds = ["INT", "WIS"] };

    [Fact]
    public void Render_WithTheFighterSaved_MarksItsRoomAndShowsItsKeyAsTheApiSendsIt()
    {
        // Arrange
        ArrangeLoad("fighter");

        // Act
        var cut = RenderStep(level: 1);

        // Assert
        var fighterRoom = Room(cut, "Fighter");
        fighterRoom.GetAttribute("aria-pressed").Should().Be("true");
        fighterRoom.QuerySelector(".you-are-here").Should().NotBeNull();
        Squash(fighterRoom.TextContent).Should().Contain("Pick 2 of 3 skills");
        Room(cut, "Wizard").GetAttribute("aria-pressed").Should().Be("false");
        Room(cut, "Wizard").QuerySelector(".you-are-here").Should().BeNull();

        var key = cut.Find("[data-testid=key-panel]");
        key.QuerySelector("h3")!.TextContent.Should().Be("Key: Fighter");
        key.QuerySelector("[data-testid=hit-die]")!.GetAttribute("data-die").Should().Be("d10");
        // The hit die's row holds its drawing, checked by data-die above
        Facts(key).Skip(1).Should().Equal(
            ("Saving throws", "Strength, Constitution"),
            ("Armor", "Light Armor, Shields"),
            ("Weapons", "Martial Weapons"),
            ("Tools", "Dice Set"),
            ("Skills", "Pick 2 of Athletics, Intimidation, Survival"),
            ("Subclass", "At level 3"));
    }

    [Fact]
    public void Click_AnotherClass_MovesTheMarkerAndTheKeyToIt()
    {
        // Arrange
        ArrangeLoad("fighter");
        var cut = RenderStep(level: 1);

        // Act
        Room(cut, "Wizard").Click();

        // Assert
        Room(cut, "Wizard").GetAttribute("aria-pressed").Should().Be("true");
        Room(cut, "Fighter").GetAttribute("aria-pressed").Should().Be("false");
        var key = cut.Find("[data-testid=key-panel]");
        key.QuerySelector("h3")!.TextContent.Should().Be("Key: Wizard");
        key.QuerySelector("[data-testid=hit-die]")!.GetAttribute("data-die").Should().Be("d6");
        Facts(key).Should().Contain([("Saving throws", "Intelligence, Wisdom"), ("Armor", "None")]);
    }

    [Fact]
    public void Render_WithNothingSaved_ShowsNoKeyAndKeepsNextDisabled()
    {
        // Arrange
        ArrangeLoad(classId: null);

        // Act
        var cut = RenderStep(level: 1);

        // Assert
        cut.FindAll("[data-testid=key-panel]").Should().BeEmpty();
        cut.FindAll("[data-testid=option-room]").Should().OnlyContain(r => r.GetAttribute("aria-pressed") == "false");
        Button(cut, "Next: Background").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void Render_ForEachClass_DrawsItsHitDie()
    {
        // Arrange
        ArrangeLoad(classId: null);

        // Act
        var cut = RenderStep(level: 1);

        // Assert
        Room(cut, "Fighter").QuerySelector("[data-testid=hit-die]")!.GetAttribute("data-die").Should().Be("d10");
        Room(cut, "Wizard").QuerySelector("[data-testid=hit-die]")!.GetAttribute("data-die").Should().Be("d6");
    }

    [Theory]
    [InlineData(true, "A language")]
    [InlineData(false, "A skill")]
    public void Render_ACavalierSaved_ShowsWhetherItTookTheLanguageInPlaceOfItsSkill(bool takesLanguage, string picked)
    {
        // Arrange
        ArrangeSubclasses("cavalier", takesLanguage);

        // Act
        var cut = RenderStep(level: 3);

        // Assert
        var choice = cut.WaitForElement("[data-testid=language-instead]");
        choice.QuerySelectorAll("button").Where(b => b.GetAttribute("aria-pressed") == "true").Select(b => b.TextContent)
            .Should().Equal(picked);
    }

    [Fact]
    public void Render_AChampion_AsksForNoLanguageInPlaceOfASkill()
    {
        // Arrange
        ArrangeSubclasses("champion", takesLanguage: false);

        // Act
        var cut = RenderStep(level: 3);

        // Assert
        cut.WaitForAssertion(() => Room(cut, "Champion").GetAttribute("aria-pressed").Should().Be("true"));
        cut.FindAll("[data-testid=language-instead]").Should().BeEmpty();
    }

    [Fact]
    public void Next_WithTheLanguagePicked_SavesItWithTheSubclass()
    {
        // Arrange
        ArrangeSubclasses("cavalier", takesLanguage: false);
        Api.Put(DraftPath("class"));
        var cut = RenderStep(level: 3);
        cut.WaitForElement("[data-testid=language-instead]");

        // Act
        Button(cut, "A language").Click();
        Button(cut, "Next: Background").Click();

        // Assert
        cut.WaitForAssertion(() => Api.Requests.Should().Contain(SaveRoute("class")));
        var sent = Api.BodyOf<SetClassApiRequest>(SaveRoute("class"));
        sent.SubclassId.Should().Be("cavalier");
        sent.TakesLanguageInsteadOfSkill.Should().BeTrue();
    }

    [Fact]
    public void Next_AfterPickingAnotherSubclassAndTheCavalierAgain_SavesItsSkill()
    {
        // Arrange - saved with the language
        ArrangeSubclasses("cavalier", takesLanguage: true);
        Api.Put(DraftPath("class"));
        var cut = RenderStep(level: 3);
        cut.WaitForElement("[data-testid=language-instead]");

        // Act
        Room(cut, "Champion").Click();
        var askedForTheChampion = cut.FindAll("[data-testid=language-instead]").Count;
        Room(cut, "Cavalier").Click();
        Button(cut, "Next: Background").Click();

        // Assert
        askedForTheChampion.Should().Be(0);
        cut.WaitForAssertion(() => Api.Requests.Should().Contain(SaveRoute("class")));
        Api.BodyOf<SetClassApiRequest>(SaveRoute("class")).TakesLanguageInsteadOfSkill.Should().BeFalse();
    }

    private static string Squash(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static IElement Room(IRenderedComponent<ClassStep> cut, string name) =>
        cut.FindAll("[data-testid=option-room]").Single(r => r.QuerySelector("span.font-display")!.TextContent.Trim() == name);

    private static List<(string Label, string Value)> Facts(IElement key) =>
        key.QuerySelectorAll("dl > div")
            .Select(f => (f.QuerySelector("dt")!.TextContent.Trim(), Squash(f.QuerySelector("dd")!.TextContent)))
            .ToList();

    private void ArrangeLoad(string? classId)
    {
        Api.Get(DraftPath(), new CharacterDraftDetailsApiResponse { Id = DraftId, ClassId = classId });
        Api.Get("/api/classes/get-list?edition=2014", new List<ClassApiResponse> { Fighter, Wizard });
    }

    // A level 3 fighter with this subclass saved; a Cavalier may learn a language in place of its skill from level 3
    private void ArrangeSubclasses(string subclassId, bool takesLanguage)
    {
        Api.Get(DraftPath(), new CharacterDraftDetailsApiResponse
        {
            Id = DraftId,
            ClassId = "fighter",
            SubclassId = subclassId,
            TakesLanguageInsteadOfSkill = takesLanguage,
        });
        Api.Get("/api/classes/get-list?edition=2014", new List<ClassApiResponse> { Fighter, Wizard });
        Api.GetAnyQuery("/api/subclasses", new List<SubclassApiResponse>
        {
            new("cavalier", "Cavalier", "fighter", "XGE", null, [], LanguageInsteadOfSkillLevel: 3),
            new("champion", "Champion", "fighter", "PHB", null, []),
        });
    }

    private IRenderedComponent<ClassStep> RenderStep(int level)
    {
        var cut = Render<ClassStep>(parameters => parameters
            .Add(p => p.DraftId, DraftId)
            .Add(p => p.Step, 3)
            .Add(p => p.CharacterLevel, level)
            .Add(p => p.Edition, "2014"));

        cut.WaitForAssertion(() => cut.FindAll("div.animate-spin").Should().BeEmpty());
        return cut;
    }
}
