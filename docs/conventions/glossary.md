# Glossary

D&D 5th Edition terms as this codebase uses them, and where each one lives.

## Character creation

| Term | Meaning | In the code |
|---|---|---|
| **Draft** | A character being built. Survives across sessions; becomes a `Character` when finalized | `CharacterDraft` |
| **Finalize** | Turning a completed draft into a character, or an edit draft into the character it edits. The draft is kept, completed | `FinalizeCharacterCommandHandler` |
| **Build** | The completed draft a character was made or last edited from: every choice it holds now, which the character itself keeps only merged. Never changed; it goes with the character | `CharacterDraft.CharacterId`, `ICharacterDraftRepository.GetBuildAsync` |
| **Edit** | A draft copied from a character's build (or, for an older character without one, from what it stores, its other steps marked as needing a pick). Finalizing it replaces the character in place; never the draft resumed for a new character | `CharacterDraft.StartEdit`, `CharacterDraft.ChoicesNeeded`, `DraftChoice`, `Character.ReplaceWith` |
| **Level-up** | An edit one level up that keeps every pick and asks only what the new level brings: its hit points, and a subclass, a language, a skill or tool, an improvement, spells, a Fighting Style or expertise where the class and subclass data give one. The class stays the same (another would be multiclassing) | `CharacterDraft.LevelUp`, `CharacterDraft.LevelUpChoices`, `Class.ChoicesGainedAt` |
| **Preview** | The character a draft *would* produce, worked out without saving | `PreviewCharacterQueryHandler` |

## The rulebook

| Term | Meaning | In the code |
|---|---|---|
| **Edition** | The 2014 rules or their 2024 revision. A character follows one, picked in the first step; the two share no ids | `RulesEdition`, `CharacterDraft.Edition` |
| **Book** | A sourcebook, by its 5etools code (`XGE`, `AU`). Every race, class, background, feat and spell has one, and a character uses only the books it allows | `Source`, `Books.json`, `CharacterDraft.AllowedSources` |
| **PHB** | Player's Handbook: the 2014 one (`PHB`) and the 2024 one (`XPHB` in the data). Every character may use its edition's, and its languages come from it | `RulesEdition.PlayersHandbook`, `Language.SourceFor` |
| **Race** | Dwarf, elf, human… A 2014 race grants ability bonuses and languages; the 2024 ones, called species, grant neither. Sometimes proficiencies and spells | `Race` |
| **Subrace** | A variant of a race — hill dwarf, high elf, standard or variant human; for a 2024 species its lineage, ancestry or legacy (drow lineage, black dragonborn). A race that has them needs one | `Subrace` |
| **Class** | Fighter, wizard, cleric… Determines hit die, saving throws and progression, and sometimes languages (a rogue's Thieves' Cant) | `Class` |
| **Subclass** | A specialisation within a class — Champion, School of Evocation, Life Domain. Chosen at a level that **differs by class**. Some give proficiencies, expertise or languages, or let the player pick them | `Subclass`, `Class.SubclassLevel`, `Subclass.ProficiencyGrants`, `Subclass.LanguageGrants` |
| **Background** | What the character did before adventuring. Grants proficiencies and languages, and a feature (2014) or three ability increases and an origin feat (2024) | `Background` |

## Numbers

| Term | Meaning | In the code |
|---|---|---|
| **Ability score** | One of the six: Strength, Dexterity, Constitution, Intelligence, Wisdom, Charisma. 1–20 in practice; an Epic Boon raises one to 30 | `AbilityScore`, keys `STR`…`CHA` |
| **Modifier** | `(score - 10) / 2`, rounded **down**, including below 10 | `CharacterStatsCalculator.GetAbilityModifier` |
| **Proficiency bonus** | +2 at levels 1–4, rising every four levels to +6 | `CharacterStatsCalculator.GetProficiencyBonus` |
| **Hit die** | The die a class rolls for hit points per level — `1d10` for a fighter | `Class.HitDie`, `Class.HitDieSize` |
| **Hit points** | Max die at level 1, then for each later level the die's result the player kept for it on creation or a level-up (rolled, or the fixed value taken), or the fixed value (the die's average rounded up) where none is kept, plus the CON modifier each level | `CharacterStatsCalculator`, `CharacterDraft.HitDieResults`, `CharacterDraft.HitDieLevels`, `Character.HitDieResults` |
| **AC** | Armour class. Unarmoured it is `10 + DEX`, or a class's or subclass's own when higher: a barbarian's 10 + DEX + CON, a monk's 10 + DEX + WIS, a draconic sorcerer's 13 + DEX (2014) or 10 + DEX + CHA (2024), a race's natural armour (a lizardfolk's 13 + DEX, a tortle's flat 17), plus a warforged's +1. Armour is not modelled | `CharacterStats.ArmorClass`, `Class.UnarmoredArmorClass`, `Subclass.UnarmoredArmorClass`, `Race.UnarmoredArmorClass`, `Race.ArmorClassBonus` |
| **Saving throw** | A roll to resist something. A class is proficient in exactly two, and the Resilient feat adds one | `Class.SavingThrowAbilityIds`, `Character.FeatSavingThrowAbilityIds` |
| **Passive Perception** | `10 + the Perception skill modifier` | `CharacterStats.PassivePerception` |

## Choices

