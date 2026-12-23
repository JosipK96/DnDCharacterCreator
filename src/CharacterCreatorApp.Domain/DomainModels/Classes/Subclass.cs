using CharacterCreatorApp.Domain.DomainModels.Spells;

namespace CharacterCreatorApp.Domain.DomainModels.Classes;

public class Subclass
{
    public required string Id { get; set; }
    public required string Name { get; set; }
    public required string ClassId { get; set; }

    /// <summary>The code of the book it comes from ("PHB", "XGE"); see Books.json in the seed data.</summary>
    public string Source { get; set; } = string.Empty;
    public Class Class { get; set; } = null!;
    public List<Feature> Features { get; set; } = [];
    public List<SubclassSpellProgression> SpellProgression { get; set; } = [];

    /// <summary>
    /// A class whose whole spell list the subclass picks from: the Wizard's for an Eldritch Knight
    /// or Arcane Trickster, whose own class has no list, and the Cleric's for a Divine Soul
    /// sorcerer on top of the Sorcerer's.
    /// </summary>
    public string? SpellListClassId { get; set; }

    public List<SpellSubclass> Spells { get; set; } = [];

    /// <summary>
    /// A draconic sorcerer's Draconic Resilience, a 2024 College of Dance bard's Unarmored Defense
    /// or a Noble Genies paladin's Genie's Splendor, from the level the subclass is chosen; null
    /// for a subclass without one.
    /// </summary>
    public UnarmoredArmorClass? UnarmoredArmorClass { get; set; }

    /// <summary>
    /// The schools the subclass's levelled spells must come from: abjuration and evocation for a
    /// 2014 Eldritch Knight, enchantment and illusion for a 2014 Arcane Trickster. Empty when
    /// any school will do, as for every 2024 subclass.
    /// </summary>
    public List<string> SpellSchools { get; set; } = [];

    /// <summary>The character levels that each give one spell from any school despite <see cref="SpellSchools"/>.</summary>
    public List<int> AnySchoolSpellLevels { get; set; } = [];

    /// <summary>The skills, tools, armour and weapons the subclass's features give, from the level each is given, in level order.</summary>
    public List<SubclassProficiencyGrant> ProficiencyGrants { get; set; } = [];

    /// <summary>The languages the subclass's features give, from the level each is given.</summary>
    public List<ClassLanguageGrant> LanguageGrants { get; set; } = [];

    public IEnumerable<SubclassProficiencyGrant> ProficiencyGrantsAt(int level) => ProficiencyGrants.Where(g => g.Level <= level);

    /// <summary>The proficiencies a character of this level has from the subclass without a pick: a Tempest cleric's heavy armour.</summary>
    public IEnumerable<string> ProficiencyIdsAt(int level) => ProficiencyGrantsAt(level).SelectMany(g => g.ProficiencyIds);

    /// <summary>The expertise that comes with those proficiencies: a Scout's Nature and Survival.</summary>
    public IEnumerable<string> ExpertiseIdsAt(int level) =>
        ProficiencyGrantsAt(level).Where(g => g.GivesExpertise).SelectMany(g => g.ProficiencyIds);

    /// <summary>
    /// How many languages a character of this level learns in place of the subclass's skill picks,
    /// when the player takes them (a Cavalier's or Samurai's one); zero when it offers none.
    /// </summary>
    public int LanguagesInsteadOfSkillAt(int level) => ProficiencyGrantsAt(level).Sum(g => g.LanguagesInstead);

    /// <summary>The level from which the subclass lets the player learn a language in place of its skill, or null when it never does.</summary>
    public int? LanguageInsteadOfSkillLevel => ProficiencyGrants.Where(g => g.LanguagesInstead > 0).Min(g => (int?)g.Level);

    /// <summary>The languages the subclass teaches by this level, by display name: a Storm sorcerer's Primordial.</summary>
    public IEnumerable<string> NamedLanguagesAt(int level) => LanguageGrants.Where(g => g.Level <= level).SelectMany(g => g.Languages);

    /// <summary>
    /// How many languages the subclass lets a character of this level pick: a Knowledge cleric's two,
    /// and one for a language it teaches that is known already, by display name, where the book says so.
    /// </summary>
    public int LanguageChoiceCountAt(int level, IReadOnlyCollection<string> knownLanguages) =>
        LanguageGrants
            .Where(g => g.Level <= level)
            .Sum(g => g.ChoiceCount
                + (g.ReplacedWhenKnown ? g.Languages.Count(l => knownLanguages.Contains(l, StringComparer.OrdinalIgnoreCase)) : 0));

    /// <summary>The school limit on a character of this level's spells, or null when there is none.</summary>
    public SpellSchoolLimit? SpellSchoolLimitAt(int level) =>
        SpellSchools.Count == 0 ? null : new SpellSchoolLimit(SpellSchools, AnySchoolSpellLevels.Count(l => l <= level));

    /// <summary>The spells the subclass gives a character of this level without being picked.</summary>
    public IEnumerable<string> AlwaysPreparedSpellIdsAt(int level) =>
        Spells.Where(s => s.IsAlwaysPrepared && s.Level <= level).Select(s => s.SpellId);

    /// <summary>The spells the subclass adds to what its class may pick from.</summary>
    public IEnumerable<string> AddedSpellIds => Spells.Where(s => !s.IsAlwaysPrepared).Select(s => s.SpellId);
}
