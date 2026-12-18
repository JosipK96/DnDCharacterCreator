namespace CharacterCreatorApp.Contracts.Responses.Proficiencies;

/// <summary>
/// Expertise the draft owes: OfferedBy (the class or a feat, SourceId its id) lets the player pick
/// Count of Options, which are only what the character is proficient in. None may be picked for two.
/// </summary>
public record ExpertiseChoiceApiResponse(string SourceId, string OfferedBy, int Count, List<ProficiencyApiResponse> Options);
