using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Application.ReadModels.Languages;
using CharacterCreatorApp.Domain.Common.Results;

namespace CharacterCreatorApp.Application.Features.Lookup.GetLanguages;

/// <summary>
/// The languages a character of this rules edition may pick; the 2014 ones when Edition is null.
/// IncludeRare adds the rare ones a class feature lets a character pick (none in 2014).
/// </summary>
public record GetLanguagesQuery(string? Edition = null, bool IncludeRare = false) : IQuery<Response<List<LanguageReadModel>>>;
