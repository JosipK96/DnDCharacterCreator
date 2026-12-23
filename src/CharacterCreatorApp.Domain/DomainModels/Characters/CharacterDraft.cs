using System.Collections.ObjectModel;

using CharacterCreatorApp.Domain.Common;
using CharacterCreatorApp.Domain.DomainModels.Backgrounds;
using CharacterCreatorApp.Domain.DomainModels.Classes;
using CharacterCreatorApp.Domain.DomainModels.Proficiencies;
using CharacterCreatorApp.Domain.DomainModels.Races;
using CharacterCreatorApp.Domain.ValueObjects;

namespace CharacterCreatorApp.Domain.DomainModels.Characters
{
    public class CharacterDraft : Entity<Guid>, IAuditable
    {
        public Guid CreatedByUserId { get; private set; }

        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }

        public string? Name { get; private set; }
        public int? Level { get; private set; }

        /// <summary>
        /// RulesEdition.Edition2014 or Edition2024: the rules the character is built with. Every
        /// class (and, as their data gains editions, race, background, feat and spell) the draft
        /// names belongs to it.
        /// </summary>
        public string Edition { get; private set; } = RulesEdition.Edition2024;

        /// <summary>
        /// The books, by code ("XPHB", "EFA"), the character may take its race, class, background,
        /// feats and spells from. Always holds the edition's Player's Handbook, and only that
        /// until the player allows more (AllowBooks).
        /// </summary>
        public List<string> AllowedSources { get; private set; } = [RulesEdition.PlayersHandbook(RulesEdition.Edition2024)];

        public string? RaceId { get; private set; }
        public string? SubraceId { get; private set; }

        /// <summary>
        /// The size picked for a species that may be either (Race.SizeOptions: a 2024 human's
        /// "Small or Medium"). Null for a race with one size.
        /// </summary>
        public string? Size { get; private set; }

        /// <summary>The spells picked for the race or subrace (Race.SpellChoiceWith): a 2014 high elf's wizard cantrip.</summary>
        public List<string> RaceSpellIds { get; private set; } = [];

        /// <summary>
        /// The ability picked for the race's spells, by canonical id ("WIS"), where its spell choice
        /// lets the player pick it (BonusSpellChoice.AbilityOptions: a 2024 high elf's). Null otherwise.
        /// </summary>
        public string? RaceSpellAbilityId { get; private set; }

        /// <summary>
        /// The +1s picked for the race or subrace (Race.AbilityChoiceWith), by canonical id: a
        /// half-elf's two, a variant human's two. Empty for a race without that choice.
        /// </summary>
        public Dictionary<string, int> RaceAbilityIncreases { get; private set; } = [];

        public string? ClassId { get; private set; }
        public string? SubclassId { get; private set; }

        public string? BackgroundId { get; private set; }

        /// <summary>
        /// A 2024 background's ability increases, +2 and +1 or +1 to three abilities, by canonical
        /// id ("STR"). Empty for a 2014 background, whose race gives the increases instead.
        /// </summary>
        public Dictionary<string, int> BackgroundAbilityIncreases { get; private set; } = [];

        /// <summary>
        /// The feat picked for a background that lets the player choose it (Background.PickableFeatCategory:
        /// a Mist Wanderer's Dark Gift, or a Haunted One's in place of Survivor). Null for a background
        /// whose feat is fixed, or one that keeps its own.
        /// </summary>
        public string? BackgroundFeatId { get; private set; }

        public Dictionary<string, int> BaseAbilityScores { get; private set; } = [];

        /// <summary>
        /// How the base scores were generated (AbilityScoreMethod), so they can be checked against
        /// what that method allows. Null for a draft saved before the method was recorded.
        /// </summary>
        public string? BaseAbilityScoreMethod { get; private set; }
        public List<string> SelectedClassProficiencyIds { get; private set; } = [];
        public List<string> SelectedRaceSkillIds { get; private set; } = [];
        public List<string> SelectedLanguageIds { get; private set; } = [];

        /// <summary>
        /// The tools picked for each ToolChoice the race, background and class offer, then the skills
        /// or tools for each the subclass does, one list per choice in that order: a dwarf Lore bard's
        /// smith's tools, its three instruments, then its three skills. Another race, background or
        /// class clears it. Another subclass or level keeps it, and finalize refuses what no longer fits.
        /// </summary>
        public List<List<string>> ToolPicks { get; private set; } = [];

        public List<string> SelectedFeatIds { get; private set; } = [];

        /// <summary>
        /// What each of SelectedFeatIds raises, in the same order, by canonical id: {"DEX": 1} for
        /// an Athlete who picked Dexterity, empty for a feat that raises nothing. A repeatable feat
        /// can raise a different ability each time, so this follows the list rather than the ids.
        /// </summary>
        public List<Dictionary<string, int>> FeatAbilityIncreases { get; private set; } = [];

        /// <summary>
        /// The skills or tools picked for each feat whose choice asks for them (Keen Mind, Skilled),
        /// one per such feat: the background's feat, then SelectedFeatIds in order. Skilled taken
        /// twice has two. Another background feat or another set of feats clears it.
        /// </summary>
        public List<FeatProficiencyPick> FeatProficiencyPicks { get; private set; } = [];

