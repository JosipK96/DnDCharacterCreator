using CharacterCreatorApp.Domain.DomainModels.Classes;

namespace CharacterCreatorApp.Domain.Services;

/// <summary>
/// The feats that give a way to work out armour class without armour. The ids are the seed
/// data's, and SeedDataIntegrityTests checks they still exist there and that nothing of those
/// names is missing here.
/// </summary>
public static class ArmorClassSources
{
    /// <summary>Dragon Hide: 13 + DEX without armour.</summary>
    public static readonly IReadOnlyList<string> DragonHideFeatIds = ["dragon_hide"];

    /// <summary>The unarmoured armour classes the feats give.</summary>
    public static IEnumerable<UnarmoredArmorClass> For(IEnumerable<string> featIds)
    {
        ArgumentNullException.ThrowIfNull(featIds);

        if (featIds.Any(DragonHideFeatIds.Contains))
        {
            yield return new UnarmoredArmorClass { Base = 13 };
        }
    }
}
