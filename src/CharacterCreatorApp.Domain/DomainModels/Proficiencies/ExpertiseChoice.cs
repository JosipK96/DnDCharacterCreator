using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.Domain.DomainModels.Proficiencies;

/// <summary>
/// Expertise a class or feat lets the player pick: Count of the Options the character is
/// proficient in, by proficiency id. SourceId is the class's or feat's id, which keeps the picks of
/// each apart (ExpertisePick), and OfferedBy its name.
/// </summary>
public sealed record ExpertiseChoice(string SourceId, string OfferedBy, int Count, IReadOnlyList<string> Options)
{
    /// <summary>What a feat with expertise gives: any skill the character is proficient in (Skill Expert, Prodigy).</summary>
    public static ExpertiseChoice OfFeat(string featId, string featName, int count) =>
        new(featId, featName, count, Skill.All.Select(s => s.Id).ToList());

    /// <summary>Whether these picks fill the choice: Count different ids, every one an option.</summary>
    public bool Allows(IReadOnlyCollection<string> picks) =>
        picks.Count == Count && picks.Distinct().Count() == Count && picks.All(Options.Contains);
}
