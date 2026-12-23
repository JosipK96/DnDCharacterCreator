using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Languages;
using CharacterCreatorApp.Domain.ValueObjects;
using CharacterCreatorApp.Infrastructure.Persistence.Seed;
using CharacterCreatorApp.Infrastructure.Persistence.Seed.Rows;

using FluentAssertions;

namespace CharacterCreatorApp.Infrastructure.IntegrationTests.Seed;

/// <summary>
/// The per-class rules the generator reads from 5etools, checked against the Player's Handbook.
/// They used to be switch statements on Class, and two bugs came from assuming every class picks
/// its subclass at level 3, so every class has its own row. No database is involved.
/// </summary>
public class ClassSeedDataTests
{
    [Fact]
    public async Task Classes_EveryHitDieIsOneTheDomainCanRead()
    {
        // Act
        var classes = await ReadAsync<ClassSeedRow>("Classes.json");

        // Assert - an unreadable die would otherwise fail only when a character of the class is built
        classes.Should().NotBeEmpty();
        classes.Should().OnlyContain(c => Readable(c.HitDie), "every class needs a die the domain can read");
    }

    [Theory]
    [InlineData("artificer", 3)]
    [InlineData("barbarian", 3)]
    [InlineData("bard", 3)]
    [InlineData("cleric", 1)]
    [InlineData("druid", 2)]
    [InlineData("fighter", 3)]
    [InlineData("monk", 3)]
    [InlineData("paladin", 3)]
    [InlineData("ranger", 3)]
    [InlineData("rogue", 3)]
    [InlineData("sorcerer", 1)]
    [InlineData("warlock", 1)]
    [InlineData("wizard", 2)]
    public async Task Class_PicksItsSubclassAtTheBooksLevel(string classId, int level)
    {
        // Act
        var @class = await ClassAsync(classId);

        // Assert
        @class.SubclassLevel.Should().Be(level);
    }

