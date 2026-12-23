using System.Text.Json.Nodes;

using CharacterCreatorApp.Domain.ValueObjects;

using FluentAssertions;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>
/// The class files as 5etools writes them, cut down to what each rule reads. Classes are PHB
/// (2014) or XPHB (2024), the books' editions in the real data, since SourceBooks keeps one per book.
/// </summary>
[Collection(ImporterRun.Name)]
public sealed class ClassImporterTests : IDisposable
{
    private readonly FiveEToolsFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Import_SubclassLevel_IsTheFirstFeatureThatGainsTheSubclass(int level)
    {
        // Arrange - a cleric chooses at 1, a wizard at 2, most classes at 3
        var @class = Class("Testclass", subclassAt: level);
        @class["classFeatures"]!.AsArray().Add(Gains("Testclass", level + 4));
        var import = await ImportAsync(File([@class], features: [Feature("Path", "Testclass", level)]));

        // Act
        var row = import.Classes.Single();

        // Assert - a later "subclass feature" is the subclass's own rows, not a choice
        row.SubclassLevel.Should().Be(level);
        import.Features.Should().ContainSingle().Which.Id.Should().Be($"testclass-{level}-path");
    }

    [Fact]
    public async Task Import_A2014Class_ReadsItsDieSavesAndProficiencies()
    {
        // Arrange
        var @class = Class("Testclass");
        @class["hd"] = Node("""{"number": 1, "faces": 10}""");
        @class["proficiency"] = Node("""["str", "con"]""");
        @class["startingProficiencies"] = Node("""
            {
                "armor": ["light", {"proficiency": "shield", "full": "shields"}],
                "weapons": ["simple", "martial", {"proficiency": "firearms", "optional": true}],
                "toolProficiencies": [{"thieves' tools": true}],
                "skills": [{"choose": {"from": ["athletics", "acrobatics", "insight"], "count": 2}}]
            }
            """);

        // Act
        var row = (await ImportAsync(File([@class]))).Classes.Single();

        // Assert - an optional weapon is a variant rule (the Artificer's firearms) and left out
        row.Id.Should().Be("testclass");
        row.Name.Should().Be("Testclass");
        row.Edition.Should().Be(RulesEdition.Edition2014);
        row.Source.Should().Be("PHB");
        row.HitDie.Should().Be("1d10");
        row.SavingThrowAbilityIds.Should().Equal("STR", "CON");
        row.ProficiencyIds.Should().Equal("light-armor", "shields", "simple-weapons", "martial-weapons", "thieves-tools");
        row.ProficiencyChoices.Should().BeEquivalentTo(new { Type = "skills", Count = 2, Options = new[] { "athletics", "acrobatics", "insight" } });
        row.ToolChoices.Should().BeEmpty();
        row.Spellcasting.Should().BeNull();
        row.SpellProgression.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_AnySkills_AreThatManyOfEverySkill()
    {
        // Arrange - a bard's any three
        var @class = Class("Testclass");
        @class["startingProficiencies"] = Node("""{"skills": [{"any": 3}]}""");

        // Act
        var row = (await ImportAsync(File([@class]))).Classes.Single();

        // Assert
        row.ProficiencyChoices.Should().BeEquivalentTo(new { Type = "skills", Count = 3, Options = FiveEToolsFolder.SkillIds });
    }

    [Fact]
    public async Task Import_AToolPick_IsAToolChoice()
    {
        // Arrange - a bard's three instruments
        var @class = Class("Testclass");
        @class["startingProficiencies"] = Node("""{"toolProficiencies": [{"anyMusicalInstrument": 3}]}""");

        // Act
        var row = (await ImportAsync(File([@class]))).Classes.Single();

        // Assert
        row.ToolChoices.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Count = 3, Options = new[] { "flute", "lute" } });
        row.ProficiencyIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_TwoToolEntries_AreOnePickFromBoth()
    {
        // Arrange - a monk's artisan's tools or instrument
        var @class = Class("Testclass");
        @class["startingProficiencies"] = Node("""{"toolProficiencies": [{"anyArtisansTool": 1}, {"anyMusicalInstrument": 1}]}""");

        // Act
        var row = (await ImportAsync(File([@class]))).Classes.Single();

        // Assert
        row.ToolChoices.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Count = 1, Options = new[] { "brewers-supplies", "flute", "lute", "smiths-tools" } });
    }

    [Theory]
    [InlineData("""[{"anyArtisansTool": 1}, {"anyMusicalInstrument": 2}]""")]
    [InlineData("""[{"vehicles (land)": 1}]""")]
    public async Task Import_ToolProficienciesItCannotRead_Throws(string tools)
    {
        // Arrange
        var @class = Class("Testclass");
        @class["startingProficiencies"] = Node($$"""{"toolProficiencies": {{tools}}}""");

        // Act
        var act = () => ImportAsync(File([@class]));

        // Assert - a class's tools are part of every character of it, so the run stops
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Class tool proficienc*the generator cannot read*");
    }

    [Fact]
    public async Task Import_AsiLevels_AreEveryAbilityScoreImprovementAndThe2024EpicBoon()
    {
        // Arrange
        var @class = Class("Testclass", source: "XPHB");
        @class["classFeatures"]!.AsArray().Add("Ability Score Improvement|Testclass|XPHB|8");
        @class["classFeatures"]!.AsArray().Add("Ability Score Improvement|Testclass|XPHB|4");
        @class["featProgression"] = Node("""[{"name": "Epic Boon", "category": ["EB"], "progression": {"19": 1}}, {"name": "Fighting Style", "category": ["FS"], "progression": {"1": 1}}]""");
        var features = new[] { Feature("Ability Score Improvement", "Testclass", 4, "XPHB"), Feature("Ability Score Improvement", "Testclass", 8, "XPHB") };

        // Act
        var row = (await ImportAsync(File([@class], features: features), RulesEdition.Edition2024)).Classes.Single();

        // Assert
        row.Id.Should().Be("testclass-2024");
        row.AsiLevels.Should().Equal(4, 8, 19);
    }

    [Theory]
    [InlineData(RulesEdition.Edition2014, "testclass")]
    [InlineData(RulesEdition.Edition2024, "testclass-2024")]
    public async Task Import_OneEdition_TakesOnlyThatEditionsClasses(string edition, string expectedId)
    {
        // Arrange
        var file = File([Class("Testclass"), Class("Testclass", source: "XPHB")]);

        // Act
        var import = await ImportAsync(file, edition);

        // Assert
        import.Classes.Select(c => c.Id).Should().Equal(expectedId);
    }

    [Fact]
    public async Task Import_AFeatureTheClassListsButTheDataLacks_IsNoted()
    {
        // Arrange
        var @class = Class("Testclass");
        @class["classFeatures"]!.AsArray().Add("Second Wind|Testclass||1");

        // Act
        var importer = new ClassImporter(_folder.WithClasses(File([@class])).Source(), await _folder.ProficienciesAsync());
        var import = importer.Import(RulesEdition.Edition2014);

        // Assert
        import.Features.Should().BeEmpty();
        importer.MissingFeatures.Should().Contain("testclass: Second Wind|Testclass||1");
    }

    [Fact]
    public async Task Import_ATashasOptionalFeature_IsLeftOutAndNoted()
    {
        // Arrange
        var @class = Class("Testclass");
        @class["classFeatures"]!.AsArray().Add("Martial Versatility|Testclass||4");
        var variant = Feature("Martial Versatility", "Testclass", 4);
        variant["isClassFeatureVariant"] = true;

        // Act
        var importer = new ClassImporter(_folder.WithClasses(File([@class], features: [variant])).Source(), await _folder.ProficienciesAsync());
        var import = importer.Import(RulesEdition.Edition2014);

        // Assert
        import.Features.Should().BeEmpty();
        importer.SkippedVariants.Should().Equal("testclass: Martial Versatility");
    }

    [Fact]
    public async Task Import_FeaturesThatGiveLanguages_AreReadFromTheirTextWithTheirLevels()
    {
        // Arrange - a class language with a pick at 1, two more picks at 2, and a feature with none
        var @class = Class("Testclass");
        @class["classFeatures"]!.AsArray().Add("Secret Talk|Testclass||1");
        @class["classFeatures"]!.AsArray().Add("Traveller|Testclass||2");
        @class["classFeatures"]!.AsArray().Add("Plain Feature|Testclass||2");
        var secret = Feature("Secret Talk", "Testclass", 1);
        secret["entries"] = Node("""["You know Thieves' Cant and one other language of your choice."]""");
        var traveller = Feature("Traveller", "Testclass", 2);
        traveller["entries"] = Node("""["You know two languages of your choice."]""");

        // Act
        var row = (await ImportAsync(File([@class], features: [secret, traveller, Feature("Plain Feature", "Testclass", 2)]))).Classes.Single();

        // Assert
        row.LanguageGrants.Should().BeEquivalentTo(
            [
                new { Level = 1, Languages = new[] { "Thieves' Cant" }, ChoiceCount = 1 },
                new { Level = 2, Languages = System.Array.Empty<string>(), ChoiceCount = 2 },
            ]);
    }

    [Fact]
    public async Task Import_FeaturesThatGiveExpertise_AreReadFromTheirTextWithTheirLevels()
    {
        // Arrange
        var @class = Class("Testclass");
        @class["classFeatures"]!.AsArray().Add("Expertise|Testclass||1");
        @class["classFeatures"]!.AsArray().Add("Plain Feature|Testclass||2");
        var expertise = Feature("Expertise", "Testclass", 1);
        expertise["entries"] = Node("""["You gain Expertise in two of your skill proficiencies of your choice."]""");

        // Act
        var row = (await ImportAsync(File([@class], features: [expertise, Feature("Plain Feature", "Testclass", 2)]))).Classes.Single();

        // Assert
        row.ExpertiseGrants.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Level = 1, Count = 2 });
    }

    [Fact]
    public async Task Import_AFeature_IsDescribedByItsSrdTextOrItsBookReference()
    {
        // Arrange
        var @class = Class("Testclass");
        @class["classFeatures"]!.AsArray().Add("Open Feature|Testclass||1");
        @class["classFeatures"]!.AsArray().Add("Closed Feature|Testclass||2");
        var open = Feature("Open Feature", "Testclass", 1);
        open["srd"] = true;
        var closed = Feature("Closed Feature", "Testclass", 2);
        closed["page"] = 70;

        // Act
        var features = (await ImportAsync(File([@class], features: [open, closed]))).Features;

        // Assert - only SRD text may be published
        features.Should().BeEquivalentTo(
            [
                new { Id = "testclass-1-open-feature", Name = "Open Feature", Level = 1, ClassId = "testclass", Type = "class", Description = "Invented text for a test." },
                new { Id = "testclass-2-closed-feature", Name = "Closed Feature", Level = 2, ClassId = "testclass", Type = "class", Description = "See Player's Handbook (2014), page 70." },
            ]);
    }

    [Fact]
    public async Task Import_A2014Wizard_CastsFromItsSpellbookAndPreparesItsLevelPlusModifier()
    {
        // Arrange
        var @class = Class("Testclass");
        @class["spellcastingAbility"] = "int";
        @class["preparedSpells"] = "<$level$> + <$int_mod$>";
        @class["cantripProgression"] = Node("[3, 3, 3]");
        @class["spellsKnownProgressionFixed"] = Node("[6, 2, 2]");
        @class["classTableGroups"] = Node("""[{"rowsSpellProgression": [[2, 0], [3, 0], [4, 2]]}]""");

        // Act
        var row = (await ImportAsync(File([@class]))).Classes.Single();

        // Assert - a wizard picks six spells for its book, and two more each level
        row.Spellcasting.Should().BeEquivalentTo(new { Ability = "Intelligence", IsPreparedCaster = true, PreparedSpellsLevelDivisor = 1 });
        row.SpellProgression.Should().BeEquivalentTo(
            [
                new { Level = 1, CantripsKnown = 3, SpellsKnown = 6, MaxSpellLevel = 1, SpellSlots = new[] { 2 }, PactMagicSlots = 0 },
                new { Level = 2, CantripsKnown = 3, SpellsKnown = 8, MaxSpellLevel = 1, SpellSlots = new[] { 3 }, PactMagicSlots = 0 },
                new { Level = 3, CantripsKnown = 3, SpellsKnown = 10, MaxSpellLevel = 2, SpellSlots = new[] { 4, 2 }, PactMagicSlots = 0 },
            ]);
    }

    [Fact]
    public async Task Import_A2014HalfCaster_HasNoRowBeforeItsFirstSlot()
    {
        // Arrange - a 2014 paladin prepares half its level plus its modifier, from level 2
        var @class = Class("Testclass");
        @class["spellcastingAbility"] = "cha";
        @class["preparedSpells"] = "<$level$> / 2 + <$cha_mod$>";
        @class["classTableGroups"] = Node("""[{"rowsSpellProgression": [[0], [2]]}]""");

        // Act
        var row = (await ImportAsync(File([@class]))).Classes.Single();

        // Assert
        row.Spellcasting.Should().BeEquivalentTo(new { Ability = "Charisma", IsPreparedCaster = true, PreparedSpellsLevelDivisor = 2 });
        row.SpellProgression.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Level = 2, SpellsKnown = 0, SpellSlots = new[] { 2 } });
    }

    [Fact]
    public async Task Import_A2014CasterWithSpellsKnown_IsNoPreparedCaster()
    {
        // Arrange - a sorcerer
        var @class = Class("Testclass");
        @class["spellcastingAbility"] = "cha";
        @class["cantripProgression"] = Node("[4]");
        @class["spellsKnownProgression"] = Node("[2]");
        @class["classTableGroups"] = Node("""[{"rowsSpellProgression": [[2]]}]""");

        // Act
        var row = (await ImportAsync(File([@class]))).Classes.Single();

        // Assert
        row.Spellcasting.Should().BeEquivalentTo(new { Ability = "Charisma", IsPreparedCaster = false, PreparedSpellsLevelDivisor = (int?)null });
        row.SpellProgression.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Level = 1, CantripsKnown = 4, SpellsKnown = 2 });
    }

    [Fact]
    public async Task Import_A2024Caster_PreparesWhatItsTableSays()
    {
        // Arrange
        var @class = Class("Testclass", source: "XPHB");
        @class["spellcastingAbility"] = "wis";
        @class["preparedSpellsProgression"] = Node("[4]");
        @class["classTableGroups"] = Node("""[{"rowsSpellProgression": [[2]]}]""");

        // Act
        var row = (await ImportAsync(File([@class]), RulesEdition.Edition2024)).Classes.Single();

        // Assert
        row.Spellcasting.Should().BeEquivalentTo(new { Ability = "Wisdom", IsPreparedCaster = true, PreparedSpellsLevelDivisor = (int?)null });
        row.SpellProgression.Should().ContainSingle().Which.SpellsKnown.Should().Be(4);
    }

    [Fact]
    public async Task Import_ASubclass_IsItsFeaturesAfterItsIntroduction()
    {
        // Arrange
        var subclass = Subclass("Champion Path", "Champion", "Testclass");
        subclass["subclassFeatures"] = Node("""["Champion Path|Testclass||Champion||3", "Remarkable Athlete|Testclass||Champion||7"]""");
        var introduction = SubclassFeature("Champion Path", "Champion", "Testclass", 3);
        introduction["entries"]!.AsArray().Add(Node("""{"type": "refSubclassFeature", "subclassFeature": "Improved Critical|Testclass||Champion||3"}"""));
        introduction["entries"]!.AsArray().Add(Node("""{"type": "refSubclassFeature", "subclassFeature": "Missing Feature|Testclass||Champion||3"}"""));
        var subclassFeatures = new[] { introduction, SubclassFeature("Improved Critical", "Champion", "Testclass", 3), SubclassFeature("Remarkable Athlete", "Champion", "Testclass", 7) };

        // Act
        var importer = new ClassImporter(
            _folder.WithClasses(File([Class("Testclass")], [subclass], subclassFeatures: subclassFeatures)).Source(),
            await _folder.ProficienciesAsync());
        var import = importer.Import(RulesEdition.Edition2014);

        // Assert - the introduction only names the features gained at its level
        import.Subclasses.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Id = "champion", Name = "Champion Path", ClassId = "testclass", Source = "PHB", SpellcastingAbility = (string?)null, SpellListClassId = (string?)null });
        import.Features.Select(f => (f.Id, f.SubclassId, f.Type, f.Level)).Should().Equal(
            ("champion-3-improved-critical", "champion", "subclass", 3),
            ("champion-7-remarkable-athlete", "champion", "subclass", 7));
        import.SubclassData.Keys.Should().Equal("champion");
        importer.MissingFeatures.Should().Contain("champion: Missing Feature|Testclass||Champion||3");
    }

    [Fact]
    public async Task Import_SubclassesOfTheSameNameInTwoClasses_HaveTheClassInTheirIds()
    {
        // Arrange - a Way of Shadow monk and a Shadow Magic sorcerer
        var file = File(
            [Class("Monk"), Class("Sorcerer")],
            [Subclass("Way of Shadow", "Shadow", "Monk"), Subclass("Shadow Magic", "Shadow", "Sorcerer"), Subclass("Open Hand", "Open Hand", "Monk")]);

        // Act
        var import = await ImportAsync(file);

        // Assert
        import.Subclasses.Select(s => s.Id).Should().BeEquivalentTo("open-hand", "shadow-monk", "shadow-sorcerer");
    }

    [Fact]
    public async Task Import_SubclassIds_HaveTheirOverridesAndA2024Suffix()
    {
        // Arrange - the Wizard's War Magic had "war" before the Cleric's War Domain
        var file = File(
            [Class("Wizard", source: "XPHB"), Class("Cleric", source: "XPHB")],
            [Subclass("War Magic", "War", "Wizard", "XPHB"), Subclass("War Domain", "War", "Cleric", "XPHB")]);

        // Act
        var import = await ImportAsync(file, RulesEdition.Edition2024);

        // Assert
        import.Subclasses.Select(s => (s.Id, s.ClassId)).Should().BeEquivalentTo(
            [("war-2024", "wizard-2024"), ("war-domain-2024", "cleric-2024")]);
    }

    [Fact]
    public async Task Import_ASubclassCopiedOntoThe2024Class_IsLeftOut()
    {
        // Arrange - 5etools repeats every 2014 subclass under the 2024 class
        var copy = Subclass("Champion", "Champion", "Testclass", "XPHB");
        copy["_copy"] = Node("""{"name": "Champion", "source": "PHB"}""");

        // Act
        var import = await ImportAsync(File([Class("Testclass", source: "XPHB")], [copy, Subclass("Brute", "Brute", "Testclass", "XPHB")]), RulesEdition.Edition2024);

        // Assert
        import.Subclasses.Select(s => s.Id).Should().Equal("brute-2024");
    }

    [Fact]
    public async Task Import_TwoSubclassesOneIdInOneClass_Throws()
    {
        // Arrange
        var file = File([Class("Testclass")], [Subclass("Brute", "Brute", "Testclass"), Subclass("Brute (Variant)", "Brute (Variant)", "Testclass")]);

        // Act
        var act = () => ImportAsync(file);

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("Subclass ids used twice: brute*");
    }

    [Fact]
    public async Task Import_SubclassFeaturesThatGiveProficienciesAndLanguages_AreReadFromTheirTextWithTheirLevels()
    {
        // Arrange - the class's own skills are what "available to Testclasses" means
        var @class = Class("Testclass");
        @class["startingProficiencies"] = Node("""{"skills": [{"choose": {"from": ["athletics", "insight"], "count": 1}}]}""");
        var subclass = Subclass("Guard", "Guard", "Testclass");
        subclass["subclassFeatures"] = Node("""["Drill|Testclass||Guard||3", "Plain Feature|Testclass||Guard||6", "Envoy|Testclass||Guard||7"]""");
        var drill = SubclassFeature("Drill", "Guard", "Testclass", 3);
        drill["entries"] = Node("""["You gain proficiency with shields. You learn to speak, read, and write Giant."]""");
        var envoy = SubclassFeature("Envoy", "Guard", "Testclass", 7);
        envoy["entries"] = Node("""["You gain proficiency in one skill of your choice from the skills available to Testclasses at level 1."]""");
        var plain = SubclassFeature("Plain Feature", "Guard", "Testclass", 6);

        // Act
        var importer = new ClassImporter(
            _folder.WithClasses(File([@class], [subclass], subclassFeatures: [drill, plain, envoy])).Source(), await _folder.ProficienciesAsync());
        var row = importer.Import(RulesEdition.Edition2014).Subclasses.Single();

        // Assert
        row.ProficiencyGrants.Select(g => (g.Level, string.Join(',', g.ProficiencyIds), g.Choice?.Count))
            .Should().Equal((3, "shields", null), (7, string.Empty, 1));
        row.ProficiencyGrants[1].Choice!.Options.Should().Equal("athletics", "insight");
        row.LanguageGrants.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Level = 3, Languages = new[] { "Giant" }, ChoiceCount = 0, ReplacedWhenKnown = false });
        importer.UnreadProficiencies.Should().BeEmpty();
    }

    [Fact]
    public async Task Import_ACastingSubclass_HasItsAbilityTableAndClassList()
    {
        // Arrange - an Eldritch Knight casts from the Wizard's list
        var subclass = Subclass("Eldritch Knight", "Eldritch Knight", "Testclass");
        subclass["casterProgression"] = "1/3";
        subclass["spellcastingAbility"] = "int";
        subclass["cantripProgression"] = Node("[0, 0, 2]");
        subclass["spellsKnownProgression"] = Node("[0, 0, 3]");
        subclass["subclassTableGroups"] = Node("""[{"rowsSpellProgression": [[0], [0], [2]]}]""");
        subclass["additionalSpells"] = Node("""[{"expanded": {"s1": [{"all": "level=1|class=Wizard"}]}}]""");

        // Act
        var row = (await ImportAsync(File([Class("Testclass")], [subclass]))).Subclasses.Single();

        // Assert
        row.SpellcastingAbility.Should().Be("Intelligence");
        row.SpellListClassId.Should().Be("wizard");
        row.SpellProgression.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Level = 3, CantripsKnown = 2, SpellsKnown = 3, SpellSlots = new[] { 2 } });
    }

    [Fact]
    public async Task Import_ASubclassWithAProgressionButNoSpellcastingAbility_DoesNotCast()
    {
        // Arrange - the Arcane Archer has an ability for its shots but no spells
        var subclass = Subclass("Arcane Archer", "Arcane Archer", "Testclass");
        subclass["casterProgression"] = "1/3";

        // Act
        var row = (await ImportAsync(File([Class("Testclass")], [subclass]))).Subclasses.Single();

        // Assert
        row.SpellcastingAbility.Should().BeNull();
        row.SpellProgression.Should().BeEmpty();
    }

    private async Task<ClassImport> ImportAsync(JsonObject classFile, string edition = RulesEdition.Edition2014) =>
        new ClassImporter(_folder.WithClasses(classFile).Source(), await _folder.ProficienciesAsync()).Import(edition);

    // "Archetype|Testclass||3": the feature where the subclass is chosen; a PHB class leaves its source empty
    private static JsonObject Class(string name, string source = "PHB", int subclassAt = 3) => Parse($$"""
        {
            "name": "{{name}}",
            "source": "{{source}}",
            "edition": "{{(source == "PHB" ? "classic" : "one")}}",
            "hd": {"number": 1, "faces": 8},
            "proficiency": ["wis"],
            "classFeatures": [{{Gains(name, subclassAt, source).ToJsonString()}}]
        }
        """);

    private static JsonObject Gains(string className, int level, string source = "PHB") =>
        new() { ["classFeature"] = $"Path|{className}|{(source == "PHB" ? string.Empty : source)}|{level}", ["gainSubclassFeature"] = true };

    private static JsonObject Feature(string name, string className, int level, string source = "PHB") => Parse($$"""
        {"name": "{{name}}", "className": "{{className}}", "classSource": "{{source}}", "level": {{level}}, "source": "{{source}}", "entries": ["Invented text for a test."]}
        """);

    private static JsonObject Subclass(string name, string shortName, string className, string source = "PHB") => Parse($$"""
        {"name": "{{name}}", "shortName": "{{shortName}}", "source": "{{source}}", "className": "{{className}}", "classSource": "{{source}}", "subclassFeatures": []}
        """);

    private static JsonObject SubclassFeature(string name, string shortName, string className, int level) => Parse($$"""
        {
            "name": "{{name}}", "className": "{{className}}", "classSource": "PHB", "subclassShortName": "{{shortName}}",
            "subclassSource": "PHB", "level": {{level}}, "source": "PHB", "entries": ["Invented text for a test."]
        }
        """);

    private static JsonObject File(
        IEnumerable<JsonObject> classes,
        IEnumerable<JsonObject>? subclasses = null,
        IEnumerable<JsonObject>? features = null,
        IEnumerable<JsonObject>? subclassFeatures = null) => new()
    {
        ["class"] = Array(classes),
        ["subclass"] = Array(subclasses ?? []),
        ["classFeature"] = Array(features ?? []),
        ["subclassFeature"] = Array(subclassFeatures ?? []),
    };

    private static JsonArray Array(IEnumerable<JsonObject> items) => new(items.Select(i => (JsonNode)i.DeepClone()).ToArray());

    private static JsonObject Parse(string json) => JsonNode.Parse(json)!.AsObject();

    private static JsonNode Node(string json) => JsonNode.Parse(json)!;
}