        /// <summary>
        /// The proficiencies picked for the expertise the class (Class.ExpertiseChoiceAt) and each
        /// feat that gives some let the player pick, one entry per class or feat, kept by its id so
        /// a level-up or another feat moves no other pick. Another race, class, level or background
        /// clears them, and a feat no longer taken takes its own with it.
        /// </summary>
        public List<ExpertisePick> ExpertisePicks { get; private set; } = [];

        /// <summary>
        /// The Fighting Style feats picked for the class's Fighting Style features
        /// (CharacterFeatures.FightingStylesOwed), apart from the feats taken for improvements.
        /// </summary>
        public List<string> FightingStyleIds { get; private set; } = [];

        public List<string> SelectedSpellIds { get; private set; } = [];

        /// <summary>
        /// The spells picked for each feat with a spell choice (Magic Initiate), one per such feat
        /// in the character's order: the background's, the Fighting Styles, then SelectedFeatIds.
        /// Another background feat clears it; other Fighting Styles or feats keep the picks of the
        /// ones the character still has.
        /// </summary>
        public List<FeatSpellPick> FeatSpells { get; private set; } = [];

        // Each element is one ASI use: {"STR": 2} or {"STR": 1, "DEX": 1}
        public List<Dictionary<string, int>> AbilityScoreImprovements { get; private set; } = [];

        public bool IsCompleted { get; private set; }

        /// <summary>
        /// The character this draft made, once finalized, or the one it edits. A completed draft
        /// with one is that character's build: every choice it was made with, which an edit copies.
        /// Null for a new character's draft until it is finalized.
        /// </summary>
        public Guid? CharacterId { get; private set; }

        /// <summary>
        /// The steps an edit could not fill in from the character (DraftChoice), so the wizard marks
        /// them as needing a pick. Each goes when its step is saved; empty for every other draft.
        /// </summary>
        public List<string> ChoicesNeeded { get; private set; } = [];

        /// <summary>
        /// The steps a level-up asks for (DraftChoice), fixed when it starts: its hit points, and
        /// what the new level brings (Class.ChoicesGainedAt). Empty for every other draft.
        /// </summary>
        public List<string> LevelUpChoices { get; private set; } = [];

        /// <summary>
        /// The hit die's result for each level from 2 on, by level: what the player rolled, or the
        /// die's fixed value. A level without one takes the fixed value.
        /// </summary>
        public Dictionary<int, int> HitDieResults { get; private set; } = [];

        /// <summary>The highest level a character reaches.</summary>
        public const int MaxLevel = 20;

        public bool IsLevelUp => LevelUpChoices.Count != 0;

        /// <summary>
        /// The levels whose hit die the hit points step asks for: only the new level on a level-up,
        /// every level from 2 on a new character or an edit. Level 1 is the die's maximum, so a
        /// level-1 character, or a draft with no level yet, has none.
        /// </summary>
        public IReadOnlyList<int> HitDieLevels => Level is not { } level
            ? []
            : IsLevelUp ? [level] : [.. Enumerable.Range(2, Math.Max(0, level - 1))];

        /// <summary>
        /// Whether the draft may take this class: any for a new character or an edit, only its own
        /// for a level-up, where a level of another class would be multiclassing.
        /// </summary>
        public bool AllowsClass(string classId) => !IsLevelUp || classId == ClassId;

        public static CharacterDraft CreateEmpty(Guid userId, TimeProvider timeProvider)
        {
            var now = timeProvider.GetUtcNow();

            return new CharacterDraft
            {
                // Version 7 starts with the creation time, so new rows go to the end of the
                // primary key index instead of a random page; user ids are already version 7
                Id = Guid.CreateVersion7(now),
                CreatedByUserId = userId,
                CreatedAt = now,
                IsCompleted = false
            };
        }

