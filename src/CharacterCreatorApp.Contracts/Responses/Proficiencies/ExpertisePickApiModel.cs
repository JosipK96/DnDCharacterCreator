namespace CharacterCreatorApp.Contracts.Responses.Proficiencies;

/// <summary>The proficiencies picked for the expertise of one class or feat: SourceId is its id, as GET expertise-choices names it.</summary>
public class ExpertisePickApiModel
{
    public required string SourceId { get; set; }
    public List<string> ProficiencyIds { get; set; } = [];
}
