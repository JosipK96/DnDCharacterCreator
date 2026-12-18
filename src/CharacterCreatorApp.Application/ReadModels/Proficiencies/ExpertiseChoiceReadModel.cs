namespace CharacterCreatorApp.Application.ReadModels.Proficiencies;

/// <summary>Expertise the draft owes: OfferedBy (the class or a feat, SourceId its id) lets the player pick Count of Options.</summary>
public class ExpertiseChoiceReadModel
{
    public required string SourceId { get; set; }
    public required string OfferedBy { get; set; }
    public int Count { get; set; }

    /// <summary>What it may be picked from, by name: only what the character is proficient in.</summary>
    public List<ProficiencyReadModel> Options { get; set; } = [];
}