        /// <summary>
        /// An edit of the character a completed draft made: a new draft holding a copy of every
        /// choice, so the edit can be left unsaved without touching the build. A build from before
        /// the ability score method was kept has its scores picked again.
        /// </summary>
        public static CharacterDraft StartEdit(CharacterDraft build, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(build);

            if (!build.IsCompleted || build.CharacterId is null)
            {
                throw new ArgumentException("Only a finalized draft holds a character's choices.", nameof(build));
            }

            var draft = CreateEmpty(build.CreatedByUserId, timeProvider);

            draft.CharacterId = build.CharacterId;
            draft.Name = build.Name;
            draft.Level = build.Level;
            draft.Edition = build.Edition;
            draft.AllowedSources = [.. build.AllowedSources];
            draft.RaceId = build.RaceId;
            draft.SubraceId = build.SubraceId;
            draft.Size = build.Size;
            draft.RaceSpellIds = [.. build.RaceSpellIds];
            draft.RaceSpellAbilityId = build.RaceSpellAbilityId;
            draft.RaceAbilityIncreases = new Dictionary<string, int>(build.RaceAbilityIncreases);
            draft.ClassId = build.ClassId;
            draft.SubclassId = build.SubclassId;
            draft.BackgroundId = build.BackgroundId;
            draft.BackgroundAbilityIncreases = new Dictionary<string, int>(build.BackgroundAbilityIncreases);
            draft.BackgroundFeatId = build.BackgroundFeatId;
            draft.BaseAbilityScores = new Dictionary<string, int>(build.BaseAbilityScores);
            draft.BaseAbilityScoreMethod = build.BaseAbilityScoreMethod;
            draft.SelectedClassProficiencyIds = [.. build.SelectedClassProficiencyIds];
            draft.SelectedRaceSkillIds = [.. build.SelectedRaceSkillIds];
            draft.SelectedLanguageIds = [.. build.SelectedLanguageIds];
            draft.ToolPicks = build.ToolPicks.ConvertAll(pick => new List<string>(pick));
            draft.SelectedFeatIds = [.. build.SelectedFeatIds];
            draft.FeatAbilityIncreases = build.FeatAbilityIncreases.ConvertAll(increase => new Dictionary<string, int>(increase));
            draft.FeatProficiencyPicks = build.FeatProficiencyPicks.ConvertAll(pick => new FeatProficiencyPick
            {
                FeatId = pick.FeatId,
                ProficiencyIds = [.. pick.ProficiencyIds],
            });
            draft.ExpertisePicks = build.ExpertisePicks.ConvertAll(pick => new ExpertisePick
            {
                SourceId = pick.SourceId,
                ProficiencyIds = [.. pick.ProficiencyIds],
            });
            draft.FightingStyleIds = [.. build.FightingStyleIds];
            draft.SelectedSpellIds = [.. build.SelectedSpellIds];
            draft.FeatSpells = build.FeatSpells.ConvertAll(pick => new FeatSpellPick
            {
                FeatId = pick.FeatId,
                ClassId = pick.ClassId,
                SpellIds = [.. pick.SpellIds],
                AbilityId = pick.AbilityId,
            });
            draft.AbilityScoreImprovements = build.AbilityScoreImprovements.ConvertAll(improvement => new Dictionary<string, int>(improvement));
            draft.HitDieResults = new Dictionary<int, int>(build.HitDieResults);

            if (build.BaseAbilityScoreMethod is null)
            {
                draft.ChoicesNeeded = [DraftChoice.AbilityScores];
            }

            return draft;
        }

        /// <summary>
        /// An edit of a character no build is kept for, made before the drafts were linked to
        /// their characters: what the character stores as it was picked (the name, level,
        /// edition, race, subrace, size, class, subclass and background), with the books they
        /// come from. The steps of everything else are marked as needing a pick.
        /// </summary>
        public static CharacterDraft StartEdit(Character character, IEnumerable<string> books, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(character);
            ArgumentNullException.ThrowIfNull(books);

            var draft = CreateEmpty(character.UserId, timeProvider);

            draft.CharacterId = character.Id;
            draft.Name = character.Name;
            draft.Level = character.Level;
            draft.Edition = character.Edition;
            draft.AllowedSources = books.Prepend(RulesEdition.PlayersHandbook(character.Edition)).Distinct().ToList();
            draft.RaceId = character.RaceId;
            draft.SubraceId = character.SubraceId;
            draft.Size = character.Size;
            draft.ClassId = character.ClassId;
            draft.SubclassId = character.SubclassId;
            draft.BackgroundId = character.BackgroundId;
            draft.HitDieResults = new Dictionary<int, int>(character.HitDieResults);
            draft.ChoicesNeeded = [.. DraftChoice.NotKeptByCharacter];

            return draft;
        }

        /// <summary>
        /// Raises an edit of a saved character by one level and keeps every pick, where
        /// SetNameAndLevel clears what a level changes. The level-up then asks for its hit points
        /// and what the new level brings (Class.ChoicesGainedAt, from the class and subclass data),
        /// with any step an older character's edit already marks: they become LevelUpChoices, and
        /// each is marked as needing a pick. The Spells step always comes with the Improvements
        /// one. The scores are the character's final ones.
        /// </summary>
        public void LevelUp(Class @class, Subclass? subclass, IReadOnlyDictionary<string, int> abilityScores)
        {
            ArgumentNullException.ThrowIfNull(@class);
            ArgumentNullException.ThrowIfNull(abilityScores);

            if (CharacterId is null || IsCompleted || IsLevelUp)
            {
                throw new InvalidOperationException("Only a new edit of a saved character levels up.");
            }

            if (@class.Id != ClassId)
            {
                throw new ArgumentException($"The draft's class is {ClassId}, not {@class.Id}.", nameof(@class));
            }

            if (Level is not { } level || level >= MaxLevel)
            {
                throw new InvalidOperationException($"A character of level {Level} cannot level up.");
            }

            Level = level + 1;

            // A spell picked before the class or subclass gave it (a ranger's Hunter's Mark, as 2024 data now has it prepared) is refused at finalize, so the step
            // that swaps it must be on the way even when the level changes no count
            var picksAPreparedSpell = SelectedSpellIds.Intersect(@class.AlwaysPreparedSpellIdsAt(level + 1, subclass)).Any();
            var choices = @class.ChoicesGainedAt(level + 1, subclass, abilityScores)
                .Prepend(DraftChoice.HitPoints)
                .Concat(ChoicesNeeded)
                .ToList();

            // A feat or Fighting Style taken in the improvements step may have spells to pick (Magic
            // Initiate, Blessed Warrior); where none has, the spells step asks for nothing
            if (picksAPreparedSpell || choices.Contains(DraftChoice.Improvements))
            {
                choices.Add(DraftChoice.Spells);
            }

            LevelUpChoices = choices.Distinct().ToList();
            ChoicesNeeded = [.. LevelUpChoices];
        }

