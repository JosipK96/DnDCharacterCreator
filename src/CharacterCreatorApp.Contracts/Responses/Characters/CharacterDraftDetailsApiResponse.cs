using CharacterCreatorApp.Contracts.Responses.Feats;
using CharacterCreatorApp.Contracts.Responses.Proficiencies;

namespace CharacterCreatorApp.Contracts.Responses.Characters;

public class CharacterDraftDetailsApiResponse
{
    public Guid Id { get; set; }
    public string? Name { get; set; }
    public int? Level { get; set; }
    public string Edition { get; set; } = string.Empty;

    /// <summary>The books, by code, the character may take its choices from; always its edition's Player's Handbook.</summary>
    public List<string> AllowedSources { get; set; } = [];

    public string? RaceId { get; set; }
    public string? SubraceId { get; set; }

    /// <summary>The size picked for a species that may be Small or Medium; null otherwise.</summary>
    public string? Size { get; set; }

    /// <summary>The spells picked for the race: a high elf's wizard cantrip.</summary>
    public List<string> RaceSpellIds { get; set; } = [];

    /// <summary>The ability picked for the race's spells ("WIS") where it offers one: a 2024 high elf's; null otherwise.</summary>
    public string? RaceSpellAbilityId { get; set; }

    /// <summary>The +1s picked for the race or subrace by ability id: a half-elf's two.</summary>
    public Dictionary<string, int> RaceAbilityIncreases { get; set; } = [];

    public string? ClassId { get; set; }
    public string? SubclassId { get; set; }

    /// <summary>Whether a Cavalier or Samurai learns a language in place of its skill.</summary>
    public bool TakesLanguageInsteadOfSkill { get; set; }

    public string? BackgroundId { get; set; }

    /// <summary>The feat picked for a background that lets the player choose it (a Dark Gift).</summary>
    public string? BackgroundFeatId { get; set; }

    /// <summary>A 2024 background's ability increases by ability id ("STR"); empty otherwise.</summary>
    public Dictionary<string, int> BackgroundAbilityIncreases { get; set; } = [];

    /// <summary>How the base scores were made (AbilityScoreMethod); null for a draft from before it was kept.</summary>
    public string? BaseAbilityScoreMethod { get; set; }

    public Dictionary<string, int> BaseAbilityScores { get; set; } = [];
    public List<string> SelectedClassProficiencyIds { get; set; } = [];
    public List<string> SelectedRaceSkillIds { get; set; } = [];

    /// <summary>The tools picked for each tool choice, in the order GET tool-choices lists them.</summary>
    public List<List<string>> ToolPicks { get; set; } = [];
    public List<string> SelectedLanguageIds { get; set; } = [];
    public List<string> SelectedFeatIds { get; set; } = [];

    /// <summary>What each of SelectedFeatIds raises, in the same order; empty for a feat that raises nothing.</summary>
    public List<Dictionary<string, int>> FeatAbilityIncreases { get; set; } = [];

    /// <summary>
    /// The skills or tools picked for each feat that asks for them (Keen Mind, Skilled): the
    /// background's feat first, then SelectedFeatIds' in order.
    /// </summary>
    public List<FeatProficiencyPickApiModel> FeatProficiencyPicks { get; set; } = [];

    /// <summary>The expertise picked, one entry for the class and for each feat that gives some.</summary>
    public List<ExpertisePickApiModel> ExpertisePicks { get; set; } = [];

    /// <summary>The Fighting Style feats picked for the class's Fighting Style features.</summary>
    public List<string> FightingStyleIds { get; set; } = [];

    public List<string> SelectedSpellIds { get; set; } = [];

    /// <summary>The spells picked for each feat with a spell choice, in the order the bonus spells endpoint lists them.</summary>
    public List<FeatSpellPickApiModel> FeatSpells { get; set; } = [];
    public List<Dictionary<string, int>> AbilityScoreImprovements { get; set; } = [];
    public bool IsCompleted { get; set; }

    /// <summary>The character the draft edits, or made once completed; null for a new character's draft.</summary>
    public Guid? CharacterId { get; set; }

    /// <summary>
    /// The steps still needing a pick, by DraftChoice name ("ability-scores"): what an edit could
    /// not fill in from the character, or what a level-up has yet to pick.
    /// </summary>
    public List<string> ChoicesNeeded { get; set; } = [];

    /// <summary>
    /// The steps a level-up asks for, by DraftChoice name ("hit-points", "subclass",
    /// "improvements", "spells"); empty for any other draft. The wizard shows only these.
    /// </summary>
    public List<string> LevelUpChoices { get; set; } = [];

    /// <summary>The hit die's result for each level from 2 the player rolled or took the fixed value for, by level.</summary>
    public Dictionary<int, int> HitDieResults { get; set; } = [];

    /// <summary>
    /// The levels the hit points step asks for: a level-up's new level, or every level from 2 of a
    /// new character or an edit. Empty at level 1, whose hit die is its maximum, and the wizard
    /// then leaves the step out.
    /// </summary>
    public List<int> HitDieLevels { get; set; } = [];
}