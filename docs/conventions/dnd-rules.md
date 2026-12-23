# D&D rules in the domain model

The long form of `src/CharacterCreatorApp.Domain/CLAUDE.md`: how each rule is modelled and
where it lives. Read the section for the area you are changing. Ability keys, language ids and
proficiency ids are explained in `ability-scores-and-ids.md`.

## Saved characters, edits and level-ups

- A `Character` keeps most picks only merged (`ProficiencyIds`, `FeatIds`, the final scores), so
  the completed draft that made it stays as its build (`CharacterDraft.CharacterId`, set by
  `MarkAsCompleted`), and is never changed. An edit is a copy of it (`CharacterDraft.StartEdit`);
  for an older character without one, `StartEdit` keeps what the character stores and lists the
  rest in `ChoicesNeeded` (`DraftChoice`, each gone once its step is saved). Finalizing an edit
  rebuilds the character and `Character.ReplaceWith` takes it all but the id, owner and
  `CreatedAt`. A level-up starts from the same copy, and `CharacterDraft.LevelUp` raises it one
  level keeping every pick (`SetNameAndLevel` clears the picks a level changes, which suits the
  wizard). What the new level brings is `Class.ChoicesGainedAt`, from the class and subclass
  data: a subclass, a language, a skill or tool, an improvement, Fighting Style or expertise, spells. A level that
  picks a subclass asks for whatever any of the class's subclasses gives by then. With the hit points it becomes
  `LevelUpChoices`, the only steps the wizard shows. Finalize checks every count against the new
  level, as for any draft, so a skipped choice is refused. A first subclass keeps the spells and
  Fighting Styles (`SetSubclass`); only another subclass in its place clears them.

## Editions and books

- A character is built with one rules edition, 2014 or 2024 (`RulesEdition`), picked in step 1:
  `CharacterDraft.ChooseEdition` clears every choice when it changes, because the editions share
  no ids (the 2024 wizard is `wizard-2024`, the 2014 one `wizard`). Lookups take `?edition=`,
  and a step handler refuses an entity from the other edition with
  `CharacterDraftErrors.EditionMismatch`. Classes, races, backgrounds, spells, feats and the
  languages a player picks are all split by edition (a reprint is a second spell,
  `fireball_2024`).
- A draft also keeps the books it may use (`CharacterDraft.AllowedSources`, book codes as in
  `Books.json`), picked in step 1. It always holds the edition's Player's Handbook
  (`RulesEdition.PlayersHandbook`) and only that until the player ticks more, and `ChooseEdition`
  resets it. The wizard's lookups take the books as `?sources=` (none means every book), a step
  handler refuses an entity from another book with `CharacterDraftErrors.SourceNotAllowed`, and
  `DraftCompletenessChecker` does the same at finalize. `CharacterDraft.AllowBooks` clears the
  choices from a book taken away, through the same cascades as changing them.