        /// <summary>
        /// The hit die's results, by level, for levels of <see cref="HitDieLevels"/>: what the player
        /// rolled, or the die's fixed value. A level-up adds its new level's result to the ones it
        /// kept; any other draft replaces its results, so a level left out takes the fixed value.
        /// The caller checks each is no more than the class's hit die.
        /// </summary>
        public void SetHitDieResults(IReadOnlyDictionary<int, int> results)
        {
            ArgumentNullException.ThrowIfNull(results);

            var levels = HitDieLevels;

            if (results.Keys.Any(level => !levels.Contains(level)))
            {
                throw new ArgumentException($"Only levels {string.Join(", ", levels)} roll a hit die.", nameof(results));
            }

            if (results.Values.Any(result => result < 1))
            {
                throw new ArgumentOutOfRangeException(nameof(results), "A hit die rolls at least 1.");
            }

            if (IsLevelUp)
            {
                if (!results.ContainsKey(Level!.Value))
                {
                    throw new ArgumentException($"A level-up keeps the hit die's result for level {Level}.", nameof(results));
                }

                HitDieResults = new Dictionary<int, int>(HitDieResults) { [Level.Value] = results[Level.Value] };
            }
            else
            {
                HitDieResults = new Dictionary<int, int>(results);
            }

            Made(DraftChoice.HitPoints);
        }

        /// <summary>
        /// Switches the rules the character is built with. The two editions share no ids, so a
        /// switch clears every choice that named one: race, class, background, and the skills,
        /// languages, feats, spells and improvements picked for them. The name, level and ability
        /// scores stay. The books go back to the new edition's Player's Handbook: no book is in both.
        /// </summary>
        public void ChooseEdition(string edition)
        {
            if (!RulesEdition.IsKnown(edition))
            {
                throw new ArgumentException($"Unknown rules edition: {edition}", nameof(edition));
            }

            if (Edition == edition)
            {
                return;
            }

            Edition = edition;
            AllowedSources = [RulesEdition.PlayersHandbook(edition)];
            RaceId = null;
            SubraceId = null;
            Size = null;
            RaceSpellIds = [];
            RaceSpellAbilityId = null;
            RaceAbilityIncreases = [];
            ClassId = null;
            SubclassId = null;
            BackgroundId = null;
            BackgroundFeatId = null;
            BackgroundAbilityIncreases = [];
            SelectedClassProficiencyIds = [];
            SelectedRaceSkillIds = [];
            SelectedLanguageIds = [];
            ToolPicks = [];
            SelectedFeatIds = [];
            FeatAbilityIncreases = [];
            FeatProficiencyPicks = [];
            ExpertisePicks = [];
            FightingStyleIds = [];
            FeatSpells = [];
            SelectedSpellIds = [];
            AbilityScoreImprovements = [];
            HitDieResults = [];
        }

        public bool AllowsSource(string source) => AllowedSources.Contains(source);

        /// <summary>
        /// Allows these books and the edition's Player's Handbook, and clears every choice from a
        /// book no longer allowed, the way changing that choice would: a race takes its skills,
        /// languages and improvements with it, a feat taken for an improvement the whole
        /// improvements step. A Fighting Style or spell goes alone, and its step asks for another.
        /// The caller checks the books belong to the draft's edition.
        /// </summary>
        public void AllowBooks(IEnumerable<string> books, DraftChoiceSources choiceSources)
        {
            ArgumentNullException.ThrowIfNull(books);
            ArgumentNullException.ThrowIfNull(choiceSources);

            AllowedSources = books.Prepend(RulesEdition.PlayersHandbook(Edition)).Distinct().ToList();

            // A choice whose book is unknown (gone after a reseed) is left for finalize to report
            ClearChoices(choiceSources, (_, source) => source != null && !AllowsSource(source));
        }

        /// <summary>
        /// Clears every choice the reference data no longer has, the way AllowBooks clears one from
        /// a book taken away: a choice is missing when the draft names it and choiceSources has no
        /// book for it. A reseed that drops or renames an entity calls this, so its step asks again.
        /// </summary>
        public void ClearMissingChoices(DraftChoiceSources choiceSources)
        {
            ArgumentNullException.ThrowIfNull(choiceSources);

            ClearChoices(choiceSources, (id, source) => id != null && source == null);
        }