    [Theory]
    [InlineData("artificer", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("barbarian", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("bard", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("cleric", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("druid", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("fighter", new[] { 4, 6, 8, 12, 14, 16, 19 })]
    [InlineData("monk", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("paladin", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("ranger", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("rogue", new[] { 4, 8, 10, 12, 16, 19 })]
    [InlineData("sorcerer", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("warlock", new[] { 4, 8, 12, 16, 19 })]
    [InlineData("wizard", new[] { 4, 8, 12, 16, 19 })]
    // In 2024 the level 19 slot is the Epic Boon, a feat in the same place
    [InlineData("fighter-2024", new[] { 4, 6, 8, 12, 14, 16, 19 })]
    [InlineData("rogue-2024", new[] { 4, 8, 10, 12, 16, 19 })]
    [InlineData("wizard-2024", new[] { 4, 8, 12, 16, 19 })]
    public async Task Class_ImprovesAbilityScoresAtTheBooksLevels(string classId, int[] levels)
    {
        // Act
        var @class = await ClassAsync(classId);

        // Assert
        @class.AsiLevels.Should().Equal(levels);
    }

    [Theory]
    [InlineData("artificer", "CON", "INT")]
    [InlineData("barbarian", "STR", "CON")]
    [InlineData("bard", "DEX", "CHA")]
    [InlineData("cleric", "WIS", "CHA")]
    [InlineData("druid", "INT", "WIS")]
    [InlineData("fighter", "STR", "CON")]
    [InlineData("monk", "STR", "DEX")]
    [InlineData("paladin", "WIS", "CHA")]
    [InlineData("ranger", "STR", "DEX")]
    [InlineData("rogue", "DEX", "INT")]
    [InlineData("sorcerer", "CON", "CHA")]
    [InlineData("warlock", "WIS", "CHA")]
    [InlineData("wizard", "INT", "WIS")]
    public async Task Class_IsProficientInItsTwoSavingThrows(string classId, string first, string second)
    {
        // Act
        var @class = await ClassAsync(classId);

        // Assert
        @class.SavingThrowAbilityIds.Should().Equal(first, second);
    }

    [Theory]
    // Spells known, from the class tables
    [InlineData("bard", 10, 4, 14, 5)]
    [InlineData("ranger", 2, 0, 2, 1)]
    [InlineData("sorcerer", 20, 6, 15, 9)]
    [InlineData("warlock", 11, 4, 11, 5)]
    // A wizard picks the six spells of a first spellbook, and two more each level
    [InlineData("wizard", 1, 3, 6, 1)]
    [InlineData("wizard", 5, 4, 14, 3)]
    // A 2014 prepared caster's table gives no count; it follows the modifier and the level
    // (PreparedSpellsLevelDivisor, pinned below)
    [InlineData("cleric", 17, 5, 0, 9)]
    [InlineData("druid", 4, 3, 0, 2)]
    [InlineData("paladin", 5, 0, 0, 2)]
    // The hardcoded table gave the Artificer three cantrips from level 14; it has four
    [InlineData("artificer", 14, 4, 0, 4)]
    // Every 2024 caster prepares a set number of spells, the Paladin from level 1
    [InlineData("cleric-2024", 1, 3, 4, 1)]
    [InlineData("paladin-2024", 1, 0, 2, 1)]
    [InlineData("warlock-2024", 11, 4, 11, 5)]
    // The 2024 wizard picks a spellbook too
    [InlineData("wizard-2024", 1, 3, 6, 1)]
    public async Task Class_HasTheBooksSpellTable(string classId, int level, int cantrips, int spells, int maxSpellLevel)
    {
        // Act
        var row = (await ClassAsync(classId)).SpellProgression.Single(p => p.Level == level);

        // Assert
        (row.CantripsKnown, row.SpellsKnown, row.MaxSpellLevel).Should().Be((cantrips, spells, maxSpellLevel));
    }

    [Theory]
    // Full casters, 1st level first
    [InlineData("wizard", 1, new[] { 2 })]
    [InlineData("wizard", 5, new[] { 4, 3, 2 })]
    [InlineData("cleric", 20, new[] { 4, 3, 3, 3, 3, 2, 2, 1, 1 })]
    [InlineData("wizard-2024", 5, new[] { 4, 3, 2 })]
    [InlineData("bard-2024", 11, new[] { 4, 3, 3, 3, 2, 1 })]
    // Half casters: the 2014 paladin's start at level 2, the 2024 one's at 1; the artificer
    // rounds up, so it has two at level 1 in both
    [InlineData("paladin", 2, new[] { 2 })]
    [InlineData("paladin", 9, new[] { 4, 3, 2 })]
    [InlineData("paladin-2024", 1, new[] { 2 })]
    [InlineData("ranger-2024", 20, new[] { 4, 3, 3, 3, 2 })]
    [InlineData("artificer", 1, new[] { 2 })]
    // A warlock's are Pact Magic, kept apart
    [InlineData("warlock", 11, new int[0])]
    public async Task Class_HasTheBooksSpellSlots(string classId, int level, int[] slots)
    {
        // Act
        var row = (await ClassAsync(classId)).SpellProgression.Single(p => p.Level == level);

        // Assert
        row.SpellSlots.Should().Equal(slots);
    }

    [Theory]
    [InlineData("warlock", 1, 1, 1)]
    [InlineData("warlock", 2, 2, 1)]
    [InlineData("warlock", 11, 3, 5)]
    [InlineData("warlock", 17, 4, 5)]
    [InlineData("warlock-2024", 1, 1, 1)]
    [InlineData("warlock-2024", 9, 2, 5)]
    [InlineData("warlock-2024", 20, 4, 5)]
    public async Task Warlock_HasTheBooksPactMagicSlots(string classId, int level, int slots, int slotLevel)
    {
        // Act
        var row = (await ClassAsync(classId)).SpellProgression.Single(p => p.Level == level);

        // Assert
        (row.PactMagicSlots, row.MaxSpellLevel).Should().Be((slots, slotLevel));
    }

    [Fact]
    public async Task Classes_OnlyTheWarlocksHavePactMagic()
    {
        // Act
        var classes = (await ReadAsync<ClassSeedRow>("Classes.json")).Where(c => c.SpellProgression.Any(p => p.PactMagicSlots > 0)).Select(c => c.Id);
        var subclasses = (await ReadAsync<SubclassSeedRow>("Subclasses.json")).Where(s => s.SpellProgression.Any(p => p.PactMagicSlots > 0));

        // Assert
        classes.Should().BeEquivalentTo("warlock", "warlock-2024");
        subclasses.Should().BeEmpty();
    }

    [Fact]
    public async Task Casters_EveryRowsSlotsEndAtItsHighestSpellLevel()
    {
        // Arrange
        var classes = await ReadAsync<ClassSeedRow>("Classes.json");
        var subclasses = await ReadAsync<SubclassSeedRow>("Subclasses.json");

        // Act - every row but a warlock's, whose highest spell level is its Pact Magic slots'
        var rows = classes.SelectMany(c => c.SpellProgression).Concat(subclasses.SelectMany(s => s.SpellProgression))
            .Where(p => p.PactMagicSlots == 0)
            .ToList();

        // Assert
        rows.Should().NotBeEmpty();
        rows.Should().OnlyContain(p => p.SpellSlots.Count == p.MaxSpellLevel && (p.SpellSlots.Count == 0 || p.SpellSlots[p.SpellSlots.Count - 1] > 0));
    }

    [Theory]
    // Third casters, through their subclass: nothing before level 3
    [InlineData("eldritch-knight", 3, new[] { 2 })]
    [InlineData("eldritch-knight", 7, new[] { 4, 2 })]
    [InlineData("arcane-trickster", 19, new[] { 4, 3, 3, 1 })]
    [InlineData("eldritch-knight-2024", 13, new[] { 4, 3, 2 })]
    [InlineData("arcane-trickster-2024", 3, new[] { 2 })]
    public async Task ThirdCaster_HasTheBooksSpellSlots(string subclassId, int level, int[] slots)
    {
        // Arrange
        var subclass = (await ReadAsync<SubclassSeedRow>("Subclasses.json")).Single(s => s.Id == subclassId);

        // Act
        var row = subclass.SpellProgression.Single(p => p.Level == level);

        // Assert
        row.SpellSlots.Should().Equal(slots);
        subclass.SpellProgression.Should().NotContain(p => p.Level < 3);
    }

    [Theory]
    // A 2014 cleric or druid prepares its modifier plus its level; the wizard too, from its spellbook
    [InlineData("cleric", "Wisdom", 1)]
    [InlineData("druid", "Wisdom", 1)]
    [InlineData("wizard", "Intelligence", 1)]
    // A paladin or artificer adds half its level, rounded down
    [InlineData("paladin", "Charisma", 2)]
    [InlineData("artificer", "Intelligence", 2)]
    // The others know their spells, and every 2024 caster's table gives its count
    [InlineData("bard", "Charisma", null)]
    [InlineData("ranger", "Wisdom", null)]
    [InlineData("sorcerer", "Charisma", null)]
    [InlineData("warlock", "Charisma", null)]
    [InlineData("cleric-2024", "Wisdom", null)]
    [InlineData("paladin-2024", "Charisma", null)]
    [InlineData("artificer-2024", "Intelligence", null)]
    public async Task Class_HasTheBooksPreparedSpellsRule(string classId, string ability, int? levelDivisor)
    {
        // Act
        var spellcasting = (await ClassAsync(classId)).Spellcasting!;

        // Assert
        (spellcasting.Ability, spellcasting.PreparedSpellsLevelDivisor).Should().Be((ability, levelDivisor));
    }

    [Fact]
    public async Task Classes2024_AllPickTheirSubclassAtLevelThree()
    {
        // Act
        var classes = (await ReadAsync<ClassSeedRow>("Classes.json")).Where(c => c.Edition == "2024").ToList();

        // Assert
        classes.Should().HaveCount(13);
        classes.Should().OnlyContain(c => c.SubclassLevel == 3);
    }

    [Fact]
    public async Task EveryClass_HasItsTwinInTheOtherEdition()
    {
        // Act - "wizard" and "wizard-2024" and so on
        var classes = await ReadAsync<ClassSeedRow>("Classes.json");

        // Assert
        classes.Where(c => c.Edition == "2014").Select(c => c.Id + "-2024")
            .Should().BeEquivalentTo(classes.Where(c => c.Edition == "2024").Select(c => c.Id));
    }

    [Theory]
    [InlineData("paladin")]
    [InlineData("ranger")]
    public async Task HalfCaster_CastsNothingAtLevelOne(string classId)
    {
        // Act
        var @class = await ClassAsync(classId);

        // Assert - a level with no row is a level without spells
        @class.SpellProgression.Should().NotContain(p => p.Level == 1);
        @class.SpellProgression.Min(p => p.Level).Should().Be(2);
    }

    [Theory]
    [InlineData("artificer", "TCE")]
    [InlineData("barbarian", "PHB")]
    [InlineData("bard", "PHB")]
    [InlineData("cleric", "PHB")]
    [InlineData("druid", "PHB")]
    [InlineData("fighter", "PHB")]
    [InlineData("monk", "PHB")]
    [InlineData("paladin", "PHB")]
    [InlineData("ranger", "PHB")]
    [InlineData("rogue", "PHB")]
    [InlineData("sorcerer", "PHB")]
    [InlineData("warlock", "PHB")]
    [InlineData("wizard", "PHB")]
    [InlineData("artificer-2024", "EFA")]
    [InlineData("barbarian-2024", "XPHB")]
    [InlineData("bard-2024", "XPHB")]
    [InlineData("cleric-2024", "XPHB")]
    [InlineData("druid-2024", "XPHB")]
    [InlineData("fighter-2024", "XPHB")]
    [InlineData("monk-2024", "XPHB")]
    [InlineData("paladin-2024", "XPHB")]
    [InlineData("ranger-2024", "XPHB")]
    [InlineData("rogue-2024", "XPHB")]
    [InlineData("sorcerer-2024", "XPHB")]
    [InlineData("warlock-2024", "XPHB")]
    [InlineData("wizard-2024", "XPHB")]
    public async Task Class_ComesFromItsBook(string classId, string source)
    {
        // Act
        var @class = await ClassAsync(classId);

        // Assert - the artificer is in neither Player's Handbook
        @class.Source.Should().Be(source);
    }

    [Theory]
    [InlineData("champion", "PHB")]
    [InlineData("champion-2024", "XPHB")]
    [InlineData("swashbuckler", "XGE")]
    [InlineData("alchemist", "TCE")]
    [InlineData("alchemist-2024", "EFA")]
    public async Task Subclass_ComesFromItsOwnBook(string subclassId, string source)
    {
        // Act
        var subclass = (await ReadAsync<SubclassSeedRow>("Subclasses.json")).Single(s => s.Id == subclassId);

        // Assert
        subclass.Source.Should().Be(source);
    }

    [Theory]
    [InlineData("eldritch-knight")]
    [InlineData("arcane-trickster")]
    public async Task ThirdCaster_KnowsThreeSpellsAtLevelThree(string subclassId)
    {
        // Arrange - the hardcoded table said two, one short of the book at every level to 16
        var subclasses = await ReadAsync<SubclassSeedRow>("Subclasses.json");

        // Act
        var row = subclasses.Single(s => s.Id == subclassId).SpellProgression.Single(p => p.Level == 3);

        // Assert
        (row.CantripsKnown, row.SpellsKnown, row.MaxSpellLevel).Should().Be((2, 3, 1));
    }

    [Theory]
    [InlineData("eldritch-knight", new[] { "Abjuration", "Evocation" }, new[] { 3, 8, 14, 20 })]
    [InlineData("arcane-trickster", new[] { "Enchantment", "Illusion" }, new[] { 3, 8, 14, 20 })]
    [InlineData("eldritch-knight-2024", new string[0], new int[0])]
    [InlineData("arcane-trickster-2024", new string[0], new int[0])]
    public async Task ThirdCaster_LimitsSpellSchoolsAsTheBookDoes(string subclassId, string[] schools, int[] anySchoolLevels)
    {
        // Arrange - 5etools keeps the 2014 limit only in the feature text; the 2024 rules have none
        var subclasses = await ReadAsync<SubclassSeedRow>("Subclasses.json");

        // Act
        var subclass = subclasses.Single(s => s.Id == subclassId);

        // Assert
        subclass.SpellSchools.Should().Equal(schools);
        subclass.AnySchoolSpellLevels.Should().Equal(anySchoolLevels);
    }

    [Fact]
    public async Task Subclasses_OnlyTheThirdCastersLimitSpellSchools()
    {
        // Act
        var limited = (await ReadAsync<SubclassSeedRow>("Subclasses.json")).Where(s => s.SpellSchools.Count > 0).Select(s => s.Id);

        // Assert
        limited.Should().BeEquivalentTo("eldritch-knight", "arcane-trickster");
    }

    [Theory]
    // How many Fighting Styles a character owes is counted from these features
    [InlineData("artificer", new int[0])]
    [InlineData("barbarian", new int[0])]
    [InlineData("bard", new int[0])]
    [InlineData("cleric", new int[0])]
    [InlineData("druid", new int[0])]
    [InlineData("fighter", new[] { 1 })]
    [InlineData("monk", new int[0])]
    [InlineData("paladin", new[] { 2 })]
    [InlineData("ranger", new[] { 2 })]
    [InlineData("rogue", new int[0])]
    [InlineData("sorcerer", new int[0])]
    [InlineData("warlock", new int[0])]
    [InlineData("wizard", new int[0])]
    [InlineData("artificer-2024", new int[0])]
    [InlineData("barbarian-2024", new int[0])]
    [InlineData("bard-2024", new int[0])]
    [InlineData("cleric-2024", new int[0])]
    [InlineData("druid-2024", new int[0])]
    [InlineData("fighter-2024", new[] { 1 })]
    [InlineData("monk-2024", new int[0])]
    [InlineData("paladin-2024", new[] { 2 })]
    [InlineData("ranger-2024", new[] { 2 })]
    [InlineData("rogue-2024", new int[0])]
    [InlineData("sorcerer-2024", new int[0])]
    [InlineData("warlock-2024", new int[0])]
    [InlineData("wizard-2024", new int[0])]
    // The subclasses that give one: College of Swords, and the Champion's Additional Fighting Style
    [InlineData("swords", new[] { 3 })]
    [InlineData("champion", new[] { 10 })]
    [InlineData("champion-2024", new[] { 7 })]
    public async Task ClassOrSubclass_GivesAFightingStyleAtTheBooksLevels(string ownerId, int[] levels)
    {
        // Arrange
        var features = await ReadAsync<FeatureSeedRow>("ClassFeatures.json");

        // Act
        var styleLevels = features
            .Where(f => (f.ClassId ?? f.SubclassId) == ownerId && f.Name is "Fighting Style" or "Additional Fighting Style")
            .Select(f => f.Level);

        // Assert
        styleLevels.Should().Equal(levels);
    }

    [Fact]
    public async Task Features_OnlyTheBooksClassesAndSubclassesGiveAFightingStyle()
    {
        // Act - the Mystic Arts monk's "Mystic Fighting Style" is another feature, and not counted
        var owners = (await ReadAsync<FeatureSeedRow>("ClassFeatures.json"))
            .Where(f => f.Name is "Fighting Style" or "Additional Fighting Style")
            .Select(f => f.ClassId ?? f.SubclassId);

        // Assert
        owners.Should().BeEquivalentTo(
            "fighter", "paladin", "ranger", "fighter-2024", "paladin-2024", "ranger-2024", "swords", "champion", "champion-2024");
    }

    [Fact]
    public async Task Classes_AlwaysPrepareTheSpellsTheir2024BooksNameAtTheirLevels()
    {
        // Act - a ranger's Favored Enemy, a paladin's Smite and Faithful Steed, a druid's Druidic and its second spell,
        // a bard's Words of Creation and a warlock's ninth-level spell, as the 2024 books print them
        var classes = await ReadAsync<ClassSeedRow>("Classes.json");

        // Assert - no other class, in either edition, has one
        classes.Where(c => c.AlwaysPreparedSpells.Count > 0)
            .ToDictionary(c => c.Id, c => c.AlwaysPreparedSpells.Select(s => (s.SpellId, s.Level)).ToList())
            .Should().BeEquivalentTo(new Dictionary<string, List<(string, int)>>
            {
                ["bard-2024"] = [("power_word_heal_2024", 20), ("power_word_kill_2024", 20)],
                ["druid-2024"] = [("speak_with_animals_2024", 1), ("find_familiar_2024", 2)],
                ["paladin-2024"] = [("divine_smite_2024", 2), ("find_steed_2024", 5)],
                ["ranger-2024"] = [("hunters_mark_2024", 1)],
                ["warlock-2024"] = [("contact_other_plane_2024", 9)],
            });
    }

    [Fact]
    public async Task Classes_EverySpellTheyAlwaysPrepareIsInTheSpellData()
    {
        // Act
        var spellIds = (await ReadAsync<SpellSeedRow>(Path.Combine("Spells", "Spells.json"))).Select(s => s.Id).ToHashSet();
        var given = (await ReadAsync<ClassSeedRow>("Classes.json")).SelectMany(c => c.AlwaysPreparedSpells).Select(s => s.SpellId);

        // Assert
        given.Should().OnlyContain(id => spellIds.Contains(id));
    }

    [Fact]
    public async Task Classes_OnlyTheBooksOnesGiveLanguagesAtTheirLevels()
    {
        // Act - Druidic, Thieves' Cant, a 2014 ranger's favored enemies and a 2024 one's Deft Explorer
        var classes = await ReadAsync<ClassSeedRow>("Classes.json");

        // Assert - no other class, in either edition, gives one
        classes.Where(c => c.LanguageGrants.Count > 0)
            .ToDictionary(c => c.Id, c => c.LanguageGrants.Select(g => (g.Level, string.Join(", ", g.Languages), g.ChoiceCount)).ToList())
            .Should().BeEquivalentTo(new Dictionary<string, List<(int, string, int)>>
            {
                ["druid"] = [(1, "Druidic", 0)],
                ["druid-2024"] = [(1, "Druidic", 0)],
                ["ranger"] = [(1, string.Empty, 1), (6, string.Empty, 1), (14, string.Empty, 1)],
                ["ranger-2024"] = [(2, string.Empty, 2)],
                ["rogue"] = [(1, "Thieves' Cant", 0)],
                ["rogue-2024"] = [(1, "Thieves' Cant", 1)],
            });
    }

    [Fact]
    public async Task Classes_OnlyTheBooksOnesGiveExpertiseAtTheirLevels()
    {
        // Act - Expertise (a 2024 bard's and rogue's too), Deft Explorer and the 2024 ranger's
        // Expertise, and the 2024 wizard's Scholar
        var classes = await ReadAsync<ClassSeedRow>("Classes.json");

        // Assert - no other class, in either edition, gives any
        classes.Where(c => c.ExpertiseGrants.Count > 0)
            .ToDictionary(c => c.Id, c => c.ExpertiseGrants.Select(g => (g.Level, g.Count)).ToList())
            .Should().BeEquivalentTo(new Dictionary<string, List<(int, int)>>
            {
                ["bard"] = [(3, 2), (10, 2)],
                ["bard-2024"] = [(2, 2), (9, 2)],
                ["ranger-2024"] = [(2, 1), (9, 2)],
                ["rogue"] = [(1, 2), (6, 2)],
                ["rogue-2024"] = [(1, 2), (6, 2)],
                ["wizard-2024"] = [(2, 1)],
            });
    }

    [Fact]
    public async Task Classes_OnlyThe2024BarbarianGainsASkillAfterLevel1()
    {
        // Act - Primal Knowledge; the 2014 one is an optional class feature, which the app leaves out
        var classes = await ReadAsync<ClassSeedRow>("Classes.json");

        // Assert - no other class, in either edition, adds one to its level-1 pick
        classes.Where(c => c.SkillGrants.Count > 0)
            .ToDictionary(c => c.Id, c => c.SkillGrants.Select(g => (g.Level, g.Count)).ToList())
            .Should().BeEquivalentTo(new Dictionary<string, List<(int, int)>>
            {
                ["barbarian-2024"] = [(3, 1)],
            });
    }

    [Fact]
    public async Task Classes_ThatGainASkill_HaveALevel1ListToPickItFrom()
    {
        // Act
        var classes = (await ReadAsync<ClassSeedRow>("Classes.json")).Where(c => c.SkillGrants.Count > 0).ToList();

        // Assert - Class.SkillChoiceCountAt counts nothing for a class without one
        classes.Should().NotBeEmpty();
        classes.Should().AllSatisfy(c => c.ProficiencyChoices.Should().NotBeNull(c.Id));
    }

    [Fact]
    public async Task Classes_OfferExpertiseInAnySkillExceptTheRoguesToolsAndTheScholarsList()
    {
        // Arrange
        var skills = Skill.All.Select(s => s.Id).ToList();

        // Act
        var classes = (await ReadAsync<ClassSeedRow>("Classes.json")).Where(c => c.ExpertiseGrants.Count > 0);

        // Assert - every grant of a class offers the same, so Class.ExpertiseChoiceAt can add them up
        foreach (var @class in classes)
        {
            string[] expected = @class.Id switch
            {
                "rogue" => [.. skills, "thieves-tools"],
                "wizard-2024" => ["arcana", "history", "investigation", "medicine", "nature", "religion"],
                _ => [.. skills],
            };

            @class.ExpertiseGrants.Should().AllSatisfy(g => g.Options.Should().BeEquivalentTo(expected), @class.Id);
        }
    }

    [Fact]
    public async Task Subclasses_OnlyTheBooksOnesGiveProficienciesAtTheirLevels()
    {
        // Act
        var subclasses = await ReadAsync<SubclassSeedRow>("Subclasses.json");

        // Assert - no other subclass, in either edition, gives one. "|" is what is picked instead of
        // one known already, "or 1 language" what may be learnt in place of the pick, "*" expertise with it
        subclasses.Where(s => s.ProficiencyGrants.Count > 0)
            .ToDictionary(s => s.Id, s => s.ProficiencyGrants.Select(Describe).Order(StringComparer.Ordinal).ToList())
            .Should().BeEquivalentTo(new Dictionary<string, List<string>>
            {
                ["alchemist"] = ["3: alchemist_supplies | artisan"],
                ["alchemist-2024"] = ["3: alchemist_supplies, herbalism-kit | artisan"],
                ["arcana"] = ["1: arcana"],
                ["arcana-2024"] = ["3: 1 of arcana, history, insight, medicine, persuasion, religion"],
                ["arcane-archer"] = ["3: 1 of arcana, nature"],
                ["arcane-archer-2024"] =
                    ["3: arcana, nature | acrobatics, animal_handling, athletics, history, insight, intimidation, perception, persuasion, survival"],
                ["armorer"] = ["3: heavy-armor", "3: smith_tools | artisan"],
                ["armorer-2024"] = ["3: heavy-armor", "3: smith_tools | artisan"],
                ["artillerist"] = ["3: woodcarver_tools | artisan"],
                ["artillerist-2024"] = ["3: martial-ranged-weapons", "3: woodcarver_tools | artisan"],
                ["assassin"] = ["3: disguise_kit, poisoners_kit"],
                ["assassin-2024"] = ["3: disguise_kit, poisoners_kit"],
                ["banneret-2024"] = ["3: 1 of insight, intimidation, performance, persuasion"],
                ["battle-master"] = ["3: 1 of artisan"],
                ["battle-master-2024"] =
                    ["3: 1 of acrobatics, animal_handling, athletics, history, insight, intimidation, perception, persuasion, survival", "3: 1 of artisan"],
                ["battle-smith"] = ["3: martial-weapons", "3: smith_tools | artisan"],
                ["battle-smith-2024"] = ["3: martial-weapons", "3: smith_tools | artisan"],
                ["bladesinger-2024"] = ["3: 1 of acrobatics, athletics, performance, persuasion", "3: one-handed-martial-melee-weapons"],
                ["bladesinging"] = ["2: light-armor", "2: performance"],
                ["cartographer-2024"] = ["3: calligrapher_supplies, cartographer_tools | artisan"],
                ["cavalier"] = ["3: 1 of animal_handling, history, insight, performance, persuasion or 1 language"],
                ["death"] = ["1: martial-weapons"],
                ["drunken-master"] = ["3: brewer_supplies", "3: performance"],
                ["enchanter-2024"] = ["3: 1 of deception, intimidation, persuasion"],
                ["fey-wanderer"] = ["3: 1 of deception, performance, persuasion"],
                ["fey-wanderer-2024"] = ["3: 1 of deception, performance, persuasion"],
                ["forge"] = ["1: heavy-armor, smith_tools"],
                ["hexblade"] = ["1: martial-weapons, medium-armor, shields"],
                ["kensei"] = ["3: 1 of calligrapher_supplies, painter_supplies"],
                ["knowledge"] = ["1: 2 of arcana, history, nature, religion *"],
                ["knowledge-2024"] = ["3: 1 of artisan", "3: 2 of arcana, history, nature, religion *"],
                ["knowledge-psa"] = ["1: 2 of arcana, history, nature, religion *"],
                ["life"] = ["1: heavy-armor"],
                ["lore"] = ["3: 3 of skill"],
                ["lore-2024"] = ["3: 3 of skill"],
                ["mastermind"] = ["3: disguise_kit, forgery_kit, 1 of dice_set, dragonchess, playing_card_set, three_dragon_ante"],
                ["mercy"] = ["3: herbalism-kit, insight, medicine"],
                ["mercy-2024"] = ["3: herbalism-kit, insight, medicine"],
                ["moon-bard-2024"] = ["3: 1 of animal_handling, insight, medicine, nature, perception, survival"],
                ["nature"] = ["1: 1 of animal_handling, nature, survival", "1: heavy-armor"],
                ["noble-genies-2024"] = ["3: 1 of acrobatics, intimidation, performance, persuasion"],
                ["order"] = ["1: 1 of intimidation, persuasion", "1: heavy-armor"],
                ["peace"] = ["1: 1 of insight, performance, persuasion"],
                ["purple-dragon-knight"] = ["7: persuasion | animal_handling, insight, intimidation, performance *"],
                ["reanimator-2024"] = ["3: alchemist_supplies | artisan"],
                ["rune-knight"] = ["3: smith_tools"],
                ["samurai"] = ["3: 1 of history, insight, performance, persuasion or 1 language"],
                ["scout"] = ["3: nature, survival *"],
                ["solidarity"] = ["1: heavy-armor"],
                ["spirits-2024"] = ["3: playing_card_set"],
                ["strength"] = ["1: 1 of animal_handling, athletics, nature, survival", "1: heavy-armor"],
                ["swords"] = ["3: medium-armor, scimitars"],
                ["tempest"] = ["1: heavy-armor, martial-weapons"],
                ["twilight"] = ["1: heavy-armor, martial-weapons"],
                ["valor"] = ["3: martial-weapons, medium-armor, shields"],
                ["valor-2024"] = ["3: martial-weapons, medium-armor, shields"],
                ["war-domain"] = ["1: heavy-armor, martial-weapons"],
                ["zeal"] = ["1: heavy-armor, martial-weapons"],
            });

        static string Describe(SubclassProficiencyGrant grant)
        {
            var given = grant.ProficiencyIds.Concat(grant.Choice is { } choice ? [$"{choice.Count} of {Options(choice.Options)}"] : []);
            var replaced = grant.ReplacementOptions.Count > 0 ? $" | {Options(grant.ReplacementOptions)}" : string.Empty;
            var language = grant.LanguagesInstead > 0 ? $" or {grant.LanguagesInstead} language" : string.Empty;

            return $"{grant.Level}: {string.Join(", ", given)}{replaced}{language}{(grant.GivesExpertise ? " *" : string.Empty)}";
        }

        // All eighteen skills, or all the artisan's tools, of which the books have seventeen
        static string Options(List<string> ids) =>
            ids.Count == Skill.All.Count && ids.TrueForAll(Skill.IsSkill) ? "skill"
            : ids.Count == 17 && ids.Contains("tinkers-tools") && !ids.Exists(Skill.IsSkill) ? "artisan"
            : string.Join(", ", ids);
    }

    [Fact]
    public async Task Subclasses_OnlyTheBooksOnesGiveLanguagesAtTheirLevels()
    {
        // Act
        var subclasses = await ReadAsync<SubclassSeedRow>("Subclasses.json");

        // Assert - no other subclass, in either edition, gives one; only the Giant's is replaced when known
        subclasses.Where(s => s.LanguageGrants.Count > 0)
            .ToDictionary(s => s.Id, s => s.LanguageGrants.Select(g => (g.Level, string.Join(", ", g.Languages), g.ChoiceCount, g.ReplacedWhenKnown)).ToList())
            .Should().BeEquivalentTo(new Dictionary<string, List<(int, string, int, bool)>>
            {
                ["ascendant-dragon"] = [(3, string.Empty, 1, false)],
                ["banneret-2024"] = [(3, string.Empty, 1, false)],
                ["draconic"] = [(1, "Draconic", 0, false)],
                ["drakewarden"] = [(3, string.Empty, 1, false)],
                ["giant"] = [(3, "Giant", 0, true)],
                ["knowledge"] = [(1, string.Empty, 2, false)],
                ["knowledge-psa"] = [(1, string.Empty, 2, false)],
                ["mastermind"] = [(3, string.Empty, 2, false)],
                ["moon-bard-2024"] = [(3, "Druidic", 0, false)],
                ["rune-knight"] = [(3, "Giant", 0, false)],
                ["shepherd"] = [(2, "Sylvan", 0, false)],
                ["storm"] = [(1, "Primordial", 0, false)],
            });
    }

    [Fact]
    public async Task Subclasses_EveryLanguageTheyNameIsInTheirEditionsHandbook()
    {
        // Act
        var languages = (await ReadAsync<LanguageRow>("Languages.json")).Select(l => (l.Source, l.Name)).ToHashSet();
        var editions = (await ReadAsync<ClassSeedRow>("Classes.json")).ToDictionary(c => c.Id, c => c.Edition);
        var named = (await ReadAsync<SubclassSeedRow>("Subclasses.json"))
            .SelectMany(s => s.LanguageGrants.SelectMany(g => g.Languages).Select(name => (Language.SourceFor(editions[s.ClassId]), name)));

        // Assert
        named.Should().OnlyContain(l => languages.Contains(l));
    }

    [Fact]
    public async Task Classes_EveryLanguageTheyNameIsInTheirEditionsHandbook()
    {
        // Act
        var languages = (await ReadAsync<LanguageRow>("Languages.json")).Select(l => (l.Source, l.Name)).ToHashSet();
        var classes = await ReadAsync<ClassSeedRow>("Classes.json");
        var named = classes.SelectMany(c => c.LanguageGrants.SelectMany(g => g.Languages).Select(name => (Language.SourceFor(c.Edition), name)));

        // Assert - LanguageResolver finds a class's language by its name there, and drops one it doesn't know
        named.Should().OnlyContain(l => languages.Contains(l));
    }

    [Theory]
    // Unarmored Defense: a barbarian may use a shield, a monk may not
    [InlineData("barbarian", 10, "CON", true)]
    [InlineData("barbarian-2024", 10, "CON", true)]
    [InlineData("monk", 10, "WIS", false)]
    [InlineData("monk-2024", 10, "WIS", false)]
    public async Task Class_HasTheBooksUnarmoredArmorClass(string classId, int @base, string abilityId, bool allowsShield)
    {
        // Act
        var @class = await ClassAsync(classId);

        // Assert
        @class.UnarmoredArmorClass.Should().BeEquivalentTo(
            new UnarmoredArmorClass { Base = @base, AbilityId = abilityId, AllowsShield = allowsShield });
    }

    [Theory]
    // Draconic Resilience: 13 + DEX in 2014, 10 + DEX + CHA in 2024
    [InlineData("draconic", 13, null, true)]
    [InlineData("draconic-2024", 10, "CHA", true)]
    // The 2024 College of Dance's Unarmored Defense, only without a shield (Dazzling Footwork)
    [InlineData("dance-2024", 10, "CHA", false)]
    // The Oath of the Noble Genies' Genie's Splendor (FRHoF)
    [InlineData("noble-genies-2024", 10, "CHA", true)]
    public async Task Subclass_HasTheBooksUnarmoredArmorClass(string subclassId, int @base, string? abilityId, bool allowsShield)
    {
        // Act
        var subclass = (await ReadAsync<SubclassSeedRow>("Subclasses.json")).Single(s => s.Id == subclassId);

        // Assert
        subclass.UnarmoredArmorClass.Should().BeEquivalentTo(
            new UnarmoredArmorClass { Base = @base, AbilityId = abilityId, AllowsShield = allowsShield });
    }

    [Fact]
    public async Task ClassesAndSubclasses_OnlyTheBooksOnesHaveAnUnarmoredArmorClass()
    {
        // Act
        var classes = (await ReadAsync<ClassSeedRow>("Classes.json")).Where(c => c.UnarmoredArmorClass != null).Select(c => c.Id);
        var subclasses = (await ReadAsync<SubclassSeedRow>("Subclasses.json")).Where(s => s.UnarmoredArmorClass != null).Select(s => s.Id);

        // Assert - every other sorcerer subclass, and every other class, keeps 10 + DEX
        classes.Should().BeEquivalentTo("barbarian", "barbarian-2024", "monk", "monk-2024");
        subclasses.Should().BeEquivalentTo("draconic", "draconic-2024", "dance-2024", "noble-genies-2024");
    }

    [Theory]
    [InlineData("bard", 3, 10)]
    [InlineData("bard-2024", 3, 10)]
    [InlineData("monk", 1, 27)]
    [InlineData("monk-2024", 1, 27)]
    [InlineData("artificer", 1, 17)]
    [InlineData("artificer-2024", 1, 17)]
    [InlineData("rogue", 0, 0)]
    [InlineData("fighter-2024", 0, 0)]
    public async Task Class_ToolChoices_MatchTheBook(string classId, int count, int options)
    {
        // Act - the monk's artisan's tools or instrument is one pick from both kinds
        var @class = await ClassAsync(classId);

        // Assert
        @class.ToolChoices.Sum(c => c.Count).Should().Be(count);
        @class.ToolChoices.Sum(c => c.Options.Count).Should().Be(options);
    }

    [Fact]
    public async Task Bard_PicksThreeInstruments()
    {
        // Act
        var bard = await ClassAsync("bard");

        // Assert
        bard.ToolChoices.Should().ContainSingle().Which.Options.Should().Contain(["lute", "lyre", "bagpipes"]).And.NotContain("dice_set");
    }

    private sealed record LanguageRow(string Name, string Source);

    private static bool Readable(string hitDie) => HitDieNotation.TryParse(hitDie, out _);

    private static async Task<ClassSeedRow> ClassAsync(string id) =>
        (await ReadAsync<ClassSeedRow>("Classes.json")).Single(c => c.Id == id);

    private static Task<List<T>> ReadAsync<T>(string file) =>
        SeedFile.ReadListAsync<T>(Path.Combine(SeedService.DataPath, file), TestContext.Current.CancellationToken);
}