- What a step's list leaves out is counted by the API, `GET api/books/hidden-options`
  (`GetHiddenOptionsQuery`): the entries of the edition's unticked books, per book, for races
  (and the subraces ticking their own book would offer), classes, a class's subclasses,
  backgrounds and the feats an improvement can buy (or one category's). The spells step's count
  comes with its list from `GET spell-allowance` (`SpellAllowanceApiResponse.HiddenSpells`), both
  built by `SpellChoice.LoadStepListAsync`, so they cannot disagree; a class's and subclass's always-prepared
  spells, which the step shows whatever the books and does not offer to pick, are not counted.
  Each step shows it under its list (`Components/HiddenOptionsNote.razor`); the client never
  counts it.

## Races and backgrounds

- The races of every book are imported, for the edition the book was written for, except the
  DMG's, which are monsters adapted as a DM's option (its aasimar and eladrin are reprinted in
  VGM, MTF and MPMM). A Player's Handbook race keeps its id (`dwarf`, `elf_2024`); one from any
  other book has its book in its id (`aasimar_vgm`, `aasimar_mpmm`, `warforged_efa_2024`), so a
  reprint is a race of its own, as a reprinted spell is, and the race step says which book each
  of two same-named races is from. A subrace comes from its race's book or another of the same
  edition (ERLW's dragonmarks, MTF's tiefling bloodlines, SCAG's variants), each offered when its
  own book is ticked; its id is its name and its race's (`mark_of_warding_dwarf`).
- What a subrace replaces of its race instead of adding to it leaves the race for every subrace
  that does not replace it: Duergar's Superior Darkvision for the dwarf's Darkvision,
  Draconblood's increases for the dragonborn's, a tiefling bloodline's legacy and its spells.
  So the PHB dragonborn, half-elf, half-orc and tiefling now have subraces too, a "Standard" one
  that is the book's race (`standard_half_elf`), and a draft or an edit picks one. A subrace's
  own languages beyond its race's (Duergar's Undercommon) have no place in the model and are left out.
- A 2014 race of Tasha's lineage rules (every Monsters of the Multiverse race, and the races of
  AAG, VRGR, WBtW, SCC, FTD and DSotDQ) raises one ability by 2 and another by 1, or three by 1:
  `Race.AbilityChoiceCount` 3, `Race.AbilityChoiceMaxPerAbility` 2. Custom Lineage's +2 to one,
  and a SCAG tiefling variant's +2 to Dexterity or Charisma, also have a
  `Race.AbilityChoiceMinPerAbility` of 2, so they may not be split into two +1s. The race step
  raises an ability one point more each time it is picked, up to the cap.
- Flying, swimming and climbing speeds, and a creature type other than Humanoid, are not
  modelled: the generator writes them as a trait of their own ("Speeds", "Creature Type"), and the
  sheet keeps the walking speed.
- A 2024 species is a race (`elf_2024`), and its lineages, ancestries and legacies are its
  subraces (`elf_drow_lineage_2024`, `dragonborn_black_2024`). It has no ability increases or
  languages; those come with the 2024 background. A race and its subrace give spells from a
  character level (`Race.SpellIdsAt`, added by `CharacterBuilder`), and a subrace may change
  the speed (`Race.SpeedWith`) and add language picks (`Race.LanguageChoiceCountWith`).
- A 2024 background raises three abilities, +2 and +1 or +1 to each, picked in the background
  step (`Background.AllowsAbilityIncreases`, kept in `CharacterDraft.BackgroundAbilityIncreases`),
  and gives an origin feat (`Background.FeatId`, which some 2014 ones have too); it has no
  feature. `CharacterBuilder` applies both, and a feat taken for an improvement may not repeat
  it. The 2024 rules' Common and two standard languages for every character are carried on the
  2024 backgrounds (`["common", "any", "any"]`).

## Ability scores and increases

- Every picked increase is an `AbilityIncreaseChoice` (points over options, at most so many per
  ability): a 2024 background's, and a race's or subrace's +1s (`Race.AbilityChoiceWith`: a
  half-elf's two, a variant human's two of six), kept in `CharacterDraft.RaceAbilityIncreases`.
  The 2014 human is a standard or a variant one, subraces the generator makes from 5etools'
  nameless one beside the named one, and a race with subraces needs one at finalize. A race's
  own feats (`Race.BonusFeatsWith`: the variant human's any one, the 2024 human's Origin one)
  come first in `SelectedFeatIds`. What a feat raises is `Feat.AbilityIncrease` (up to 20, 30
  for an Epic Boon); the pick is in `CharacterDraft.FeatAbilityIncreases`, one per feat in the
  same order, and `FeatAbilityIncrease.Resolve` turns it into the increase (a fixed one needs none).
- Ability keys arrive as `STR`, `str` and `strength` depending on the source; always go through
  `AbilityScore.Normalize`/`TryNormalize`. `Character.AbilityScores` only ever holds canonical
  ids.