        private void ClearChoices(DraftChoiceSources choiceSources, Func<string?, string?, bool> isGone)
        {
            bool IsFeatRemoved(string id) => isGone(id, choiceSources.Feats.GetValueOrDefault(id));
            bool IsSpellRemoved(string id) => isGone(id, choiceSources.Spells.GetValueOrDefault(id));

            if (isGone(RaceId, choiceSources.Race))
            {
                RaceId = null;
                SubraceId = null;
                Size = null;
                RaceSpellIds = [];
                RaceSpellAbilityId = null;
                RaceAbilityIncreases = [];
                SelectedRaceSkillIds = [];
                SelectedLanguageIds = [];
                ToolPicks = [];
                ClearImprovements();
            }
            else if (isGone(SubraceId, choiceSources.Subrace))
            {
                SetSubrace(null);
            }

            if (isGone(ClassId, choiceSources.Class))
            {
                ClassId = null;
                SubclassId = null;
                SelectedClassProficiencyIds = [];
                SelectedLanguageIds = [];
                SelectedSpellIds = [];
                ToolPicks = [];
                HitDieResults = [];
                ClearFightingStyles();
                ClearImprovements();
            }
            else if (isGone(SubclassId, choiceSources.Subclass))
            {
                SetSubclass(null);
            }

            if (isGone(BackgroundId, choiceSources.Background))
            {
                BackgroundId = null;
                BackgroundFeatId = null;
                BackgroundAbilityIncreases = [];
                SelectedLanguageIds = [];
                ToolPicks = [];
                FeatSpells = [];
                FeatProficiencyPicks = [];
                ExpertisePicks = [];
            }

            if (BackgroundFeatId != null && IsFeatRemoved(BackgroundFeatId))
            {
                BackgroundFeatId = null;
                FeatSpells = [];
                FeatProficiencyPicks = [];
                ExpertisePicks = [];
            }

            if (SelectedFeatIds.Exists(IsFeatRemoved))
            {
                ClearImprovements();
            }

            if (FightingStyleIds.Exists(IsFeatRemoved))
            {
                FightingStyleIds = FightingStyleIds.FindAll(id => !IsFeatRemoved(id));
                FeatSpells = [];
            }

            SelectedSpellIds = SelectedSpellIds.FindAll(id => !IsSpellRemoved(id));
            RaceSpellIds = RaceSpellIds.FindAll(id => !IsSpellRemoved(id));

            // One pick per feat, in order, so a pick losing a spell takes the others with it
            if (FeatSpells.Exists(pick => pick.SpellIds.Exists(IsSpellRemoved)))
            {
                FeatSpells = [];
            }
        }

        public void SetNameAndLevel(string name, int level)
        {
            if (Level != level)
            {
                // How many improvements, spells and Fighting Styles the character may take depends
                // on level, and a feat's prerequisites may name one. The languages stay: few classes
                // have a pick that comes with a level, and finalize checks their count
                ClearImprovements();
                SelectedSpellIds = [];
                ClearFightingStyles();

                // The hit points of the levels below stay as they were rolled
                HitDieResults = HitDieResults.Where(r => r.Key <= level).ToDictionary();
            }

            Name = name;
            Level = level;
        }

        /// <summary>
        /// Sets the class and optionally the subclass.
        /// Use this when setting both at once, or use SetSubclass() separately.
        /// </summary>
        public void SetClass(string classId, string? subclassId = null)
        {
            if (!AllowsClass(classId))
            {
                throw new InvalidOperationException($"A level-up keeps its class, {ClassId}.");
            }

            if (ClassId != classId)
            {
                // Proficiency options, language picks, spell lists, improvement levels, the class
                // features feats ask for and the hit die are all class-specific
                SelectedClassProficiencyIds = [];
                SelectedLanguageIds = [];
                ToolPicks = [];
                SelectedSpellIds = [];
                HitDieResults = [];
                ClearFightingStyles();
                ClearImprovements();
            }

            ClassId = classId;
            SetSubclass(subclassId);
        }

        /// <summary>
        /// Sets or updates the subclass without changing the class.
        /// Useful for:
        /// - Changing subclass selection
        /// - Adding subclass after class is already set
        /// - Level-up requiring subclass selection
        /// Another subclass in place of one clears the spells: it changes the lists they come from
        /// (an Eldritch Knight's wizard spells) and the spell table itself. It clears the Fighting
        /// Styles too, a Champion having one more than another fighter. A first subclass, as a
        /// level-up picks it, keeps both: a fighter's style from level 1 stays, and the spells
        /// step and finalize check the picks against what the subclass brings. The languages, skills
        /// and tools picked stay either way, and their steps and finalize check them the same way.
        /// </summary>
        public void SetSubclass(string? subclassId)
        {
            if (SubclassId != null && SubclassId != subclassId)
            {
                SelectedSpellIds = [];
                ClearFightingStyles();
            }

            SubclassId = subclassId;

            if (subclassId != null)
            {
                Made(DraftChoice.Subclass);
            }
        }

        /// <summary>
        /// Sets the race and subrace, the +1s picked for them (Race.AbilityChoiceWith), stored
        /// under canonical ability ids, and the size picked for a race that may be either. Use
        /// SetSubrace to change only the subrace. Another race or subrace clears the improvements
        /// step, whose feats start with the race's own, and the spells picked for the old one.
        /// </summary>
        public void SetRace(
            string raceId, string? subraceId = null, IReadOnlyDictionary<string, int>? abilityIncreases = null, string? size = null)
        {
            if (RaceId != raceId)
            {
                // Skill, language and tool allowances are race-specific
                SelectedRaceSkillIds = [];
                SelectedLanguageIds = [];
                ToolPicks = [];
            }

            if (RaceId != raceId || SubraceId != subraceId)
            {
                // The race's bonus feats, which come first among the feats, change with the race
                // and with the subrace (a variant human's feat slot)
                ClearImprovements();
                RaceSpellIds = [];
                RaceSpellAbilityId = null;
            }

            RaceId = raceId;
            SubraceId = subraceId;
            RaceAbilityIncreases = Canonical(abilityIncreases);
            Size = size;
            Made(DraftChoice.Race);
        }

