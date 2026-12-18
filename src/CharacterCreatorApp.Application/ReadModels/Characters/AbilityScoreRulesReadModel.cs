namespace CharacterCreatorApp.Application.ReadModels.Characters;

/// <summary>
/// How a character's base ability scores may be generated, as the domain rules it
/// (<c>AbilityScoreMethod</c>), so the ability scores step keeps no copy of them.
/// </summary>
public sealed class AbilityScoreRulesReadModel
{
    /// <summary>The standard array's six scores, highest first.</summary>
    public List<int> StandardArray { get; init; } = [];

    /// <summary>The points point buy gives to spend.</summary>
    public int PointBuyBudget { get; init; }

    /// <summary>What each score point buy allows costs, by score, lowest first (8 to 15).</summary>
    public Dictionary<int, int> PointBuyCosts { get; init; } = [];
}