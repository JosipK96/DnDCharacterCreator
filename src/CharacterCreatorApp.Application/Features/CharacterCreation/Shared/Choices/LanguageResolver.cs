using CharacterCreatorApp.Application.ReadModels.Languages;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Characters;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Languages;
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
    /// The names of the picks the race, background, class or subclass gives already: each would be
    /// wasted, since the character knows a language once. The languages step and finalize both refuse them.
    /// </summary>
    public static List<string> FindAlreadyGiven(
        CharacterDraft draft,
        IReadOnlyCollection<string> picks,
        Race race,
        Background background,
        Class @class,
        IReadOnlyCollection<LanguageReadModel> languages)
    {
        var given = ResolveIds(draft.LanguagesGiven(race, background, @class), languages).ToHashSet();

        return languages.Where(l => given.Contains(l.Id) && picks.Contains(l.Id)).Select(l => l.Name).ToList();
    }

    /// <summary>
    /// The names of the rare languages picked when there are more than the class's and subclass's picks
    /// allow (CharacterDraft.RareLanguagePicksAllowed); empty when the count fits and for 2014,
    /// which has no rare ones. The languages step and finalize both refuse them.
    /// </summary>
    public static List<string> FindTooManyRare(
        CharacterDraft draft,
        IReadOnlyCollection<string> picks,
        Race race,
        Background background,
        Class @class,
        IReadOnlyCollection<LanguageReadModel> languages)
    {
        if (!Language.RareTypes(draft.Edition).Any())
        {
            return [];
        }

        var rare = languages
            .Where(l => Language.RareTypes(draft.Edition).Contains(l.Type) && picks.Contains(l.Id))
            .Select(l => l.Name)
            .ToList();

        return rare.Count > draft.RareLanguagePicksAllowed(race, background, @class) ? rare : [];
    }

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