        /// <summary>
        /// Sets or updates the subrace without changing the race. Another subrace may bring its
        /// own ability choice (a variant human's), so the +1s picked for the old one go.
        /// </summary>
        public void SetSubrace(string? subraceId)
        {
            if (SubraceId != subraceId)
            {
                RaceAbilityIncreases = [];
                RaceSpellIds = [];
                RaceSpellAbilityId = null;
                ClearImprovements();
            }

            SubraceId = subraceId;
            Made(DraftChoice.Race);
        }

        /// <summary>
        /// Sets the background, for a 2024 one the ability increases picked from it (see
        /// Background.AllowsAbilityIncreases), stored under canonical ability ids, and the feat
        /// picked for one that lets the player choose it (Background.PickableFeatCategory).
        /// </summary>
        public void SetBackground(string backgroundId, IReadOnlyDictionary<string, int>? abilityIncreases = null, string? featId = null)
        {
            if (BackgroundId != backgroundId)
            {
                // Backgrounds grant differing numbers of free languages and tools
                SelectedLanguageIds = [];
                ToolPicks = [];
            }

            if (BackgroundId != backgroundId || BackgroundFeatId != featId)
            {
                // The background's feat comes first among the feats whose spells and proficiencies
                // are picked, and its skills are among the ones expertise is picked from
                FeatSpells = [];
                FeatProficiencyPicks = [];
                ExpertisePicks = [];
            }

            BackgroundId = backgroundId;
            BackgroundAbilityIncreases = Canonical(abilityIncreases);
            BackgroundFeatId = featId;
            Made(DraftChoice.Background);
        }

        public void SetBaseAbilityScores(Dictionary<string, int> scores, string method)
        {
            BaseAbilityScores = new Dictionary<string, int>(scores);
            BaseAbilityScoreMethod = method;
            Made(DraftChoice.AbilityScores);
        }

        public void SetClassProficiencies(List<string> proficiencyIds)
        {
            SelectedClassProficiencyIds = proficiencyIds;
            Made(DraftChoice.Proficiencies);
        }

        public void SetRaceSkills(List<string> proficiencyIds)
        {
            SelectedRaceSkillIds = proficiencyIds;
        }

        /// <summary>
        /// How many languages the player picks in all: the race's and subrace's, the background's,
        /// and the class's and subclass's by the draft's level. What is not chosen yet counts nothing.
        /// </summary>
        public int LanguageChoicesOwed(Race? race, Background? background, Class? @class)
        {
            var subrace = race?.Subraces.FirstOrDefault(s => s.Id == SubraceId);
            var level = Level ?? 0;

            return (race?.LanguageChoiceCountWith(subrace) ?? 0)
                + (background?.LanguageChoiceCount ?? 0)
                + (@class?.LanguageChoiceCountAt(level) ?? 0)
                + (SubclassIn(@class)?.LanguageChoiceCountAt(level, LanguagesGivenBeforeSubclass(race, background, @class)) ?? 0);
        }

        /// <summary>
        /// The languages the character knows without picking them, as the data names them: the
        /// race's, the background's, and the class's and subclass's by the draft's level. What is
        /// not chosen yet gives none.
        /// </summary>
        public IEnumerable<string> LanguagesGiven(Race? race, Background? background, Class? @class) =>
            LanguagesGivenBeforeSubclass(race, background, @class).Concat(SubclassIn(@class)?.NamedLanguagesAt(Level ?? 0) ?? []);

        private List<string> LanguagesGivenBeforeSubclass(Race? race, Background? background, Class? @class) =>
        [
            .. race?.RaceLanguages.Select(l => l.Language) ?? [],
            .. background?.NamedLanguages ?? [],
            .. @class?.NamedLanguagesAt(Level ?? 0) ?? [],
        ];

        /// <summary>The draft's subclass among its class's; null when either is not chosen yet.</summary>
        public Subclass? SubclassIn(Class? @class) => @class?.Subclasses.Find(s => s.Id == SubclassId);

        public void SetLanguages(List<string> languageIds)
        {
            SelectedLanguageIds = languageIds;
            Made(DraftChoice.Languages);
        }

        /// <summary>Sets the tools picked, one list per tool choice in the order ToolPicks describes.</summary>
        public void ChooseTools(List<List<string>> picks)
        {
            ArgumentNullException.ThrowIfNull(picks);

            ToolPicks = picks;
            Made(DraftChoice.Proficiencies);
        }

