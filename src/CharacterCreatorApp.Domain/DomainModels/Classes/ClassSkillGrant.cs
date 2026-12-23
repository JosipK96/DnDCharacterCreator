namespace CharacterCreatorApp.Domain.DomainModels.Classes;

/// <summary>
/// More skills a class feature lets the player pick from a character level on, from the class's
/// own list (Class.ProficiencyChoice): a 2024 barbarian's one at level 3 (Primal Knowledge).
/// </summary>
public sealed class ClassSkillGrant
{
    /// <summary>The character level from which the class gives it.</summary>
    public int Level { get; set; }

    /// <summary>How many more skills the player picks.</summary>
    public int Count { get; set; }
}
