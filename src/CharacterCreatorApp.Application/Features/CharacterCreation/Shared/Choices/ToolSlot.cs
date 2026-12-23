using CharacterCreatorApp.Domain.DomainModels.Proficiencies;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;

/// <summary>
/// A tool or skill choice and the name of the race, background, class or subclass that offers it,
/// with whether the picks come with expertise (a Knowledge cleric's two skills).
/// </summary>
public sealed record ToolSlot(string Name, ToolChoice Choice, bool GivesExpertise = false);