- Base scores come with the method that made them (`AbilityScoreMethod`: the standard array,
  27-point buy with 8 to 15, or 3 to 18 rolled), and the server checks they fit it, in the
  validator and again in `DraftCompletenessChecker`. A draft from before the method was kept
  has to pick its scores again. The wizard reads the standard array, the budget and the costs from
  `GET api/ability-scores/rules`, and an improvement's points from `GET choices-owed`
  (`AbilityIncreaseChoice.Improvement`). The Ability Score Improvement feat is no feat an improvement
  buys (`FeatCategory.CanBeTakenForImprovement`).

## Class and race rules from the data

- A class's rules (`Class.SubclassLevel`, `Class.AsiLevels` through `Class.ImprovementsAt`, `Class.HitDieSize`,
  `Class.SavingThrowAbilityIds`,
  `Class.UnarmoredArmorClass`, the spell table) and a race's (`Race.SkillChoiceCount` and its
  options, `Race.LanguageChoiceCount`) are read from the 5etools data by the generator. Read them from the
  entity and never hardcode one at a call site — two separate bugs came from assuming every
  class picks a subclass at level 3. `ClassSeedDataTests` and `RaceSeedDataTests` pin the
  values to the book, a row per class and race.
- A class's skills are picked from its own list (`Class.ProficiencyChoice`), and a feature may add
  to the count from a level (`Class.SkillGrants`, a `jsonb` column): a 2024 barbarian picks two at
  levels 1 and 2 and a third from 3 (Primal Knowledge). `Class.SkillChoiceCountAt` is the count at
  a level; `ClassProficiencyPicks.CountOwed` reads it for the proficiencies step, `GET choices-owed`,
  finalize and `CharacterEditStarter`, and `Class.ChoicesGainedAt` puts the proficiencies step on a
  level-up where it rises. The generator's `ClassSkillParser` reads it from the feature text. The
  2014 Primal Knowledge is an optional class feature, which the app leaves out.
- Whether a proficiency is a skill is `Skill.IsSkill`, never a comparison with its `Type`
  string: comparing with `"Skill"` against the data's `"skill"` locked half-elves out.

## Spells and spell slots

- A 2024 class gives spells it always has prepared itself (`Class.AlwaysPreparedSpells`, read from the class's `additionalSpells` by the generator: a ranger's Hunter's Mark from 1, a paladin's Divine Smite from 2 and Find Steed from 5). They are handled as a subclass's are, through `Class.AlwaysPreparedSpellIdsAt(level, subclass)`. The list is a `jsonb` column on `Classes`, written by the generator after the spells, since it names spell ids.
- A subclass gives spells two ways (`SpellSubclass.IsAlwaysPrepared`): domain and oath spells
  come with it at their level (`Subclass.AlwaysPreparedSpellIdsAt`, added by `CharacterBuilder`),
  and a 2014 patron's only join the list the warlock picks from. `Subclass.SpellListClassId`
  opens a whole other list: the Wizard's for an Eldritch Knight, whose fighter has none. The
  spells step lists the three as `GET spell-allowance` sends them (`SpellChoice.LoadStepListAsync`,
  from `SpellChoice.LoadChoosableAsync`, the list `ChooseSpells` checks against), and both refuse a pick of a spell the class or subclass already
  has prepared.
