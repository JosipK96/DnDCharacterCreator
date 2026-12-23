using CharacterCreatorApp.Application.Common.Abstractions;
using CharacterCreatorApp.Domain.Common.Results;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.SetClass;

// TakesLanguageInsteadOfSkill: whether a Cavalier or Samurai learns a language in place of its skill (CharacterDraft.TakesLanguageInsteadOfSkill)
public record SetCharacterClassCommand(Guid DraftId, string ClassId, string? SubclassId, bool TakesLanguageInsteadOfSkill = false) : ICommand<Response>;
