using CharacterCreatorApp.Contracts.Responses.Proficiencies;

namespace CharacterCreatorApp.Client.Pages.CharacterCreation.Components.Improvements;

/// <summary>
/// The expertise one class or feat lets the player pick, as the API says, and the picks so far, one
/// entry per pick and null where none is made yet.
/// </summary>
public sealed class ExpertiseSlot
{
    public required ExpertiseChoiceApiResponse Choice { get; init; }

    public required List<string?> Picks { get; init; }

    public bool IsComplete => Picks.TrueForAll(id => !string.IsNullOrEmpty(id));

    /// <summary>
    /// A slot per choice, each with what was picked for its class or feat before, less a pick the
    /// choice no longer offers: the skill came with a feat the player has put back.
    /// </summary>
    public static List<ExpertiseSlot> Restore(
        IEnumerable<ExpertiseChoiceApiResponse> choices, IReadOnlyCollection<ExpertisePickApiModel> picked) =>
        choices.Select(choice =>
        {
            var kept = (picked.FirstOrDefault(p => p.SourceId == choice.SourceId)?.ProficiencyIds ?? [])
                .Where(id => choice.Options.Exists(o => o.Id == id))
                .ToList();

            return new ExpertiseSlot
            {
                Choice = choice,
                Picks = Enumerable.Range(0, choice.Count).Select(i => kept.ElementAtOrDefault(i)).ToList(),
            };
        }).ToList();

    /// <summary>The picks made so far, as the step saves them and as <see cref="Restore"/> takes them back.</summary>
    public ExpertisePickApiModel ToPick() =>
        new() { SourceId = Choice.SourceId, ProficiencyIds = [.. Picks.OfType<string>()] };
}