- A 2024 class's spell table gives how many spells it prepares. A 2014 cleric, druid, paladin
  or artificer prepares its spellcasting modifier plus its level, or half of it, at least one
  (`Spellcasting.PreparedSpellsLevelDivisor`, from 5etools' formula; `Class.SpellAllowanceAt`),
  so the count follows the character's final scores: `SpellChoice.AllowanceForAsync` builds the
  character for the spells step and `GET spell-allowance`, and finalize passes the built one's
  scores to `DraftCompletenessChecker`. The wizard's table gives its spellbook, which it keeps.
- The spell table also gives the slots per spell level (`ClassSpellProgression.SpellSlots`, the
  subclass's for an Eldritch Knight or Arcane Trickster) and a warlock's Pact Magic apart
  (`PactMagicSlots`, all of the row's `MaxSpellLevel`, back on a short rest). Both handlers
  pass `Class.SpellSlotsAt` through `CharacterStatsInput`, and the calculator turns it into a
  row per spell level and `CharacterStats.PactMagic`; never pick a caster type by class id.
- The spell save DC is 8 + proficiency bonus + the spellcasting ability's modifier, the spell
  attack bonus proficiency bonus + modifier (`CharacterStats.Spellcasting`, a
  `SpellcastingStat` per ability). The class's ability comes first (`Class.SpellcastingAt`: the
  class's `Spellcasting`, or the subclass row's for an Eldritch Knight or Arcane Trickster, once
  the table gives a cantrip or a spell level). `BonusSpellcasting` adds the race's spells and
  each feat spell pick: the ability the player picked (a 2024 high elf or tiefling, the 2024 Magic
  Initiate), else the race's own (`Race.SpellcastingAbilityWith`: a tiefling's or drow's
  Charisma, from the data's fixed `ability`), else that of the class whose list the spells come
  from (the 2014 Magic Initiate, a 2014 high elf's wizard cantrip). Another ability gets its own
  pair, labelled with the subrace, race or feat; the same one adds nothing. A race
  whose ability was never picked (a character made before the spells step asked for it) adds no
  numbers until the character is edited; magic items are not modelled. The sheet, the review step
  (`Shared/SpellcastingPanel.razor`) and the PDF show these numbers and never work them out.
- A damaging cantrip is a row of the attacks table (`CharacterStats.Attacks`, a
  `SpellAttackStat` each): a cantrip that makes a spell attack or calls for a saving throw and
  has damage dice (`CantripDamage.IsAttackCantrip`). Its damage grows at character levels 5, 11
  and 17 in both editions, so a spell keeps its dice for each tier (`Spell.CantripDamageDice`,
  `CantripDamage.DiceAt`); Eldritch Blast keeps 1d10 at every tier, each beam being an attack of
  its own. Levelled spells are left out (their damage depends on the slot), and so are the
  cantrips whose damage adds to a weapon's hit (Booming Blade, Green-Flame Blade), until weapons
  are modelled (#33). `BonusSpellcasting.AttackCantripsAsync` says which ability each is cast
  with: a feat's pick with the feat's, the race's own with the race's, one on the class's list
  or from the subclass with the class's, any other (a high elf fighter's Fire Bolt) with the
  race's. The character does not keep which pick gave a spell, so a race's pick that is also on
  the class's list counts as the class's. The calculator gives the attack bonus, or the save DC
  and the save's ability, and the dice at the character's level; the sheet
  (`Shared/AttacksTable.razor`) and the PDF's "Attacks & spellcasting" table show those rows.

## Languages

- Language ids are source-suffixed (`common-phb`, `common-xphb`): a 2014 character's are the
  PHB's, a 2024 one's the 2024 book's (`Language.SourceFor`). Race and class languages are stored as
  display names and background languages contain `"any"` placeholders (`Background.LanguageChoiceCount`); `LanguageResolver`
  resolves all three against the edition's languages, for `CharacterBuilder` and
  `ChooseLanguages` alike. What a player may pick is `ILanguageRepository.GetChoosableAsync`
  (`Language.ChoosableTypes`: any PHB language but the secret ones in 2014, the standard ones
  in 2024), and a pick the race, background, class or subclass already gives is refused.
- A class gives languages from a level (`Class.LanguageGrants`, a `jsonb` column): a druid
  Druidic, a rogue Thieves' Cant (`Class.NamedLanguagesAt`, added by `CharacterBuilder`), and
  picks (`Class.LanguageChoiceCountAt`): a 2024 rogue one, a 2024 ranger two at 2, a 2014 ranger
  one at 1, 6 and 14. 5etools has them only in the feature's text, which the generator's
  `ClassLanguageParser` reads; `ClassSeedDataTests` pins every class that has one. A subclass
  gives them the same way (`Subclass.LanguageGrants`, below).
- How many a draft owes is counted in one place, `CharacterDraft.LanguageChoicesOwed` (race,
  subrace, background, and the class and subclass by the level), for the step, `GET choices-owed` and finalize.
  Another class clears the picks, as another race or background does; another level keeps them,
  and finalize refuses a count that no longer fits.
- A character saved before its class's or subclass's picks were asked for has too few, or picked a
  language its subclass has come to give: its edit and level-up
  mark the languages step (`CharacterDraft.AskForMissingLanguages`, called by
  `CharacterEditStarter`), so a level-up that brings no pick of its own still has the step
  finalize needs.
- A known limit: a 2024 rogue or ranger may by the book take its class's picks from the rare
  languages too; the step offers the standard ones for every pick.

## What a subclass gives

- A subclass gives proficiencies and languages from a level (`Subclass.ProficiencyGrants` and
  `Subclass.LanguageGrants`, `jsonb` columns): fixed ones (a Tempest cleric's heavy armour), picks
  (a Lore bard's three skills), or a pick in place of one the character knows already
  (`ReplacementOptions`, `ReplacedWhenKnown`: an Armorer's smith's tools, a Path of the Giant
  barbarian's Giant). `GivesExpertise` adds expertise in the grant's skills, fixed or picked, never in a
  replacement: a Knowledge cleric's two, a Scout's Nature and Survival, a Purple Dragon Knight's
  Persuasion.
- 5etools has them only in the features' text, which the generator's `SubclassProficiencyParser` and
  `ClassLanguageParser` read. A run lists a sentence about a proficiency it cannot read and fails;
  `ClassSeedDataTests` pins every subclass that gives one.
- The skill and tool picks are made in the proficiencies step, after the race's, background's and
  class's, the languages in the languages step. A pick the character has already is refused in the
  step and at finalize (`ProficiencyPickCheck`), and `GET tool-choices` leaves it out. A class,
  tool or language pick the subclass gives by itself is refused too, so another is made in its place;
  a race's or feat's pick stays, as no step of the level-up that brings the subclass could change it.
- Where fewer options are left than the feature asks for, the count is what is left once the class's
  own skill picks have what they need (`ToolPicks.SlotsFor`), so both can always be made. The class's own
  count shrinks the same way (`ClassProficiencyPicks`, for the step, `GET choices-owed` and finalize): a
  2024 monk whose other skills are taken and whose Way of Mercy brings Insight. A choice with none left is not asked.
- A character saved before these were asked for lacks the picks, or has a pick its subclass has come
  to give. Its edit and level-up mark the proficiencies step (`CharacterDraft.AskForMissingProficiencies`,
  called by `CharacterEditStarter`) and the languages step, even at a level that brings no pick.
- A Cavalier or Samurai learns one language of the player's choice in place of its skill, if the
  player wants (`SubclassProficiencyGrant.LanguagesInstead`, read from "Alternatively, you learn
  one language of your choice"). The player says which in the class step, beside the subclass,
  as it comes before both the languages and the proficiencies step in a new character, an edit and a
  level-up (#200): `CharacterDraft.TakesLanguageInsteadOfSkill`. With it, `LanguageChoicesOwed`
  counts the language and `ToolPicks.SlotsFor` leaves the skill out, so both steps and finalize
  refuse both and neither by their counts; the class step and finalize refuse it for a subclass
  that offers no language (`CharacterDraftErrors.LanguageInsteadOfSkillNotOffered`). A level-up
  that picks the subclass has the languages step for it. It is false for a character saved before,
  which keeps its skill; changing it in an edit marks both steps.
- Left out: the weapons a Kensei or a 2014 Bladesinger picks (#33), saving throws (#180), and
  proficiencies that change after a rest (a Phantom's, a Knowledge cleric's Knowledge of the Ages).

## Armour class and hit points

- Armour is not modelled, so armour class is the unarmoured one and the sheet says so: 10 + DEX,
  or the class's or subclass's own when higher (`Class.UnarmoredArmorClass`, `Subclass.
  UnarmoredArmorClass`): a barbarian's 10 + DEX + CON and a monk's 10 + DEX + WIS (both
  editions), a draconic sorcerer's 13 + DEX (2014) or 10 + DEX + CHA (2024), and a 2024 Dance
  bard's or Noble Genies paladin's 10 + DEX + CHA. The generator reads them from the feature text, with whether a shield still
  allows it (a monk's and a Dance bard's do not), for when shields are modelled. Both handlers
  pass `Class.UnarmoredArmorClassesWith` through `CharacterStatsInput`; never check a class id.
- A race's natural armour (`Race.UnarmoredArmorClass`) joins them in `CharacterStatsInput.For`
  and the best one wins: a lizardfolk's, locathah's, autognome's, thri-kreen's and 2014 Plane
  Shift goblin's `Base + DEX` (13, 12, 13, 13, 11), a loxodon's 12 + CON with no Dexterity, a
  tortle's flat 17 (`UnarmoredArmorClass.AddsDexterity` off). A warforged's +1 (`Race.
  ArmorClassBonus`) is no way of its own: it is added to whichever applies. The generator reads
  both from the trait text (`UnarmoredArmorClassParser.ParseRace`, `ParseRaceBonus`), not from
  5etools data, which only tags the trait; `RaceSeedDataTests` pins each race. A shifter's +1
  applies only while shifted, so it is left out. A Simic hybrid's +1 (Carapace) is one of the
  level 5 Animal Enhancement picks, which the app does not ask for, so it is left out too.
- Hit points are the hit die's maximum at level 1, then for each later level the die's result
  the player kept (`CharacterDraft.HitDieResults`, `Character.HitDieResults`: rolled, in the app
  or with real dice, or the fixed value taken) or else the fixed value, the die's average rounded
  up. The CON modifier is added on the sheet, never stored, so a CON raised later raises every
  level. Both editions let the player roll or take the fixed value; the owner chose to offer
  both on every level-up (#28) and for each level a new character starts with above level 1
  (#141). Which levels the hit points step asks about is `CharacterDraft.HitDieLevels`: a
  level-up's new level only, or every level from 2 of a new character or an edit, so a level-1
  character has no such step. Rolling level 1 is a house rule and is not offered. The step takes
  the die and its fixed value (`Class.HitDieSize`, `Class.HitDieFixedValue`) from `GET choices-owed`.
  `SetHitDieResults` adds a level-up's one result to those kept, and replaces a new character's
  or an edit's, so a level left alone takes the fixed value. A lower level in step 1 drops the
  results above it, and another class drops them all.
- Hit points some choices add every level (Dwarven Toughness, a 2014 hill dwarf's and every
  2024 dwarf's; Draconic Resilience; Tough) are in `Domain/Services/HitPointBonuses`, by id,
  and so is the one-off 40 of the 2024 Boon of Fortitude (`HitPointBonuses.Flat`, added once
  whatever the level).
  `SeedDataIntegrityTests` checks both ways: the ids exist, and no trait, feature or feat of
  those names in the data belongs to a row the list leaves out, so a new book's bonus fails the
  build until the list names it.
  `CharacterStatsInput` has no defaults and `CharacterStatsInput.For` is the one place it is
  assembled, so the preview and the sheet cannot build it differently.
- What a class feature or feat adds to a check is in `Domain/Services/CheckBonuses`, by id, and the
  calculator applies it to skills without proficiency and to initiative: Jack of All Trades (half the
  proficiency bonus, rounded down, on every check), the 2014 Remarkable Athlete (half, rounded up, on
  STR, DEX and CON checks; the 2024 one gives advantage, so it is not listed), Alert (+5 initiative in
  2014, the proficiency bonus in 2024). Initiative is a Dexterity check, so the first two count there;
  the two features don't stack, the better applies. The features come from `CharacterStatsInput.FeatureIds`
  (the class's and subclass's up to the level), set in `For`.
- What a class feature or feat adds to speed is in `Domain/Services/SpeedBonuses`, by id, on top of
  the race's with its subrace's change: Unarmored Movement (+10 feet from level 2, +15 from 6, +20
  from 10, +25 from 14, +30 from 18; the data only says "as shown in the Monk table", so the steps
  are in `SpeedBonuses`), Fast Movement, Roving and the Scout's Superior Mobility (+10), and the feats
  Mobile and Speedy (+10), Squat Nimbleness (+5) and Boon of Speed (+30). The no-armour and
  no-heavy-armour conditions hold, as the sheet assumes no armour.

## Feats and the picks they bring

- A feat belongs to one edition (`Feat.Edition`; 2024 ones have a `Category`, "Origin" or
  "Epic Boon"). One in both keeps its book's name in each, and its id says which:
  `alert_2014`, `alert_2024`. Who may take one is `Feat.Prerequisites.FindUnmet`: level,
  ability minimums (racial bonuses count, and so does every improvement for a feat taken for
  one, but not for a race's own feat), race, class, and class features by name ("Fighting
  Style", "Spellcasting" or "Pact Magic", from `CharacterFeatures.ClassFeaturesFor`). What it
  cannot check (another feat, a campaign) is shown, not enforced. The improvements step's list
  asks `GET feat-eligibility` with the ability points it has spent so far, which
  `FeatPrerequisiteCheck.Eligibility` answers as the save would: a feat the character can't
  take is muted with what it needs and can't be picked, and one with an unchecked prerequisite
  says to check with the DM. The background's feat choice is not checked. Classes, subclasses, their
  features, races, backgrounds, spells and feats are generated from 5etools; Tasha's optional
  class features, and the choices the app does not ask for yet (a 2014 House Agent's set of
  tools), are left out.
- The skills or tools a feat lets the player pick are its `Choice` (`FeatChoice.IsProficiencyPick`:
  `skills`, Keen Mind's one of five, or `skills_tools`, Skilled's three; `FeatChoice.Allows`
  checks a pick, `Skill.IsSkill` for a skills one). They are picked in the improvements step,
  the background's feat (a Noble's Skilled) among them, and kept in
  `CharacterDraft.FeatProficiencyPicks`, one per such feat: the background's feat, then
  `SelectedFeatIds`, so Skilled taken twice has two. Another background feat or set of feats clears them, and a pick
  the race, background, class or another pick gives is refused as other proficiency picks are.
- Expertise counts the proficiency bonus twice on a skill the character is proficient in. A class
  gives it from a level (`Class.ExpertiseGrants`, a `jsonb` column): a rogue two at 1 and 6, a bard
  two at 3 and 10 (2014) or 2 and 9 (2024), a 2024 ranger one at 2 and two at 9, a 2024 wizard one
  of six skills at 2 (Scholar). `Class.ExpertiseChoiceAt` adds them up to one choice for the level.
  A feat gives one skill (`Feat.ExpertiseCount`: Prodigy, Skill Expert, Boon of Skill, Echoing
  Soul). A 2014 rogue may take thieves' tools; a tool has no number on the sheet, so it is only marked.
  The generator's `ClassExpertiseParser` reads the classes' from the feature text, and
  `ClassSeedDataTests` and `FeatSeedDataTests` pin who gives it. A subclass's comes
  with the skills it gives (below).
- The picks are made in the improvements step, the first one after every skill and where the feats
  that give one are taken, and kept in `CharacterDraft.ExpertisePicks`, one per class or feat by
  its id (`ExpertisePick.SourceId`). `ExpertisePicks.FindInvalidPick` refuses a pick without the
  proficiency or that has expertise already, in `ChooseExpertise` and at finalize alike; an earlier
  step may take the skill back afterwards. Another race, class, background or level in step 1 clears the
  picks with the improvements, and a feat no longer taken takes its own with it; a level-up keeps
  them and asks for the ones its level adds. The character keeps them merged in `Character.ExpertiseIds`.
- A character saved before expertise was asked for has no picks: its edit and level-up mark the
  improvements step (`CharacterDraft.AskForMissingExpertise`, called by `CharacterEditStarter`),
  so a level-up that brings no pick of its own still has the step finalize needs.
- Jack of All Trades and Remarkable Athlete apply only without proficiency, so they never add to expertise.
- A known limit: a feat's fixed expertise (Boon of Terror's Intimidation) and the 2024 Keen Mind's
  and Observant's, which give it for a skill the character already has, are not applied yet.
- Tools, instruments and gaming sets a race, background or class lets the player pick (a 2014
  dwarf's artisan's tools, a Criminal's gaming set, a bard's three instruments) are
  `ToolChoice`s on `Race`, `Background` and `Class`; a kind ("any gaming set") is every
  proficiency of that type in `Proficiencies.json` (`artisans_tools`, `musical-instrument`,
  `gaming_set`). They are picked in the proficiencies step and kept in `CharacterDraft.ToolPicks`,
  one list per choice in race, background, class, subclass order (`ToolPicks.SlotsFor`), and checked by
  `ChooseTools` and finalize alike. A subclass's skills are picked and kept there too.
- Spells a race or feat lets the player pick from a class list (a 2014 high elf's wizard
  cantrip, Magic Initiate's) are `BonusSpellChoice`s on `Race`, `Subrace` and `Feat`, picked in
  the spells step and kept in `CharacterDraft.RaceSpellIds` and `FeatSpells`, one pick per such
  feat in the character's feat order. `Character.FeatSpells` keeps the feat picks after
  finalize, so the sheet, like the review step, lists a feat taken twice twice, each with its
  own spells (`CharacterFeatEntries` pairs them for both). A feat or race whose data lets the
  player pick the spellcasting ability (`BonusSpellChoice.AbilityOptions`: the 2024 Magic
  Initiate's or 2024 high elf's INT, WIS or CHA) keeps the pick with its spells
  (`FeatSpellPick.AbilityId`, `CharacterDraft.RaceSpellAbilityId` and
  `Character.RaceSpellAbilityId`), and the sheet shows it with them. A race or subrace whose
  spells are all fixed but whose ability is a pick (a 2024 tiefling legacy, the 2024 drow
  lineage, most Monsters of the Multiverse races) lists the abilities in
  `SpellcastingAbilityOptions`, and the spells step asks for the ability alone.
  `Race.SpellcastingAbilityOptionsWith` says what a race and subrace together ask; one with a
  fixed ability asks nothing. `BonusSpells` lists what a draft owes and checks the
  picks, for `ChooseBonusSpells` and finalize alike; a background may fix its feat's list
  (`Background.FeatSpellListClassId`: an Acolyte's is the cleric's). A 2024 species that is
  "Small or Medium" keeps its pick in `CharacterDraft.Size`, a background that lets the player
  pick its feat in `BackgroundFeatId`, and Resilient's saving throw is the ability it raised
  (`FeatChoice.SavingThrow`). A Mist Wanderer must pick a Dark Gift (`Background.FeatChoiceCategory`);
  a 2024 Haunted One or Investigator may take one in place of its own feat
  (`Background.FeatAlternativeCategory`) and keeps its own without a pick. `Background.FeatIdWith`
  says which feat the character gets, and a pick for any other background is refused.
