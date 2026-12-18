using System.Globalization;
using System.Text.RegularExpressions;

using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.SeedDataGenerator;

/// <summary>
/// Reads the armour class a class or subclass feature gives without armour from its text, since
/// 5etools records it nowhere else. The 2014 books write "your AC equals 10 + your Dexterity
/// modifier + your Constitution modifier" (or "13 + your Dexterity modifier"), the 2024 one "your
/// base Armor Class equals 10 plus your Dexterity and Wisdom modifiers". The feature allows a
/// shield unless it says the character must not be wielding one, as a monk's does.
/// </summary>
internal static partial class UnarmoredArmorClassParser
{
    /// <returns>The unarmoured armour class, or null when the text gives none.</returns>
    public static UnarmoredArmorClass? Parse(string featureText)
    {
        var match = Edition2014().Match(featureText) is { Success: true } match2014 ? match2014 : Edition2024().Match(featureText);

        if (!match.Success)
        {
            return null;
        }

        var ability = match.Groups["ability"];

        return new UnarmoredArmorClass
        {
            Base = int.Parse(match.Groups["base"].Value, CultureInfo.InvariantCulture),
            AbilityId = ability.Success ? AbilityScore.Normalize(ability.Value) : null,
            AllowsShield = !NoShield().IsMatch(featureText)
        };
    }

    /// <summary>
    /// Reads a race's natural armour: "your AC is 13 + your Dexterity modifier" (a lizardfolk's, a
    /// thri-kreen's), "your AC is 12 + your Constitution modifier" (a loxodon's, with no Dexterity)
    /// or "a base AC of 17 (your Dexterity modifier doesn't affect this number)" (a tortle's). The
    /// shield is read as for a class: allowed unless the text says otherwise.
    /// </summary>
    /// <returns>The natural armour class, or null when the text gives none.</returns>
    public static UnarmoredArmorClass? ParseRace(string traitText)
    {
        if (FlatRace().Match(traitText) is { Success: true } flat)
        {
            return new UnarmoredArmorClass
            {
                Base = int.Parse(flat.Groups["base"].Value, CultureInfo.InvariantCulture),
                AddsDexterity = false,
                AllowsShield = !NoShield().IsMatch(traitText)
            };
        }

        var match = RaceFormula().Match(traitText);

        if (!match.Success)
        {
            return null;
        }

        var ability = AbilityScore.Normalize(match.Groups["ability"].Value);
        var isDexterity = ability == AbilityScore.DEX.Id;

        return new UnarmoredArmorClass
        {
            Base = int.Parse(match.Groups["base"].Value, CultureInfo.InvariantCulture),
            AbilityId = isDexterity ? null : ability,
            AddsDexterity = isDexterity,
            AllowsShield = !NoShield().IsMatch(traitText)
        };
    }

    /// <summary>The bonus to armour class a race gives on top of any way of working it out ("You gain a +1 bonus to Armor Class"); 0 when none.</summary>
    public static int ParseRaceBonus(string traitText) =>
        RaceBonus().Match(traitText) is { Success: true } match ? int.Parse(match.Groups["bonus"].Value, CultureInfo.InvariantCulture) : 0;

    [GeneratedRegex(@"\b(?:AC|Armor Class) (?:equals|is equal to|is|of) (?<base>\d+) \+ (?:your )?(?<ability>\w+) modifier", RegexOptions.IgnoreCase)]
    private static partial Regex RaceFormula();

    [GeneratedRegex(@"\bbase AC of (?<base>\d+) \(your Dexterity modifier doesn.t affect this number\)", RegexOptions.IgnoreCase)]
    private static partial Regex FlatRace();

    [GeneratedRegex(@"\bYou gain a \+(?<bonus>\d+) bonus to (?:your )?Armor Class\b")]
    private static partial Regex RaceBonus();

    [GeneratedRegex(@"\b(?:AC|Armor Class) equals (?<base>\d+) \+ your Dexterity modifier(?: \+ your (?<ability>\w+) modifier)?", RegexOptions.IgnoreCase)]
    private static partial Regex Edition2014();

    [GeneratedRegex(@"\bArmor Class equals (?<base>\d+) plus your Dexterity and (?<ability>\w+) modifiers", RegexOptions.IgnoreCase)]
    private static partial Regex Edition2024();

    [GeneratedRegex(@"\b(?:not|or) wielding a shield", RegexOptions.IgnoreCase)]
    private static partial Regex NoShield();
}