        /// <summary>
        /// Sets the feats taken, what each raises (FeatAbilityIncrease.Resolve): one entry per
        /// feat, in order, or none at all for feats that raise nothing; and the skills or tools
        /// picked for the background's feat and these, in the order FeatProficiencyPicks keeps.
        /// </summary>
        public void SetFeats(
            List<string> featIds,
            List<Dictionary<string, int>>? abilityIncreases = null,
            List<FeatProficiencyPick>? proficiencyPicks = null)
        {
            ArgumentNullException.ThrowIfNull(featIds);

            if (abilityIncreases != null && abilityIncreases.Count != featIds.Count)
            {
                throw new ArgumentException(
                    $"{featIds.Count} feat(s) but {abilityIncreases.Count} ability increase(s); give one per feat.", nameof(abilityIncreases));
            }

            FeatSpells = FeatSpellsFor(featIds);
            FeatAbilityIncreases = abilityIncreases?.ConvertAll(increase => Canonical(increase)) ?? featIds.ConvertAll(_ => new Dictionary<string, int>());
            FeatProficiencyPicks = proficiencyPicks ?? [];
            ExpertisePicks = ExpertisePicks.FindAll(pick => featIds.Contains(pick.SourceId) || !SelectedFeatIds.Contains(pick.SourceId));
            SelectedFeatIds = featIds;
            Made(DraftChoice.Improvements);
        }

        /// <summary>
        /// What the player picked for the feat at this place in SelectedFeatIds to raise; empty
        /// where nothing was picked.
        /// </summary>
        public IReadOnlyDictionary<string, int> FeatAbilityIncreaseAt(int index) =>
            index < FeatAbilityIncreases.Count ? FeatAbilityIncreases[index] : ReadOnlyDictionary<string, int>.Empty;

        public void SetAbilityScoreImprovements(List<Dictionary<string, int>> improvements)
        {
            AbilityScoreImprovements = improvements;
            Made(DraftChoice.Improvements);
        }

        public void ChooseFightingStyles(List<string> featIds)
        {
            ArgumentNullException.ThrowIfNull(featIds);

            // A Fighting Style may have spells to pick: a 2024 Blessed Warrior's two cantrips. One no
            // longer picked takes its own with it; no style is taken twice, so its id is enough
            FeatSpells = FeatSpells.FindAll(pick => featIds.Contains(pick.FeatId) || !FightingStyleIds.Contains(pick.FeatId));
            FightingStyleIds = featIds;
            Made(DraftChoice.Improvements);
        }

        /// <summary>Sets the expertise picked for the class and each feat that gives some; the caller checks every one owed is filled.</summary>
        public void ChooseExpertise(List<ExpertisePick> picks)
        {
            ArgumentNullException.ThrowIfNull(picks);

            ExpertisePicks = picks;
            Made(DraftChoice.Improvements);
        }

        public void SetSpells(List<string> spellIds)
        {
            SelectedSpellIds = spellIds;
            Made(DraftChoice.Spells);
        }

        /// <summary>
        /// Sets the spells picked for the race (Race.SpellChoiceWith), with the ability picked for
        /// them where it offers one, and for each feat with a spell choice, one pick per feat in
        /// the character's order (see FeatSpells).
        /// </summary>
        public void ChooseBonusSpells(List<string> raceSpellIds, List<FeatSpellPick> featSpells, string? raceSpellAbilityId = null)
        {
            ArgumentNullException.ThrowIfNull(raceSpellIds);
            ArgumentNullException.ThrowIfNull(featSpells);

            RaceSpellIds = raceSpellIds;

            // The ability arrives as "WIS" or "wisdom"; the sheet reads the canonical id
            RaceSpellAbilityId = raceSpellAbilityId is { } raceAbilityId ? AbilityScore.Normalize(raceAbilityId) : null;
            FeatSpells = featSpells.ConvertAll(pick => new FeatSpellPick
            {
                FeatId = pick.FeatId,
                ClassId = pick.ClassId,
                SpellIds = pick.SpellIds,
                AbilityId = pick.AbilityId is { } abilityId ? AbilityScore.Normalize(abilityId) : null,
            });
            Made(DraftChoice.Spells);
        }

        // The spell picks once these feats take the place of SelectedFeatIds: those of the background's
        // feat and the Fighting Styles, which come first, then those of the feats still taken, in the new order
        private List<FeatSpellPick> FeatSpellsFor(List<string> featIds)
        {
            var kept = new List<FeatSpellPick>(FeatSpells);
            var taken = new List<FeatSpellPick>();

            // shortcut: a feat the background gives too (Magic Initiate) is told apart only by coming last, so
            // untaking it before its own spells are picked drops the background's, and the spells step asks
            // again; have FeatSpellPick name what gave the feat if that gets in a player's way
            foreach (var featId in SelectedFeatIds.AsEnumerable().Reverse())
            {
                var index = kept.FindLastIndex(pick => pick.FeatId == featId);

                if (index >= 0)
                {
                    taken.Insert(0, kept[index]);
                    kept.RemoveAt(index);
                }
            }

            foreach (var featId in featIds)
            {
                var index = taken.FindIndex(pick => pick.FeatId == featId);

                if (index >= 0)
                {
                    kept.Add(taken[index]);
                    taken.RemoveAt(index);
                }
            }

            return kept;
        }

        // The improvements step as a whole: the points, the feats taken instead and what they
        // raise. The count of improvements includes the feats, so they only go together.
        private void ClearImprovements()
        {
            AbilityScoreImprovements = [];
            SelectedFeatIds = [];
            FeatAbilityIncreases = [];
            FeatProficiencyPicks = [];
            ExpertisePicks = [];
            FeatSpells = [];
        }

        // The spells picked for the feats follow the feats, Fighting Styles among them
        private void ClearFightingStyles()
        {
            FightingStyleIds = [];
            FeatSpells = [];
        }

