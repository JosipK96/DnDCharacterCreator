using CharacterCreatorApp.Domain.DomainModels.Classes;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>
/// The texts are made up in the wording the books' features share, never a feature's own: no
/// book text goes in the repository. ClassSeedDataTests pins what the real ones give.
/// </summary>
public sealed class SubclassProficiencyParserTests : IDisposable
{
    private static readonly string[] ArtisansTools = ["brewers-supplies", "smiths-tools"];
    private static readonly string[] ClassSkills = ["athletics", "insight"];

    private readonly FiveEToolsFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("At 1st level, you gain proficiency with light armor and shields.", "light-armor,shields")]
    [InlineData("The guard gains proficiency with martial weapons.", "martial-weapons")]
    [InlineData("You gain proficiency with Martial weapons and training with Medium armor and Shields.", "martial-weapons,medium-armor,shields")]
    [InlineData("You gain proficiency with Martial Ranged weapons.", "martial-ranged-weapons")]
    [InlineData("You gain proficiency with all Melee Martial weapons that don't have the Two-Handed or Heavy property.", "one-handed-martial-melee-weapons")]
    [InlineData("When you join the guard, you gain proficiency with medium armor and the scimitar.", "medium-armor,scimitars")]
    [InlineData("You gain proficiency in the Arcana skill, and you gain two cantrips of your choice.", "arcana")]
    [InlineData("You gain proficiency in the Insight skill if you don't already have it.", "insight")]
    [InlineData("You gain Smith's Tools and a Lute, and you have proficiency with them.", "lute,smiths-tools")]
    [InlineData("You gain a Gaming Set (playing cards). You have proficiency with this Gaming Set, and you can use it as a focus.", "playing-cards")]
    [InlineData("In two ways:\n\n• You gain proficiency with light armor.\n• You can strike twice.", "light-armor")]
    public async Task Parse_ProficienciesWithoutAPick_AreNamed(string text, string expected)
    {
        // Act
        var (grants, unread) = await ParseAsync(text);

        // Assert
        grants.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Level = 3, ProficiencyIds = expected.Split(','), GivesExpertise = false });
        grants[0].Choice.Should().BeNull();
        grants[0].ReplacementOptions.Should().BeEmpty();
        unread.Should().BeEmpty();
    }

    [Theory]
    [InlineData("You gain proficiency with three skills of your choice.", 3, "acrobatics,arcana,athletics,insight,perception")]
    [InlineData("You also gain proficiency in one of the following skills of your choice: Acrobatics, Athletics, or Insight.", 1, "acrobatics,athletics,insight")]
    [InlineData("You also gain proficiency in one of these skills of your choice: Acrobatics or Insight.", 1, "acrobatics,insight")]
    [InlineData("You also become proficient in your choice of two of the following skills: Acrobatics, Arcana, or Insight.", 2, "acrobatics,arcana,insight")]
    [InlineData("You gain proficiency in the Arcana, Insight, or Perception skill (your choice).", 1, "arcana,insight,perception")]
    [InlineData("You choose to gain proficiency in either the Arcana or the Insight skill, and you choose to learn one song or another.", 1, "arcana,insight")]
    [InlineData("You gain proficiency in the Arcana skill or one skill of your choice from the skills available to Guards at level 1.", 1, "arcana,athletics,insight")]
    [InlineData("You gain proficiency in one skill of your choice from the skills available to Guards at level 1.", 1, "athletics,insight")]
    [InlineData("Choose one of the following skills: Arcana or Perception. You have proficiency in that skill.", 1, "arcana,perception")]
    [InlineData("You gain proficiency with one type of artisan's tools of your choice.", 1, "brewers-supplies,smiths-tools")]
    [InlineData("You gain proficiency with your choice of brewer's supplies or smith's tools.", 1, "brewers-supplies,smiths-tools")]
    public async Task Parse_APick_HasItsCountAndOptions(string text, int count, string options)
    {
        // Act
        var (grants, unread) = await ParseAsync(text);

        // Assert
        var grant = grants.Should().ContainSingle().Subject;
        grant.ProficiencyIds.Should().BeEmpty();
        grant.Choice.Should().BeEquivalentTo(new { Count = count, Options = options.Split(',') }, o => o.WithStrictOrdering());
        unread.Should().BeEmpty();
    }

    [Fact]
    public async Task Parse_ALanguageInPlaceOfTheSkillPicked_IsThatGrantsAlternative()
    {
        // Act
        var (grants, unread) = await ParseAsync(
            "You gain proficiency in one of the following skills of your choice: Arcana or Insight. Alternatively, you learn one language of your choice.");

        // Assert
        var grant = grants.Should().ContainSingle().Subject;
        grant.Choice.Should().BeEquivalentTo(new { Count = 1, Options = new[] { "arcana", "insight" } });
        grant.LanguagesInstead.Should().Be(1);
        unread.Should().BeEmpty();
    }

    [Fact]
    public async Task Parse_ALanguageInPlaceOfNoPick_IsUnread()
    {
        // Act
        var (grants, unread) = await ParseAsync("You gain proficiency with light armor. Alternatively, you learn one language of your choice.");

        // Assert
        grants.Should().ContainSingle().Which.LanguagesInstead.Should().Be(0);
        unread.Should().ContainSingle().Which.Should().EndWith("Alternatively, you learn one language of your choice.");
    }

    [Fact]
    public async Task Parse_ToolsAndAPickInOneSentence_AreOneGrant()
    {
        // Act
        var (grants, _) = await ParseAsync("You gain proficiency with thieves' tools, the lute, and one gaming set of your choice.");

        // Assert
        var grant = grants.Should().ContainSingle().Subject;
        grant.ProficiencyIds.Should().Equal("lute", "thieves-tools");
        grant.Choice.Should().BeEquivalentTo(new { Count = 1, Options = new[] { "dice-set", "playing-cards" } });
    }

    [Theory]
    [InlineData("You have Expertise in those two skills.")]
    [InlineData("Your proficiency bonus is doubled for any ability check you make that uses either of those skills.")]
    public async Task Parse_TwoPicksWithExpertiseInTheSkills_AreAGrantEachInTheirOrder(string expertise)
    {
        // Act
        var (grants, _) = await ParseAsync(
            "You gain proficiency with one type of Artisan's Tools of your choice and in two of the following skills of your choice: Arcana, Insight, or Perception. " + expertise);

        // Assert - no ability check doubles for the tool
        grants.Select(g => (g.Choice!.Count, g.Choice.Options.Count, g.GivesExpertise)).Should().Equal((1, 2, false), (2, 3, true));
    }

    [Theory]
    [InlineData("You gain proficiency with light armor. You also gain proficiency with smith's tools. If you already have this tool proficiency, you gain proficiency with one other type of artisan's tools of your choice.")]
    [InlineData("You gain proficiency with light armor.\nYou gain proficiency with Smith's Tools. If you already have one of these proficiencies, you gain proficiency with one other type of Artisan's Tools of your choice (two if you had both).")]
    public async Task Parse_AToolReplacedWhenKnown_HasWhatToPickInstead(string text)
    {
        // Act
        var (grants, unread) = await ParseAsync(text);

        // Assert - only the tools are replaced, not the armour of the sentence before
        grants.Select(g => (string.Join(',', g.ProficiencyIds), string.Join(',', g.ReplacementOptions)))
            .Should().Equal(("light-armor", string.Empty), ("smiths-tools", string.Join(',', ArtisansTools)));
        grants.Should().OnlyContain(g => g.Choice == null);
        unread.Should().BeEmpty();
    }

    [Fact]
    public async Task Parse_ASkillReplacedWhenKnown_KeepsTheExpertiseInItAlone()
    {
        // Act
        var (grants, _) = await ParseAsync(
            "You gain proficiency in the Insight skill. If you are already proficient in it, you gain proficiency in one of the following skills of your choice: "
            + "Acrobatics or Perception. Your proficiency bonus is doubled for any ability check you make that uses Insight.");

        // Assert
        grants.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { ProficiencyIds = new[] { "insight" }, ReplacementOptions = new[] { "acrobatics", "perception" }, GivesExpertise = true });
    }

    [Fact]
    public async Task Parse_SkillsReplacedFromTheClassesOwn_OffersThose()
    {
        // Act
        var (grants, _) = await ParseAsync(
            "You gain proficiency in the Arcana and Perception skills. If you already have one of these proficiencies, you instead gain proficiency in a different "
            + "skill of your choice from the skills available to Guards at level 1 (two if you had both).");

        // Assert
        grants.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { ProficiencyIds = new[] { "arcana", "perception" }, ReplacementOptions = ClassSkills });
    }

    [Theory]
    [InlineData("You gain proficiency in Wisdom saving throws. If you already have this proficiency, you instead gain proficiency in Charisma saving throws.")]
    [InlineData("You gain proficiency with these weapons if you don't already have it.")]
    [InlineData("You gain proficiency in two skills from the following list: Acrobatics and Athletics.")]
    [InlineData("You can use a weapon with which you have proficiency as a focus.")]
    [InlineData("When you make a Charisma check, your proficiency bonus is doubled if it applies to the check.")]
    [InlineData("Add your proficiency bonus to the damage.")]
    public async Task Parse_WhatTheAppDoesNotAskForOrNoProficiency_GivesNothing(string text)
    {
        // Act
        var (grants, unread) = await ParseAsync(text);

        // Assert
        grants.Should().BeEmpty();
        unread.Should().BeEmpty();
    }

    [Theory]
    [InlineData("You gain proficiency with the glaive.")]
    [InlineData("If you already have this proficiency, you gain proficiency with the lute.")]
    public async Task Parse_AProficiencyItCannotRead_IsReported(string sentence)
    {
        // Act
        var (grants, unread) = await ParseAsync($"You train hard. {sentence}");

        // Assert - the end of the run lists it rather than dropping it
        grants.Should().BeEmpty();
        unread.Should().Equal($"guard-3-training: {sentence}");
    }

    private async Task<(List<SubclassProficiencyGrant> Grants, IEnumerable<string> Unread)> ParseAsync(string text)
    {
        var parser = new SubclassProficiencyParser(await _folder.ProficienciesAsync());

        return (parser.Parse("guard-3-training", 3, text, ClassSkills), parser.Unread);
    }
}
