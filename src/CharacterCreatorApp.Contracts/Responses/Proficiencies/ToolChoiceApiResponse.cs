namespace CharacterCreatorApp.Contracts.Responses.Proficiencies;

/// <summary>
/// A tool choice the draft owes: OfferedBy (a race, background, class or subclass) lets the player
/// pick Count of Options, which are skills when AreSkills (a Lore bard's three).
/// </summary>
public record ToolChoiceApiResponse(string OfferedBy, int Count, bool AreSkills, List<ProficiencyApiResponse> Options);
