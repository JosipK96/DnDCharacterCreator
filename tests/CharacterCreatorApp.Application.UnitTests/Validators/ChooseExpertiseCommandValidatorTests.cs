using CharacterCreatorApp.Application.Features.CharacterCreation.ChooseExpertise;
using CharacterCreatorApp.Application.Features.CharacterCreation.GetExpertiseChoices;
using CharacterCreatorApp.Domain.DomainModels.Characters;

using FluentValidation.TestHelper;

namespace CharacterCreatorApp.Application.UnitTests.Validators;

public class ChooseExpertiseCommandValidatorTests
{
    private readonly ChooseExpertiseCommandValidator _validator = new();

    [Fact]
    public void Validate_WithAPickPerSource_Passes()
    {
        // Arrange
        var command = new ChooseExpertiseCommand(Guid.NewGuid(), [new ExpertisePick { SourceId = "rogue", ProficiencyIds = ["stealth", "insight"] }]);

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_WithoutPicks_ReturnsExpertisePicksRequired()
    {
        // Act
        var result = _validator.TestValidate(new ChooseExpertiseCommand(Guid.NewGuid(), null!));

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Picks).WithErrorCode("CharacterDraft.ExpertisePicksRequired");
    }

    [Fact]
    public void Validate_WithAPickNamingNoSourceOrNoIds_ReturnsExpertisePicksRequired()
    {
        // Arrange
        var command = new ChooseExpertiseCommand(
            Guid.NewGuid(),
            [new ExpertisePick { SourceId = string.Empty, ProficiencyIds = [] }, new ExpertisePick { SourceId = "rogue", ProficiencyIds = null! }]);

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor("Picks[0].SourceId").WithErrorCode("CharacterDraft.ExpertisePicksRequired");
        result.ShouldHaveValidationErrorFor("Picks[1].ProficiencyIds").WithErrorCode("CharacterDraft.ExpertisePicksRequired");
    }

    [Fact]
    public void Validate_WithoutADraftId_ReturnsDraftIdRequiredForTheSaveAndTheQuery()
    {
        // Act
        var save = _validator.TestValidate(new ChooseExpertiseCommand(Guid.Empty, []));
        var query = new GetExpertiseChoicesQueryValidator().TestValidate(new GetExpertiseChoicesQuery(Guid.Empty, [], []));

        // Assert
        save.ShouldHaveValidationErrorFor(x => x.DraftId).WithErrorCode("CharacterDraft.DraftIdRequired");
        query.ShouldHaveValidationErrorFor(x => x.DraftId).WithErrorCode("CharacterDraft.DraftIdRequired");
    }
}
