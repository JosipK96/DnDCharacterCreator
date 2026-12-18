# Which tests cover what

Run only the ones a change touches: `--filter-class` takes a pattern, so `"*SeedDataTests"` runs
every seed row test. "Docker" is whether the class starts a container; the seed-JSON and
migration tests live in an integration project but don't. How to write a test, and what the
projects need, is in `tests/CLAUDE.md`; the feature a change belongs to is found in `docs/code-map.md`.
| Area | Test classes | Project | Docker |
|---|---|---|---|
| **Domain rules**: drafts, their edits and level-ups, ability scores and increases, feats, races, classes and what a level brings, tools | `CharacterDraftTests`, `CharacterDraftEditTests`, `CharacterDraftBooksTests`, `CharacterDraftFeatAndRaceChoicesTests`, `CharacterDraftExpertiseTests`, `AbilityScoreTests`, `AbilityScoreMethodTests`, `AbilityIncreaseChoiceTests`, `FeatAbilityIncreaseTests`, `FeatCategoryTests`, `FeatChoiceTests`, `FeatPrerequisitesTests`, `RaceTests`, `ClassTests`, `BackgroundTests`, `ToolPicksTests` | Domain.UnitTests | no |
| **Sheet numbers**: the sheet's numbers and features | `CharacterStatsCalculatorTests`, `CharacterStatsInputTests`, `CharacterFeaturesTests`, `CharacterTests` | Domain.UnitTests | no |
| **Layering**: the rules from the root CLAUDE.md: Domain has no package, Application no ASP.NET Core or Contracts, the DbContext only in Infrastructure, no repository returns an `IQueryable` | `LayeringTests` (NetArchTest and reflection over the built assemblies; the Api entry point may name the context to migrate at startup) | Architecture.UnitTests | no |
| **Doc references**: backticked names in every CLAUDE.md, the README and `docs/` still declared in the code | `ClaudeMdReferencesTests` (allowlist inside, each with a reason) | Domain.UnitTests | no |
| **Step handlers**: wizard steps (one handler each), hit points among them | `Set*CommandHandlerTests` (`SetCharacterNameAndLevelCommandHandlerTests` among them), `Choose*CommandHandlerTests`, `BonusSpellsHandlersTests`, `ToolChoicesHandlersTests`, `GetFightingStylesQueryHandlerTests`, `GetExpertiseChoicesQueryHandlerTests`, `GetFeatEligibilityQueryHandlerTests`, `GetSpellAllowanceQueryHandlerTests`, `GetDraftChoicesOwedQueryHandlerTests` (what a draft owes the improvements, languages and hit points steps), `GetAbilityScoreRulesQueryHandlerTests` | Application.UnitTests | no |
| **Finalize and edit**: finalize (an edit and a level-up too), preview, the saved sheet, and opening a character for editing or a level-up | `FinalizeCharacterCommandHandlerTests`, `StartCharacterEditCommandHandlerTests`, `StartCharacterLevelUpCommandHandlerTests`, `FinalizeFeatAndRaceChoicesTests`, `PreviewCharacterQueryHandlerTests`, `BonusSpellsTests`, `BonusSpellcastingTests`, `CharacterFeatEntriesTests`, `CharacterSheetContentLoaderTests`, `CharacterDetailsLoaderTests`, `GetCharacterDetailsQueryHandlerTests`, `GetCharacterSheetPdfQueryHandlerTests` | Application.UnitTests | no |
| **Deleting**: a draft or a character | `DeleteCharacterDraftCommandHandlerTests`, `DeleteCharacterCommandHandlerTests` | Application.UnitTests | no |
| **Validators**: and the pipeline behaviours | `*ValidatorTests`, `ValidationBehaviourTests`, `LoggingBehaviourTests` | Application.UnitTests | no |
| **Sign-in handlers**: sign-in, registration and password recovery handlers | `LoginUserCommandHandlerTests`, `RegisterUserCommandHandlerTests`, `PasswordRecoveryHandlersTests` | Application.UnitTests | no |
| **Lookups**: and read models | `GetRacesQueryHandlerTests`, `GetHiddenOptionsQueryHandlerTests`, `SpellReadModelTests`, `PageOptionsTests` | Application.UnitTests | no |
| **Shared plumbing**: the response type and the entity base | `ResponseTests`, `EntityTests` | Domain.UnitTests | no |
| **Seed JSON**: content (ids, SRD text, rows per class and race) | `SeedDataIntegrityTests`, `ClassSeedDataTests`, `RaceSeedDataTests`, `BackgroundSeedDataTests`, `FeatSeedDataTests`, `SpellSeedDataTests` | Infrastructure.IntegrationTests | no |
| **Sheet PDF**: the character sheet PDF: page 1 on A4 and Letter, entries kept whole, slots, spell save DC and attack bonus, the attacks table | `CharacterSheetPdfRendererTests` (reads the PDF back with PdfPig) | Infrastructure.IntegrationTests | no |
| **Migrations**: the model snapshot in sync | `MigrationsTests` | Infrastructure.IntegrationTests | no |
| **Seeding**: seed rows into the database | `SeedServiceTests` | Infrastructure.IntegrationTests | **yes** |
| **Repositories**: and the EditCharacter migration's backfill | `CharacterDraftRepositoryTests`, `EditCharacterMigrationTests` | Infrastructure.IntegrationTests | **yes** |
| **Error reporting**: (#77) what the scrubber removes, the client-error endpoint, the owner's test error with the version, path and trace id on the event | `ErrorScrubberTests`, `ClientErrorReporterTests` (no Docker), `ErrorReportingTests`, `ThrowTestErrorCommandHandlerTests` (Application.UnitTests) | Api.IntegrationTests | `ErrorReportingTests` **yes** |
| **HTTP endpoints**: every controller | `CharacterDraftsControllerTests`, `CharactersControllerTests`, `LookupControllersTests`, `UsersControllerTests`, `PasswordRecoveryTests` (reset links, reset, change password) | Api.IntegrationTests | **yes** |
| **Client ability scores step**: point buy and the dice roll, score assignment | `PointBuyComponentTests`, `AbilityScoresStepTests`, `ScoreAssignmentTests` | Client.UnitTests | no |
| **Client race step**: ability increases, subraces, size, skills and same-named races | `RaceStepTests`, `RaceAbilityChoiceTests` | Client.UnitTests | no |
| **Client background step**: the background's ability increases | `BackgroundIncreasesTests` | Client.UnitTests | no |
| **Client class step**: the class step's rooms and key | `ClassStepTests` | Client.UnitTests | no |
| **Client improvements step**: improvements, which feats can be taken, Fighting Styles and expertise, the slots rebuilt from a saved draft | `ImprovementsStepTests`, `DraftImprovementsTests` | Client.UnitTests | no |
| **Client spells step**: spell counts | `SpellsStepTests` | Client.UnitTests | no |
| **Client name and level step**: name, level and books, with each step's note on the unticked ones | `NameAndLevelStepTests`, `HiddenOptionsNoteTests` (with the wizard's return from step 1) | Client.UnitTests | no |
| **Client hit points step**: hit points, a level-up's and a new character's above level 1 | `HitPointsStepTests` | Client.UnitTests | no |
| **Client languages step**: the count and the languages already known left out | `LanguagesStepTests` | Client.UnitTests | no |
| **Client proficiencies step**: skills without the background's and the tool picks | `ProficienciesStepTests` | Client.UnitTests | no |
| **Client review step**: the preview, blocking issue and spell save DC and attack bonus | `ReviewStepTests` | Client.UnitTests | no |
| **Client saved choices**: steps filled in from the draft, the marks of an edit, a level-up's flow | `SavedChoicesStepTests` | Client.UnitTests | no |
| **Client wizard host**: the entry flows (a new character, a resumed draft or a fresh start, an edit, a level-up), where cancelling and saving go, Create character asking to resume an unfinished draft only once step 1 is saved, the progress map's rooms and phone form | `WizardNavigatorTests` (the step Create character opens at and where each button goes), `ResumeDraftPromptTests`, `WizardProgressTests`, `CreateCharacterTests` | Client.UnitTests | no |
| **Client character sheet**: the numbers, lists, proficiency marks, edit, level-up, delete and Download PDF | `CharacterDetailsTests` | Client.UnitTests | no |
| **Client character list**: rooms, filters, empty state, paging, edit, level-up and delete | `CharacterListTests` | Client.UnitTests | no |
| **Client sheet and list actions**: the Edit, Level up and Delete both share: a second click while one starts, a failed call's message | `CharacterActionsTests` | Client.UnitTests | no |
| **Client sign-in pages**: signing in and registering with an invite code, the password pages | `AuthPagesTests`, `PasswordPagesTests` | Client.UnitTests | no |
| **Client shared pieces**: the message, room, choice and spell slot pieces | `MessageTests`, `RoomTests`, `ChoicePiecesTests`, `SpellSlotsPanelTests` | Client.UnitTests | no |
| **Client unhandled errors**: unhandled errors sent to the API | `ClientErrorLoggerProviderTests` | Client.UnitTests | no |
| **Client update prompt**: the update prompt | `UpdatePromptTests` | Client.UnitTests | no |
| **Wizard in a browser**: register, a 2014 and a 2024 character, an edit, two level-ups, a PDF download, a refused pick; and a 375×812 phone run of the wizard and the sheet that fails on sideways scroll or a tap target under 44×44px (`Wizard_OnAPhone_ShowsTheCompactMapNeverScrollsSidewaysAndKeepsTapTargetsBigEnough`) | `WizardSmokeTests` (Playwright, Chromium) | Client.IntegrationTests | **yes** |
| **Installable app**: `index.html` links the manifest, the manifest's name, start URL, display and icons | `InstallableAppTests` | Client.IntegrationTests | **yes** |
| **Generator parsing**: the seed data generator (5etools parsing, SRD filter, copies, race shapes) | `FiveEToolsMarkupTests`, `SrdTextTests`, `SourceBooksTests`, `FeatPrerequisiteParserTests`, `FiveEToolsCopyTests`, `SpellAttackReaderTests`, … | SeedDataGenerator.UnitTests | no |
| **Generator importers**: the importers, on small hand-written 5etools files in a temp folder (`FiveEToolsFolder`; no book text) | `ClassImporterTests`, `RaceImporterTests`, `FeatImporterTests`, `BackgroundImporterTests`, `SpellImporterTests`, `LanguageImporterTests`, `ProficiencyIndexTests`, `ToolChoiceReaderTests`, `ClassLanguageParserTests`, `ClassExpertiseParserTests`, `SeedWriterTests`, `FiveEToolsSourceTests` | SeedDataGenerator.UnitTests | no |
