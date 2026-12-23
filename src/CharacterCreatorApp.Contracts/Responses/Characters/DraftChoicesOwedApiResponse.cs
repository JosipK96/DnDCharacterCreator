namespace CharacterCreatorApp.Contracts.Responses.Characters;

/// <summary>
/// What the draft owes the player to pick, worked out by the server from its race, class,
/// background and level: the improvements by the draft's level, the points one spends on abilities, and the class levels that give
/// them, the race's bonus feats and their category (null for any), the feat the background gives,
/// the languages to pick and those already known by id, how many skills to pick for the class and
/// from which by id, the proficiencies the subclass gives without a pick by id, and the class's hit die size and fixed value. What depends on a choice not
/// made yet is 0, empty or null.
/// </summary>
public record DraftChoicesOwedApiResponse(
    int Improvements,
    int ImprovementPoints,
    List<int> ImprovementLevels,
    int BonusFeats,
    string? BonusFeatCategory,
    string? BackgroundFeatId,
    int Languages,
    List<string> KnownLanguageIds,
    int ClassProficiencies,
    List<string> ClassProficiencyIds,
    List<string> SubclassProficiencyIds,
    int HitDieSize,
    int HitDieFixedValue);
