# Application

The D&D rules a handler checks are in `src/CharacterCreatorApp.Domain/CLAUDE.md`: read it before
changing a character creation step, `CharacterBuilder` or `DraftCompletenessChecker`.

## Structure

- The Application layer is CQRS over MediatR: use `ICommand`/`ICommandHandler` and
  `IQuery`/`IQueryHandler` from `Common/Abstractions`, not raw `IRequest`. One handler per file
  under `Features/<Area>/<UseCase>/`.
- MediatR stays on 12.4.1: 13 and later need a paid or registered license in production, and
  12.5.0 changes the pipeline delegate. Dependabot ignores it; move it only by hand.
- Inside Application, `Features/` holds only use cases and what a single feature area owns.
  Anything two areas share sits beside it: `Persistence/` (`IUnitOfWork` and the repository
  interfaces), `ReadModels/` (a subfolder per entity, `Races/`, `Spells/`..., which the
  Contracts' `Responses/` mirrors), `Errors/` (every `<Area>Errors`, one per entity or flow),
  `Validation/` (rules several validators share, `MustBeKnownEdition`), and `Common/` for plumbing
  that knows nothing about D&D (CQRS abstractions, pipeline behaviours, filtering, `IUserContext`).
- List queries take `FilterOptions<T>` from `Common/Filtering`.
- What several creation endpoints share lives in `Features/CharacterCreation/Shared`, beside the
  folders that are one endpoint each (`SetRace/`, `FinalizeCharacter/`...):
  - `Loaders/` fetches what a draft names by id. A step handler takes its race, class and
    background from `DraftSelectionsLoader` (`LoadClassAsync` when the step needs it and refuses
    without it, `LoadRaceIfChosenAsync` when it only takes it into account), never from the
    repositories itself. `DraftSourceLoader` loads everything at once for finalize and preview;
    `CharacterSheetContentLoader` resolves what the sheet lists.
  - `Choices/` says what a step offers and accepts, for the step's command, its GET query and
    finalize alike: `ToolPicks`, `ClassProficiencyPicks`, `FeatProficiencyPicks`, `ExpertisePicks`, `BonusSpells`, `SpellChoice`,
    `FightingStyleChoice`, `FeatPrerequisiteCheck`, `ProficiencyPickCheck`, `LanguageResolver`.
  - `Finalizing/` turns a finished draft into a character: `CharacterBuilder` builds it,
    `DraftCompletenessChecker` says what is still missing. Finalize and preview both use them —
    that is the point, so the review step cannot disagree with what finalize builds.
    `CharacterFeatEntries` lists the feats taken, one entry per take with its spells, and
    `BonusSpellcasting` says what the race's spells, the feats' picked spells and each damaging
    cantrip (`AttackCantripsAsync`, for the attacks table) are cast with, for the
    review step and the sheet alike.
- Editing a saved character (`StartCharacterEditCommandHandler`) opens a copy of its build as a
  new draft, dropping an edit left unsaved; finalize then replaces the character it names and
  deletes the old build. A level-up (`StartCharacterLevelUpCommandHandler`) opens it the same
  way (`CharacterEditStarter`, which also marks the spells step when the race asks for a
  spellcasting ability the build never picked, the languages step when the build's picks are
  not the number owed or repeat one given, the proficiencies step when a skill or tool pick is missing
  or repeated, and the improvements step when expertise is owed and not picked), then one level up; `SetHitPointsCommandHandler` keeps its hit
  die result (and a new character's or an edit's for each level from 2, `CharacterDraft.HitDieLevels`), and `SetCharacterClassCommandHandler` refuses another class in one. `ICharacterDraftRepository.GetByIdForUpdateAsync` finds only unfinished
  drafts, so no step, finalize or delete can touch a build; an edit is never the
  `GetIncompleteDraft` a new character resumes. A player has at most one unfinished new
  character: `CreateCharacterDraftCommandHandler` returns that draft rather than create a
  second (#90), and `GetIncompleteDraft` takes the newest should two already exist.
- A saved character's sheet, on the page and as a PDF, is loaded and worked out by one
  `CharacterDetailsLoader`, so the two cannot disagree. It returns a not-found error when the
  character's class, race, background, subclass or subrace can't be loaded, never a sheet built
  on fallbacks. What the sheet lists (proficiencies, features, spells, languages, feats) is
  resolved by `CharacterSheetContentLoader` and its numbers by `CharacterStatsInput.For`; the
  review step's preview calls the same two, so only the read models differ. The PDF is drawn behind
  `ICharacterSheetPdfRenderer`, so Application references no PDF library.
- Application reaches ASP.NET Core Identity through `IIdentityService`.

## Errors and validation  → docs/conventions/errors-and-validation.md

- Every error code is a static method on an `<Area>Errors` class, namespaced
  `"<Area>.<Reason>"`. Never write `Error.Validation("Some.Code", ...)` at a call site.
- Request-shape rules go in a FluentValidation validator, which `ValidationBehaviour`
  (`Application/Common/Behaviours`) runs in the pipeline. Every rule sets `.WithErrorCode(...)`
  from the `Codes` class nested in the matching `<Area>Errors`; without it the code is
  FluentValidation's validator name (`NotEmptyValidator`).
- Anything needing the database is a handler check, not a validator.