        /// <summary>
        /// Marks the Spells step of an edit whose race asks for the ability its spells are cast
        /// with and whose build holds none: it was made before the race asked. Finalize refuses
        /// the draft without it, and a level-up would otherwise skip the step.
        /// </summary>
        public void AskForMissingRaceSpellAbility(Race race)
        {
            ArgumentNullException.ThrowIfNull(race);

            var subrace = race.Subraces.FirstOrDefault(s => s.Id == SubraceId);

            if (RaceSpellAbilityId is null
                && race.SpellcastingAbilityOptionsWith(subrace).Count > 0)
            {
                AskFor(DraftChoice.Spells);
            }
        }

        /// <summary>
        /// Marks the Languages step of an edit whose build holds another number of picks than it
        /// owes, or one the character is given by now: a ranger, 2024 rogue or Knowledge cleric made
        /// before the class's and subclass's own were asked for, a Storm sorcerer who picked
        /// Primordial. Finalize refuses the draft as it is, and a level-up would otherwise skip the
        /// step. The ids are those of LanguagesGiven.
        /// </summary>
        public void AskForMissingLanguages(Race race, Background background, Class @class, IReadOnlyCollection<string> givenLanguageIds)
        {
            ArgumentNullException.ThrowIfNull(race);
            ArgumentNullException.ThrowIfNull(background);
            ArgumentNullException.ThrowIfNull(@class);
            ArgumentNullException.ThrowIfNull(givenLanguageIds);

            if (SelectedLanguageIds.Count != LanguageChoicesOwed(race, background, @class)
                || SelectedLanguageIds.Exists(givenLanguageIds.Contains))
            {
                AskFor(DraftChoice.Languages);
            }
        }

        /// <summary>
        /// Marks the Proficiencies step of an edit whose build lacks a pick its subclass gives, or
        /// holds one the subclass gives by now: a Lore bard or an Armorer made before they were read.
        /// The caller compares the picks with what is owed; finalize refuses the draft as it is, and
        /// a level-up would otherwise skip the step.
        /// </summary>
        public void AskForMissingProficiencies() => AskFor(DraftChoice.Proficiencies);

        /// <summary>
        /// Marks the Improvements step of an edit whose build has no pick, or one of another count,
        /// for expertise its class or feats give: a rogue made before it was asked for. Finalize
        /// refuses the draft without it, and a level-up would otherwise skip the step.
        /// </summary>
        public void AskForMissingExpertise(IEnumerable<ExpertiseChoice> owed)
        {
            ArgumentNullException.ThrowIfNull(owed);

            var isMissing = owed.Any(choice =>
                !ExpertisePicks.Exists(pick => pick.SourceId == choice.SourceId && pick.ProficiencyIds.Count == choice.Count));

            if (isMissing)
            {
                AskFor(DraftChoice.Improvements);
            }
        }

        private void AskFor(string choice)
        {
            if (!ChoicesNeeded.Contains(choice))
            {
                ChoicesNeeded = [.. ChoicesNeeded, choice];
            }
        }

        // A step an edit marked as needing a pick has been saved
        private void Made(string choice)
        {
            if (ChoicesNeeded.Contains(choice))
            {
                ChoicesNeeded = ChoicesNeeded.FindAll(c => c != choice);
            }
        }

        /// <summary>
        /// Marks the draft as the build of the character it made or edited: it holds every choice
        /// the character has now, and the finalize that passed left none needing a pick. A build is
        /// no level-up any more, so an edit of it is a plain edit.
        /// </summary>
        public void MarkAsCompleted(Guid characterId)
        {
            IsCompleted = true;
            CharacterId = characterId;
            ChoicesNeeded = [];
            LevelUpChoices = [];
        }

        /// <summary>
        /// Checks the invariants the draft can verify on its own. Choices whose required
        /// count depends on the chosen race, class or background (proficiencies, race skills,
        /// languages, ability score improvements) are checked when the character is finalized,
        /// because only then are those entities loaded.
        /// </summary>
        public bool IsReadyToFinalize()
        {
            return !string.IsNullOrWhiteSpace(Name)
                && Level is >= 1 and <= MaxLevel
                && !string.IsNullOrWhiteSpace(RaceId)
                && !string.IsNullOrWhiteSpace(ClassId)
                && !string.IsNullOrWhiteSpace(BackgroundId)
                && HasAllAbilityScores();
        }

        /// <summary>
        /// True when all six abilities have a score. Counting entries is not enough: the keys
        /// arrive in several spellings, so six entries could still name the same ability twice.
        /// </summary>
        private bool HasAllAbilityScores()
        {
            var abilities = new HashSet<string>();

            foreach (var key in BaseAbilityScores.Keys)
            {
                if (!AbilityScore.TryNormalize(key, out var id))
                {
                    return false;
                }

                abilities.Add(id);
            }

            return abilities.Count == AbilityScore.All.Count;
        }

        // Increases under canonical ids, the zeros left out; the choice that allowed them has
        // already checked every key is an ability
        private static Dictionary<string, int> Canonical(IReadOnlyDictionary<string, int>? increases) =>
            (increases ?? new Dictionary<string, int>())
                .Where(kvp => kvp.Value != 0)
                .ToDictionary(kvp => AbilityScore.Normalize(kvp.Key), kvp => kvp.Value);
    }
}
