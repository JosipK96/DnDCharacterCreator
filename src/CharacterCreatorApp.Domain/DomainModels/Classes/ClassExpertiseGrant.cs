namespace CharacterCreatorApp.Domain.DomainModels.Classes;

/// <summary>
/// The expertise one class feature gives from a character level on: a rogue's two at level 1 and
/// two more at 6, a 2024 wizard's one from six skills (Scholar).
/// </summary>
public sealed class ClassExpertiseGrant
{
    /// <summary>The character level from which the class gives it.</summary>
    public int Level { get; set; }

    /// <summary>How many proficiencies the player picks.</summary>
    public int Count { get; set; }

    /// <summary>The proficiencies they are picked from, by id, where the character is proficient: the skills, with thieves' tools for a 2014 rogue.</summary>
    public List<string> Options { get; set; } = [];
}
