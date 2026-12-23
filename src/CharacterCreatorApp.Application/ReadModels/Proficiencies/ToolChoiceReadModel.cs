namespace CharacterCreatorApp.Application.ReadModels.Proficiencies;

/// <summary>One tool choice a draft owes, or a subclass's skill choice: what offers it, how many to pick, and what to pick from.</summary>
public sealed class ToolChoiceReadModel
{
    public required string OfferedBy { get; init; }
    public int Count { get; init; }

    /// <summary>Whether the options are skills (a Lore bard's three) and not tools.</summary>
    public bool AreSkills { get; init; }

    public List<ProficiencyReadModel> Options { get; init; } = [];
}
