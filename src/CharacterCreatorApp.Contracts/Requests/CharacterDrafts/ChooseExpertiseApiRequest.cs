using CharacterCreatorApp.Contracts.Responses.Proficiencies;

namespace CharacterCreatorApp.Contracts.Requests.CharacterDrafts;

/// <summary>One pick for the class and for each feat that gives expertise, as GET expertise-choices lists them.</summary>
public record ChooseExpertiseApiRequest(List<ExpertisePickApiModel> Picks);
