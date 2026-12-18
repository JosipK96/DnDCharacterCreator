using CharacterCreatorApp.Application.ReadModels.Languages;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Races;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.Shared.Choices;

/// <summary>
/// Turns the ways the seed data names a language into the ids of the character's edition: PHB
/// ones for 2014, XPHB ones for 2024 ("common-xphb"). Race and class languages are display names
/// ("Common"), background and feat languages lower-case names ("goblin", "thieves' cant") with
/// "any" standing for a free choice, and drafts hold ids ("common-phb"). A token that is neither
/// a name nor an id of the edition's languages resolves to nothing: the "any" placeholders, and
/// the few languages some backgrounds name from other books.
/// </summary>
public static class LanguageResolver
{
    /// <summary>
    /// The languages the character knows without picking them, as the data names them: the race's,
    /// the background's and the class's by this level. What is not chosen yet gives none.
    /// </summary>
    public static IEnumerable<string> GivenBy(Race? race, Background? background, Class? @class, int? level) =>
        (race?.RaceLanguages.Select(l => l.Language) ?? [])
            .Concat(background?.NamedLanguages ?? [])
            .Concat(@class != null && level is { } reached ? @class.NamedLanguagesAt(reached) : []);

    public static List<string> ResolveIds(IEnumerable<string> namesOrIds, IReadOnlyCollection<LanguageReadModel> languages)
    {
        var idsByName = languages
            .DistinctBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(l => l.Name, l => l.Id, StringComparer.OrdinalIgnoreCase);

        var knownIds = languages.Select(l => l.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        string? Resolve(string token)
        {
            if (knownIds.TryGetValue(token, out var id))
            {
                return id;
            }

            return idsByName.TryGetValue(token, out var byName) ? byName : null;
        }

        return namesOrIds
            .Select(Resolve)
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
