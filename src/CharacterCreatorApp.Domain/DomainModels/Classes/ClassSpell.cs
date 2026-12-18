namespace CharacterCreatorApp.Domain.DomainModels.Classes;

/// <summary>A spell a class always has prepared from a character level on, such as a 2024 ranger's Hunter's Mark.</summary>
public sealed class ClassSpell
{
    public required string SpellId { get; set; }

    /// <summary>The character level from which the class gives the spell.</summary>
    public int Level { get; set; }
}
