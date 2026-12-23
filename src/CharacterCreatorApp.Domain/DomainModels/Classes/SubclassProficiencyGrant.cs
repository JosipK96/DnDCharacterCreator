using CharacterCreatorApp.Domain.DomainModels.Proficiencies;

namespace CharacterCreatorApp.Domain.DomainModels.Classes;

/// <summary>
/// The proficiencies one subclass feature gives from a character level on: a Tempest cleric's heavy
/// armour, the three skills a Lore bard picks, or both at once, as a Mastermind's kits and gaming set.
/// A feature with two picks (a 2024 Battle Master's tool and skill) has a grant for each.
/// </summary>
public sealed class SubclassProficiencyGrant
{
    /// <summary>The character level from which the subclass gives them.</summary>
    public int Level { get; set; }

    /// <summary>What comes without a pick, by proficiency id.</summary>
    public List<string> ProficiencyIds { get; set; } = [];

    /// <summary>The skills or tools the player picks; null when the feature lets them pick none.</summary>
    public ToolChoice? Choice { get; set; }

    /// <summary>
    /// What the player picks from in place of each of ProficiencyIds the character has already: any
    /// other artisan's tools for an Armorer who knows smith's tools. Empty when the book gives nothing instead.
    /// </summary>
    public List<string> ReplacementOptions { get; set; } = [];

    /// <summary>
    /// Whether ProficiencyIds and the picks of Choice come with expertise: a Knowledge cleric's two
    /// skills, a Scout's Nature and Survival. A replacement does not.
    /// </summary>
    public bool GivesExpertise { get; set; }

    /// <summary>
    /// How many languages the player may learn in place of the picks of Choice: one for a Cavalier's
    /// or Samurai's skill. Zero when the book offers none (CharacterDraft.TakesLanguageInsteadOfSkill).
    /// </summary>
    public int LanguagesInstead { get; set; }
}