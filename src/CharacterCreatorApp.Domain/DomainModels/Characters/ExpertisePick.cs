namespace CharacterCreatorApp.Domain.DomainModels.Characters;

/// <summary>The proficiencies picked for the expertise one class or feat gives (ExpertiseChoice): a rogue's Stealth and Perception.</summary>
public class ExpertisePick
{
    /// <summary>The id of the class or feat that gives the expertise.</summary>
    public required string SourceId { get; set; }

    public List<string> ProficiencyIds { get; set; } = [];
}