| Term | Meaning | In the code |
|---|---|---|
| **Proficiency** | Something the character is trained in: a skill, a weapon, armour, a tool. Adds the proficiency bonus where it applies | `Proficiency`, `Type` of `skill`, `armor`, `weapon`, `tool`… |
| **Skill** | One of the eighteen: Athletics, Stealth, Perception… Each checked against a fixed ability | `Skill` |
| **Expertise** | Twice the proficiency bonus on a skill the character is proficient in. A rogue, a bard, a 2024 ranger, a 2024 wizard and some feats (Skill Expert) let the player pick it, in the improvements step. Some subclasses give it with their skills, fixed (a Scout) or picked in the proficiencies step (a Knowledge cleric) | `Class.ExpertiseChoiceAt`, `Feat.ExpertiseCount`, `SubclassProficiencyGrant.GivesExpertise`, `CharacterDraft.ExpertisePicks`, `Character.ExpertiseIds`, `SkillStat.HasExpertise` |
| **ASI** | Ability Score Improvement. Earned at class-specific levels; **either** +2 ability points **or** a feat | `Class.AsiLevels`, `CharacterDraft.AbilityScoreImprovements` |
| **Feat** | A special ability taken in place of an ASI, given by a background (a 2024 origin feat, or a Dark Gift a few RHW backgrounds let the player pick, some in place of their own), or picked for a race (a variant human's, a 2024 human's Origin feat). May have prerequisites, and may raise an ability | `Feat`, `CharacterDraft.SelectedFeatIds`, `Background.FeatId`, `Background.FeatIdWith`, `CharacterDraft.BackgroundFeatId`, `Race.BonusFeatsWith` |
| **Fighting Style** | A feat of the Fighting Style category that a class gives at a level (a fighter's at 1, a paladin's at 2), picked in the improvements step and kept apart from the ASI feats. The class and subclass data say how many are owed | `CharacterDraft.FightingStyleIds`, `CharacterFeatures.FightingStylesOwed` |
| **Ability increase** | +1 or +2 to an ability from a race, a 2024 background, a feat or an ASI. Some are fixed (a dwarf's CON +2), some the player places (a half-elf's two +1s) | `AbilityIncreaseChoice`, `FeatAbilityIncrease` |
| **Cantrip** | A spell of level 0, castable at will | Spell `Level == 0` |
| **Prepared spells** | The levelled spells a prepared caster can cast that day. A 2024 class's table gives the number; a 2014 cleric, druid, paladin or artificer prepares its spellcasting modifier plus its level (half of it for a paladin or artificer), at least one. The spells a class (a 2024 ranger's Hunter's Mark) or a domain or oath always has prepared come on top | `Class.SpellAllowanceAt`, `Spellcasting.PreparedSpellsLevelDivisor`, `Class.AlwaysPreparedSpellIdsAt` |
| **Spell slot** | What casting a levelled spell spends, so many of each spell level, back on a long rest. From the class's spell table, or the subclass's for a third caster (Eldritch Knight, Arcane Trickster). The sheet shows them; using them is not tracked | `ClassSpellProgression.SpellSlots`, `SubclassSpellProgression.SpellSlots`, `Class.SpellSlotsAt`, `CharacterStats.SpellSlots` |
| **Attack cantrip** | A cantrip that makes a spell attack or calls for a saving throw and deals damage (Fire Bolt, Sacred Flame), a row of the sheet's attacks table with its attack bonus or save DC and its dice at the character's level; its damage grows at levels 5, 11 and 17 | `CantripDamage`, `Spell.CantripDamageDice`, `BonusSpellcasting.AttackCantripsAsync`, `CharacterStats.Attacks` |
| **Spell save DC / spell attack bonus** | 8 + proficiency bonus + the spellcasting ability's modifier, and proficiency bonus + modifier: one pair per ability the character casts with, the class's first, then a race's spells or a feat's picked spells cast with another | `Class.SpellcastingAt`, `BonusSpellcasting`, `CharacterStats.Spellcasting` |
| **Pact Magic** | A warlock's slots: fewer, all of one spell level (the table's highest), back on a short rest. Shown apart from spell slots | `ClassSpellProgression.PactMagicSlots`, `PactMagicSlots`, `CharacterStats.PactMagic` |

## Hosting

| Term | Meaning | In the code |
|---|---|---|
| **Invite code** | The one code, set in the host's settings and given to the group by hand, that registering asks for. Unset, anyone may register. Wrong codes count toward the rate limit | `RegistrationSettings`, `InviteCodeGate` |
| **Sheet PDF** | A saved character's computed sheet as a PDF, on A4 or Letter | `ICharacterSheetPdfRenderer`, `GetCharacterSheetPdfQuery` |

## Terms that mean something specific here

**"any"** — in background language data this is a literal placeholder meaning
"the player picks one", not a language. `Background.LanguageChoiceCount` counts it and `CharacterBuilder` drops it and the
player's own choice fills the slot.

**Race language vs language id** — race and class languages are stored as display names
(`"Common"`); drafts store the ids of their edition's languages (`"common-phb"`,
`"common-xphb"`). See `ability-scores-and-ids.md`.

**Feature vs feat** — a *feature* comes automatically from a class, subclass or
2014 background (`Feature`, worked out by `CharacterFeatures`). A *feat* is
chosen in place of an ASI or given by a background (`Feat`, `Character.FeatIds`).
Easy to conflate; they are different tables.
