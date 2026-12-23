namespace CharacterCreatorApp.Domain.DomainModels.Classes;

/// <summary>
/// The languages one class or subclass feature gives from a character level on: a rogue's Thieves'
/// Cant, the two a 2024 ranger picks at level 2, or both at once, as a 2024 rogue's.
/// </summary>
public sealed class ClassLanguageGrant
{
    /// <summary>The character level from which it gives them.</summary>
    public int Level { get; set; }

    /// <summary>The languages the feature names, by display name ("Druidic"), as a race's are.</summary>
    public List<string> Languages { get; set; } = [];

    /// <summary>How many more the player picks.</summary>
    public int ChoiceCount { get; set; }

    /// <summary>
    /// Whether the player picks another in place of each of Languages the race, background or class
    /// gives already: a Path of the Giant barbarian who knows Giant.
    /// </summary>
    public bool ReplacedWhenKnown { get; set; }
}
