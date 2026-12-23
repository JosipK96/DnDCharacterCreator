using System.Text.Json.Nodes;

namespace CharacterCreatorApp.SeedDataGenerator.UnitTests;

/// <summary>
/// A temporary 5etools data folder holding small files written for a test: the importers read
/// the real data from a folder, and the real data stays outside the repository (ADR 0002), so a
/// test gives them hand-written 5etools-shaped files instead. No book text goes in one.
/// </summary>
internal sealed class FiveEToolsFolder : IDisposable
{
    // Names a test's proficiency file uses, as Proficiencies.json names them
    private static readonly (string Id, string Name, string Type)[] ProficiencyList =
    [
        ("acrobatics", "Acrobatics", "skill"),
        ("arcana", "Arcana", "skill"),
        ("athletics", "Athletics", "skill"),
        ("insight", "Insight", "skill"),
        ("perception", "Perception", "skill"),
        ("light-armor", "Light Armor", "armor"),
        ("medium-armor", "Medium Armor", "armor"),
        ("shields", "Shields", "armor"),
        ("simple-weapons", "Simple Weapons", "weapon"),
        ("martial-weapons", "Martial Weapons", "weapon"),
        ("martial-ranged-weapons", "Martial Ranged Weapons", "weapon"),
        ("one-handed-martial-melee-weapons", "One-Handed Martial Melee Weapons", "weapon"),
        ("scimitars", "Scimitars", "weapon"),
        ("longswords", "Longswords", "weapon"),
        ("thieves-tools", "Thieves' Tools", "tool"),
        ("navigators-tools", "Navigator's Tools", "tool"),
        ("smiths-tools", "Smith's Tools", "artisans_tools"),
        ("brewers-supplies", "Brewer's Supplies", "artisans_tools"),
        ("lute", "Lute", "musical-instrument"),
        ("flute", "Flute", "musical-instrument"),
        ("dice-set", "Dice Set", "gaming_set"),
        ("playing-cards", "Playing Card Set", "gaming_set"),
    ];

    public FiveEToolsFolder()
    {
        Root = Directory.CreateTempSubdirectory("fiveetools-").FullName;
    }

    public string Root { get; }

    /// <summary>Every skill in the test's proficiency file, sorted.</summary>
    public static List<string> SkillIds =>
        ProficiencyList.Where(p => p.Type == "skill").Select(p => p.Id).Order(StringComparer.Ordinal).ToList();

    /// <summary>Every skill, tool, instrument and gaming set in the test's proficiency file, sorted.</summary>
    public static List<string> SkillAndToolIds =>
        ProficiencyList.Where(p => p.Type is not ("armor" or "weapon")).Select(p => p.Id).Order(StringComparer.Ordinal).ToList();

    public FiveEToolsFolder With(string relativePath, string json)
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
        return this;
    }

    /// <summary>
    /// The class files ClassImporter reads, every one but class-fighter.json empty: the test's
    /// classes, subclasses and features all go in that one, as the importer pools them anyway.
    /// </summary>
    public FiveEToolsFolder WithClasses(JsonObject classFile)
    {
        foreach (var name in FiveEToolsSource.ClassFileNames)
        {
            With(Path.Combine("class", $"class-{name}.json"), name == "fighter" ? classFile.ToJsonString() : "{}");
        }

        return this;
    }

    public FiveEToolsSource Source() => new(Root);

    /// <summary>The test's proficiency file, read as the generator reads Proficiencies.json.</summary>
    public async Task<ProficiencyIndex> ProficienciesAsync()
    {
        var dataPath = Path.Combine(Root, "seed");
        Directory.CreateDirectory(dataPath);

        var rows = new JsonArray(ProficiencyList.Select(p => (JsonNode)new JsonObject { ["Id"] = p.Id, ["Name"] = p.Name, ["Type"] = p.Type }).ToArray());
        await File.WriteAllTextAsync(Path.Combine(dataPath, "Proficiencies.json"), rows.ToJsonString());

        return await ProficiencyIndex.LoadAsync(dataPath);
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
