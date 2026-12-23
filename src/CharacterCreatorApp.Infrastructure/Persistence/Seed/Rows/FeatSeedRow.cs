using CharacterCreatorApp.Domain.DomainModels.Feats;
using CharacterCreatorApp.Domain.DomainModels.Spells;

namespace CharacterCreatorApp.Infrastructure.Persistence.Seed.Rows;

/// <summary>
/// One entry of Feats.json, written by the generator and read by FeatSeeder. The prerequisites
/// are already parsed from 5etools' list; nothing downstream reads 5etools shapes.
/// </summary>
public sealed record FeatSeedRow
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Edition { get; init; }

    /// <summary>The code of the book it comes from ("PHB", "XGE"), a row of Books.json.</summary>
    public required string Source { get; init; }
    public string? Category { get; init; }
    public FeatPrerequisites Prerequisites { get; init; } = new();
    public bool IsRepeatable { get; init; }

    /// <summary>The ability score the feat raises, the options as canonical ids; null when it raises none.</summary>
    public FeatAbilityIncrease? AbilityIncrease { get; init; }

    public List<string> GrantedProficiencyIds { get; init; } = [];

    /// <summary>Language names as 5etools writes them ("sylvan"), which LanguageResolver turns into ids.</summary>
    public List<string> GrantedLanguageIds { get; init; } = [];

    public List<string> GrantedSpellIds { get; init; } = [];
    public FeatChoice? Choice { get; init; }

    /// <summary>How many skills the player picks for expertise; see Feat.ExpertiseCount.</summary>
    public int ExpertiseCount { get; init; }

    /// <summary>The skills it gives expertise in without a pick; see Feat.GrantedExpertiseIds.</summary>
    public List<string> GrantedExpertiseIds { get; init; } = [];

    /// <summary>The spells the player picks from a class list: Magic Initiate's.</summary>
    public BonusSpellChoice? SpellChoice { get; init; }
}
