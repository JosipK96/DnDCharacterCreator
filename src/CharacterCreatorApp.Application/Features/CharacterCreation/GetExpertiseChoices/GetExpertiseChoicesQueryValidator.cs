using CharacterCreatorApp.Application.Errors;

using FluentValidation;

namespace CharacterCreatorApp.Application.Features.CharacterCreation.GetExpertiseChoices;

public class GetExpertiseChoicesQueryValidator : AbstractValidator<GetExpertiseChoicesQuery>
{
    public GetExpertiseChoicesQueryValidator()
    {
        RuleFor(x => x.DraftId).NotEmpty().WithErrorCode(CharacterDraftErrors.Codes.DraftIdRequired);
    }
}
