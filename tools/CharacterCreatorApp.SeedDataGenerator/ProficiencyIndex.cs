using System.Text.RegularExpressions;

using CharacterCreatorApp.Domain.DomainModels.Proficiencies;
using CharacterCreatorApp.Infrastructure.Persistence.Seed;

namespace CharacterCreatorApp.SeedDataGenerator;

/// <summary>
/// Maps 5etools' proficiency names ("light", "thieves' tools", "{@item dagger|phb|daggers}") onto
/// the ids in Proficiencies.json. That file is maintained by hand and the generator only reads
/// it, so an id never changes under a character that has it. A name it cannot place is collected
/// and reported instead of being dropped.
/// </summary>
internal sealed class ProficiencyIndex
{
    // 5etools' short names for the armour and weapon categories
    private static readonly Dictionary<string, string> CategoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["light"] = "Light Armor",
        ["medium"] = "Medium Armor",
        ["heavy"] = "Heavy Armor",
        ["shield"] = "Shields",
        ["shields"] = "Shields",
        ["simple"] = "Simple Weapons",
        ["martial"] = "Martial Weapons",

        // The 2024 Monk and Rogue get part of the martial weapons, described in a sentence
        ["Martial weapons that have the Light property"] = "Light Martial Weapons",
        ["Martial weapons that have the Finesse or Light property"] = "Finesse or Light Martial Weapons",

        // The 2024 Tavern Brawler
        ["improvised"] = "Improvised Weapons",
    };

    // 5etools' kinds of tool, as a key ("anyGamingSet") or a name ("gaming set"), and the type
    // Proficiencies.json gives every tool of that kind
    private static readonly Dictionary<string, string> KindTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["anyArtisansTool"] = "artisans_tools",
        ["artisan's tools"] = "artisans_tools",
        ["anyMusicalInstrument"] = "musical-instrument",
        ["musical instrument"] = "musical-instrument",
        ["anyGamingSet"] = "gaming_set",
        ["gaming set"] = "gaming_set",
    };

    // How a feature's text writes a few of them, where a word of Proficiencies.json's name differs
    private static readonly Dictionary<string, string> TextNames = new(StringComparer.OrdinalIgnoreCase)
    {
        // The 2024 Bladesinger's, the College of Swords's and the 2024 College of Spirits's
        ["Melee Martial weapons that don't have the Two-Handed or Heavy property"] = "One-Handed Martial Melee Weapons",
        ["scimitar"] = "Scimitars",
        ["Gaming Set (playing cards)"] = "Playing Card Set",
    };

    private readonly Dictionary<string, Proficiency> _byName;

    private ProficiencyIndex(IEnumerable<Proficiency> proficiencies)
    {
        _byName = proficiencies.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
    }

    public SortedSet<string> Unknown { get; } = [];

    public IEnumerable<Proficiency> Skills => _byName.Values.Where(p => p.Type == "skill");

    /// <summary>Every skill and every tool, instrument and gaming set: what "any skill or tool" offers.</summary>
    public IEnumerable<Proficiency> SkillsAndTools =>
        _byName.Values.Where(p => p.Type is "skill" or "tool" or "artisans_tools" or "musical-instrument" or "gaming_set");

    /// <summary>Whether a name is a kind of tool ("gaming set") rather than one tool.</summary>
    public static bool IsKind(string name) => KindTypes.ContainsKey(name);

    /// <summary>Every tool of a kind ("anyGamingSet", "musical instrument"), or null when the key is no kind.</summary>
    public List<string>? IdsOfKind(string key) =>
        KindTypes.TryGetValue(key, out var type)
            ? _byName.Values.Where(p => p.Type == type).Select(p => p.Id).Order(StringComparer.Ordinal).ToList()
            : null;

    /// <summary>
    /// The proficiencies a sentence of a feature names ("the disguise kit, the forgery kit"), in id
    /// order. The longest name wins, so "Martial Ranged weapons" are not all martial weapons.
    /// </summary>
    public List<string> IdsNamedIn(string text)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var name in _byName.Keys.Concat(TextNames.Keys).OrderByDescending(n => n.Length))
        {
            var pattern = $@"(?<!\w){Regex.Escape(name)}(?!\w)";

            if (Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase))
            {
                text = Regex.Replace(text, pattern, string.Empty, RegexOptions.IgnoreCase);
                ids.Add(_byName[TextNames.GetValueOrDefault(name, name)].Id);
            }
        }

        return [.. ids];
    }

    public static async Task<ProficiencyIndex> LoadAsync(string dataPath)
    {
        var proficiencies = await SeedFile.ReadListAsync<Proficiency>(Path.Combine(dataPath, "Proficiencies.json"), CancellationToken.None);
        return new ProficiencyIndex(proficiencies);
    }

    /// <summary>The id for a name, or null (and the name is noted) when there is none.</summary>
    public string? IdOf(string name)
    {
        var plain = FiveEToolsMarkup.ToPlainText(name).Trim();

        if (CategoryNames.TryGetValue(plain, out var category))
        {
            plain = category;
        }

        if (_byName.TryGetValue(plain, out var proficiency))
        {
            return proficiency.Id;
        }

        Unknown.Add(plain);
        return null;
    }

    /// <summary>
    /// The id for a key the way races name weapons and tools, "longsword|phb": one item and its
    /// book, where Proficiencies.json names some weapons in the plural ("Longswords").
    /// </summary>
    public string? IdOfItem(string key)
    {
        var name = key.Split('|')[0];

        return _byName.TryGetValue(name + "s", out var plural) && !_byName.ContainsKey(name)
            ? plural.Id
            : IdOf(name);
    }
}
