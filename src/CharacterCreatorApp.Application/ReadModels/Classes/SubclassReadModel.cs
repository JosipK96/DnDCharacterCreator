namespace CharacterCreatorApp.Application.ReadModels.Classes;

public sealed class SubclassReadModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ClassId { get; init; }

    /// <summary>The code of the book it comes from ("PHB", "XGE").</summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>A class whose whole spell list the subclass picks from, such as the Wizard's for an Eldritch Knight.</summary>
    public string? SpellListClassId { get; init; }

    public List<SpellProgressionReadModel> SpellProgression { get; init; } = [];

    /// <summary>The level from which a Cavalier or Samurai may learn a language in place of its skill; null for a subclass that offers none.</summary>
    public int? LanguageInsteadOfSkillLevel { get; init; }
}
