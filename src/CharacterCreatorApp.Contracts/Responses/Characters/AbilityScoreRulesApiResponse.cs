namespace CharacterCreatorApp.Contracts.Responses.Characters;

/// <summary>
/// How base ability scores may be generated: the standard array's scores, and point buy's budget
/// and what each score from 8 to 15 costs (the score is the key).
/// </summary>
public record AbilityScoreRulesApiResponse(
    List<int> StandardArray,
    int PointBuyBudget,
    Dictionary<int, int> PointBuyCosts);