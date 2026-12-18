using CharacterCreatorApp.Application.Errors;

using FluentValidation;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.ChooseExpertise;

public class ChooseExpertiseCommandValidator : AbstractValidator<ChooseExpertiseCommand>
{
    public ChooseExpertiseCommandValidator()
    {
        RuleFor(x => x.DraftId).NotEmpty().WithErrorCode(CharacterDraftErrors.Codes.DraftIdRequired);
        RuleFor(x => x.Picks).NotNull().WithErrorCode(CharacterDraftErrors.Codes.ExpertisePicksRequired);

        RuleForEach(x => x.Picks).ChildRules(pick =>
        {
            pick.RuleFor(p => p.SourceId).NotEmpty().WithErrorCode(CharacterDraftErrors.Codes.ExpertisePicksRequired);
            pick.RuleFor(p => p.ProficiencyIds).NotNull().WithErrorCode(CharacterDraftErrors.Codes.ExpertisePicksRequired);
        });
    }
}
