using CharacterCreatorApp.Application.ReadModels.Feats;
using CharacterCreatorApp.Domain.DomainModels.Characters;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;

/// <summary>
/// The expertise feats give without a pick of the expertise step: the skills a feat names (Boon of
/// Terror's Intimidation), and the skill the 2024 Keen Mind or Observant lets the player pick when the
/// character is proficient in it already. The review step, the sheet, the expertise picks and finalize
/// all take it from here, so a skill with it cannot be picked for expertise again.
/// </summary>
public static class FeatExpertise
{
    /// <summary>
    /// The skill ids the feats give expertise in. <paramref name="sources"/> is every proficiency the
    /// character has, one entry per source (CharacterBuilder.ProficiencySources): a skill a feat's pick
    /// is for, and that a second source has, is a skill the character was proficient in already.
    /// </summary>
    public static List<string> Given(
        IEnumerable<FeatReadModel> feats, IEnumerable<FeatProficiencyPick> picks, IReadOnlyCollection<string> sources)
    {
        var featsById = feats.DistinctBy(f => f.Id).ToDictionary(f => f.Id);

        var whenProficient = picks
            .Where(pick => featsById.GetValueOrDefault(pick.FeatId)?.Choice is { ExpertiseWhenProficient: true })
            .SelectMany(pick => pick.ProficiencyIds)
            .Where(id => sources.Count(source => source == id) > 1);

        return featsById.Values
            .SelectMany(f => f.GrantedExpertiseIds)
            .Concat(whenProficient)
            .Distinct()
            .ToList();
    }

    /// <summary>The feats whose skill pick may be one the character is proficient in already.</summary>
    public static HashSet<string> WhenProficientFeatIds(IEnumerable<FeatReadModel> feats) =>
        feats.Where(f => f.Choice is { ExpertiseWhenProficient: true }).Select(f => f.Id).ToHashSet();
}
