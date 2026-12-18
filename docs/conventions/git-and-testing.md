# Git and testing workflow

## Git

- Work arrives through an issue, a branch and a pull request, never a push to `main`: the
  steps are in `docs/agents/issue-tracker.md`, and the attribution, identity and merge rules in
  the root CLAUDE.md's Git section.
- Commit messages are plain sentences saying what changed and why. No
  `feat(...)` / `fix(...)` prefixes, no padded bodies.
- Say what the change *fixes*, not just what it touches. "Apply ASIs, chosen
  languages and race skills when finalizing a character" is useful a year later;
  "update handler" is not.
- `main` should stay buildable. With `TreatWarningsAsErrors` on, "builds" means
  zero warnings.
- Do not commit while something still needs a look — a generated migration, for
  instance.
- Dependabot proposes NuGet and Actions updates monthly, and a fix for a package with a security
  advisory as soon as there is one; a workflow turns on auto-merge for its minor and patch
  updates. One that comes in through another package may still need a pin by hand
  (`Microsoft.Bcl.Cryptography`, #184). It never proposes a NuGet major update (a new .NET version is one) or
  StyleCop.Analyzers, whose next version adds rules the code does not follow yet: those move by
  hand, each in its own issue (#120).

## What is ignored

All of `.claude/`: the Claude Code skills (a clone of a separate private
repository), its worktrees and its local settings. The worktrees directory is a
Claude Code working area, not code that builds; editing anything in there has
no effect on the solution.

## Running the tests

```bash
dotnet test --solution CharacterCreatorApp.sln                     # everything
dotnet test --project tests/CharacterCreatorApp.Domain.UnitTests
dotnet test --project <Tests.csproj> --filter-class "*.FinalizeCharacterCommandHandlerTests"
dotnet test --project <Tests.csproj> --filter-method "*.Handle_WithACompleteDraft*"
```

`global.json` runs `dotnet test` on Microsoft.Testing.Platform (xunit.v3 4), so projects and
solutions are passed with `--project`/`--solution`, and xunit's `--filter-class`,
`--filter-method` and `--filter-trait` replace VSTest's `--filter "FullyQualifiedName~..."`.

| Project | Needs Docker |
|---|---|
| `CharacterCreatorApp.Domain.UnitTests` | no |
| `CharacterCreatorApp.Application.UnitTests` | no |
| `CharacterCreatorApp.Architecture.UnitTests` | no |
| `CharacterCreatorApp.SeedDataGenerator.UnitTests` | no |
| `CharacterCreatorApp.Infrastructure.IntegrationTests` | **yes** — Testcontainers starts PostgreSQL |
| `CharacterCreatorApp.Api.IntegrationTests` | **yes** |
| `CharacterCreatorApp.Client.UnitTests` | no — bUnit renders the wizard's steps in memory |
| `CharacterCreatorApp.Client.IntegrationTests` | **yes**, and Chromium, which the tests install on their first run |

Which test classes cover which area, and which of them need Docker, is in `tests/CLAUDE.md`.

If the integration tests fail with `DockerUnavailableException`, start Docker
Desktop and wait for the daemon rather than assuming the tests are broken.

## Test coverage

CI measures every test project with Microsoft.Testing.Platform's code-coverage extension, prints
line and branch coverage per assembly in the job log and summary, and keeps the Cobertura files
as the `coverage` run artifact. There is no browsable report: the numbers and the Cobertura files
are what a session reads to find untested code.

```bash
dotnet test --project tests/CharacterCreatorApp.Domain.UnitTests --coverage --coverage-output-format cobertura \
  --coverage-output CharacterCreatorApp.Domain.UnitTests.cobertura.xml --coverage-settings "$PWD/coverage.settings.xml" \
  --results-directory TestResults
pwsh scripts/Check-Coverage.ps1 -Path TestResults
```

- **What is counted** is set in `coverage.settings.xml` (XML comments in it break the runner, so
  the reasons are here): only the repository's own assemblies, not the test projects or packages;
  not `Migrations/`, `Program.cs`, `*.g.cs` or code marked `GeneratedCode`/`ExcludeFromCodeCoverage`.
  Read models and Contracts DTOs are counted: they are plain records that any test of the code
  using them reaches, and leaving them out would hide a mapping nobody tests.
- **The floors** are in `scripts/Check-Coverage.ps1`: Domain 90% and Application 83% line coverage,
  each measured from its own unit test project (`*.UnitTests.cobertura.xml`) so it needs no Docker.
  CI fails with the assembly and the numbers when one is below. Raise a floor when its coverage
  has gone up; never lower one to get a pull request green.
- Only the report named after an assembly's own unit test project counts toward its floor.
  Domain also appears in the Application report, and Application in the integration tests', where it is
  covered further; those numbers are for reading, not for the check.

## Mutation testing

Line coverage says what the tests run, not what they check. Stryker.NET changes the Domain code
one small piece at a time (a `>=` to `>`, an `&&` to `||`) and runs the Domain unit tests against
each change; a change no test fails on "survived", and points at a rule the tests do not pin.

```powershell
dotnet tool restore
cd tests/CharacterCreatorApp.Domain.UnitTests; dotnet stryker
```

- It runs on demand, never in CI: about a minute and a half on a laptop. The settings are in
  `tests/CharacterCreatorApp.Domain.UnitTests/stryker-config.json`, the tool's version in
  `.config/dotnet-tools.json`. It runs from the test project's folder because Stryker refuses a
  test project named in a folder that holds a solution.
- `"test-runner": "mtp"` is required: the default VSTest runner finds the tests but never runs
  them against a mutant on Microsoft.Testing.Platform, so every mutant "survives" and the score is 0%.
- The report is `StrykerOutput/<date>/reports/mutation-report.html` (and `.json`), ignored by git.
- Most survivors are not worth a test: a null-argument guard removed, an exception
  message emptied, a `First()` that cannot fail swapped for `FirstOrDefault()`. Strings in static
  fields (the `AbilityScore` names, the `HitPointBonuses` ids) also show as survived, which the
  sheet tests contradict for the ids, so read those with care. Look at survivors in the rules: an
  operator or condition changed in `Class`, `FeatPrerequisites`, `AbilityIncreaseChoice`,
  `CharacterStatsCalculator` or `CharacterDraft`.
- The score is a reading, not a gate (`"break": 0`). The first run, in #96, scored 72.45%.

## Running the app

The API needs its two secrets (see README.md) and a PostgreSQL instance. On
startup it applies pending migrations and seeds reference data, so a first run
against an empty database does the setup for you.

## The testing rules

They are in `tests/CLAUDE.md`, under "Writing a unit test". The short version:
mock only what reaches the database or the request, strict mocks with one `_cts`
token threaded through, pin the arguments the SUT forwards, assert exact values
and error codes, a rule that differs per class gets a row per class, and a
defect is reported rather than pinned by a test.
