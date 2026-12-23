using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Application.Persistence;
using CharacterCreatorApp.Application.ReadModels.Languages;
using CharacterCreatorApp.Domain.Common.Results;
using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.Application.Features.Lookup.GetLanguages;

public class GetLanguagesQueryHandler(ILanguageRepository languageRepository)
    : IQueryHandler<GetLanguagesQuery, Response<List<LanguageReadModel>>>
{
    private readonly ILanguageRepository _languageRepository = languageRepository;

    // The list the language step offers, so it has to be the same set ChooseLanguages accepts
    public async Task<Response<List<LanguageReadModel>>> Handle(GetLanguagesQuery query, CancellationToken cancellationToken)
    {
        var edition = query.Edition ?? RulesEdition.Edition2014;
        var languages = await _languageRepository.GetChoosableAsync(edition, cancellationToken);

        if (!query.IncludeRare)
        {
            return languages;
        }

        return languages.Concat(await _languageRepository.GetRareAsync(edition, cancellationToken)).OrderBy(l => l.Name).ToList();
    }
}
