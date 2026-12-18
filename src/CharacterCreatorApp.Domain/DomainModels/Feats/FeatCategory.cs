using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.Domain.DomainModels.Feats;

/// <summary>The feat categories with rules of their own (Feat.Category).</summary>
public static class FeatCategory
{
    public const string FightingStyle = "Fighting Style";

    /// <summary>
    /// The 2024 feat that is the improvement itself. Taking it as a feat would add no points, so
    /// the improvements step's "Ability Scores" mode stands for it.
    /// </summary>
    public const string AbilityScoreImprovementName = "Ability Score Improvement";

    /// <summary>
    /// Whether an improvement may be spent on this feat. A 2014 Fighting Style is a class option
    /// the app keeps as a feat, which no improvement buys; a 2024 one is a feat a character with
    /// the Fighting Style feature may take for one. The Ability Score Improvement feat is the
    /// improvement itself, not something to spend one on.
    /// </summary>
    public static bool CanBeTakenForImprovement(string edition, string? category, string name) =>
        name != AbilityScoreImprovementName && !(category == FightingStyle && edition == RulesEdition.Edition2014);
}
