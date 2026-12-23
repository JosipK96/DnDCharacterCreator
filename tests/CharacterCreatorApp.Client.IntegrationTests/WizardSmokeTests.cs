using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

using CharacterCreatorApp.Client.IntegrationTests.Fixtures;
using CharacterCreatorApp.Client.Pages.CharacterCreation;

using Microsoft.Playwright;

namespace CharacterCreatorApp.Client.IntegrationTests;

/// <summary>
/// A player's way through the real wizard: register with the invite code, sign in, and build a
/// character of each rules edition step by step, against the Api and its seeded database. The
/// steps' own rules are in the client's bUnit tests; this checks the pieces work together.
/// </summary>
[Collection(WizardHostGroup.Name)]
public partial class WizardSmokeTests(WizardHost host) : IAsyncLifetime
{
    private const string Password = "Mellon123";

    private readonly WizardHost _host = host;

    // What the browser said while the test ran: a page that stops on "An unhandled error has
    // occurred" says why only here, and the runner that fails it is not one to look at live
    private readonly List<string> _browserLog = [];
    private IBrowserContext _context = null!;
    private IPage _page = null!;

    // Set by the phone test: every step then checks the compact progress map and the page's width
    private bool _onAPhone;

    public async ValueTask InitializeAsync()
    {
        _context = await _host.Browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = _host.Address });

        // A WebAssembly app's load downloads and starts the runtime, so a step after a page load
        // gets longer; the assertions' own default (5 seconds) is too short for it on a slow runner
        _context.SetDefaultTimeout(30_000);
        Assertions.SetDefaultExpectTimeout(30_000);
        _page = await _context.NewPageAsync();

        // The handlers run on Playwright's thread, the test reads the list after it
        _page.Console += (_, message) => Log($"console.{message.Type}: {message.Text}");
        _page.PageError += (_, error) => Log($"pageerror: {error}");
        _page.RequestFailed += (_, request) => Log($"request failed: {request.Method} {request.Url} {request.Failure}");
        _page.Response += (_, response) =>
        {
            if (response.Status >= 400)
            {
                Log($"response {response.Status}: {response.Request.Method} {response.Url}");
            }
        };
    }

    public async ValueTask DisposeAsync()
    {
        // A failed run keeps a picture of where the wizard stopped, beside the test results
        if (TestContext.Current.TestState?.Result == TestResult.Failed)
        {
            TestContext.Current.AddAttachment(
                $"{TestContext.Current.Test?.TestDisplayName}.png",
                await _page.ScreenshotAsync(new PageScreenshotOptions { FullPage = true }),
                "image/png");

            string[] lines;

            lock (_browserLog)
            {
                lines = [.. _browserLog];
            }

            TestContext.Current.AddAttachment(
                $"{TestContext.Current.Test?.TestDisplayName}.browser.txt",
                string.Join(Environment.NewLine, lines));
        }

        await _context.DisposeAsync();
    }

    [Fact]
    public async Task Wizard_ForA2014Fighter_FinishesTheCharacterAndListsIt()
    {
        // Arrange
        await RegisterAndSignInAsync("wizard-2014");

        // Act
        await CreateGromAsync();

        // Assert
        await _page.GotoAsync("/characters");
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Grom", Exact = true })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Wizard_OnAPhone_ShowsTheCompactMapNeverScrollsSidewaysAndKeepsTapTargetsBigEnough()
    {
        // Arrange - a 375px-wide window, where the progress map folds to one line
        await _page.SetViewportSizeAsync(375, 812);
        _onAPhone = true;

        await _page.GotoAsync("/login");
        await Expect(_page.GetByRole(AriaRole.Button, new() { Name = "Sign In" })).ToBeVisibleAsync();
        await ExpectNoSidewaysScrollAsync();
        await _page.GotoAsync("/register");
        await Expect(_page.GetByRole(AriaRole.Button, new() { Name = "Create Account" })).ToBeVisibleAsync();
        await ExpectNoSidewaysScrollAsync();
        await RegisterAndSignInAsync("wizard-phone");

        // Act - each step checks itself on the way (NextAsync)
        await CreateGromAsync();

        // Assert - the sheet, the list and the account page fit as well
        await ExpectNoSidewaysScrollAsync();
        await _page.GotoAsync("/characters");
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Grom", Exact = true })).ToBeVisibleAsync();
        await ExpectNoSidewaysScrollAsync();
        await _page.GotoAsync("/account/password");
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Change password" })).ToBeVisibleAsync();
        await ExpectNoSidewaysScrollAsync();
    }

    [Fact]
    public async Task Edit_ThatRenamesTheCharacter_KeepsEveryOtherChoiceAndReplacesIt()
    {
        // Arrange
        await RegisterAndSignInAsync("wizard-edit");
        await CreateGromAsync();
        var sheet = new Uri(_page.Url).AbsolutePath;

        // Act: a new name, then every step as it opens: each has to hold what Grom was made
        // with, or its Next would stay disabled
        await _page.GetByRole(AriaRole.Button, new() { Name = "Edit Character" }).ClickAsync();
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Edit Grom" })).ToBeVisibleAsync();
        await Expect(_page.GetByPlaceholder("Enter your character's name")).ToHaveValueAsync("Grom");
        await _page.GetByPlaceholder("Enter your character's name").FillAsync("Grom the Bold");

        foreach (var step in WizardSteps.Names.Skip(1))
        {
            await NextAsync(step);
        }

        await _page.GetByRole(AriaRole.Button, new() { Name = "Save Changes" }).ClickAsync();

        // Assert: the same sheet, renamed, and one character on the list
        await _page.WaitForURLAsync($"**{sheet}");
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Grom the Bold", Exact = true })).ToBeVisibleAsync();
        await Expect(_page.GetByText("Half-Orc").First).ToBeVisibleAsync();

        await _page.GotoAsync("/characters");
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Grom the Bold", Exact = true })).ToBeVisibleAsync();
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Grom", Exact = true })).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task DownloadPdf_FromTheSheet_SavesTheCharacterSheetAsAPdf()
    {
        // Arrange
        await RegisterAndSignInAsync("wizard-pdf");
        await CreateGromAsync();

        // Act
        var download = await _page.RunAndWaitForDownloadAsync(() =>
            _page.GetByRole(AriaRole.Button, new() { Name = "Download PDF" }).ClickAsync());

        // Assert: the browser saves the API's PDF under the character's name
        Assert.Equal("Grom.pdf", download.SuggestedFilename);

        await using var file = await download.CreateReadStreamAsync();
        var header = new byte[4];
        await file.ReadExactlyAsync(header, TestContext.Current.CancellationToken);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(header));
    }

    [Fact]
    public async Task LevelUp_TwiceAsksOnlyWhatEachLevelBringsAndKeepsTheCharacter()
    {
        // Arrange
        await RegisterAndSignInAsync("wizard-level-up");
        await CreateGromAsync();
        var sheet = new Uri(_page.Url).AbsolutePath;

        // Act: a 2014 fighter's second level brings nothing but its hit points
        await _page.GetByRole(AriaRole.Button, new() { Name = "Level Up" }).ClickAsync();
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Level up Grom to level 2" })).ToBeVisibleAsync();
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Step 1: Hit Points" })).ToBeVisibleAsync();
        await _page.GetByRole(AriaRole.Button, new() { Name = "Take 6" }).ClickAsync();
        await LevelUpNextAsync("Review", 2);
        await SaveLevelUpAsync(sheet, "Level 2 Fighter");

        // The third brings the subclass too, and what any of them would: a Rune Knight's Giant, a
        // Battle Master's tools, the spells an Eldritch Knight would cast. A Champion has none
        await _page.GetByRole(AriaRole.Button, new() { Name = "Level Up" }).ClickAsync();
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Level up Grom to level 3" })).ToBeVisibleAsync();
        await _page.Locator("#hit-die-roll-3").FillAsync("8");
        await _page.Locator("#hit-die-roll-3").DispatchEventAsync("change");
        await LevelUpNextAsync("Class", 2);
        await Expect(_page.GetByRole(AriaRole.Button, new() { Name = "Change" })).ToHaveCountAsync(0);
        await PickAsync("Champion");
        await LevelUpNextAsync("Languages", 3);
        await Expect(_page.GetByText("No Language Choices")).ToBeVisibleAsync();
        await LevelUpNextAsync("Proficiencies", 4);
        await LevelUpNextAsync("Spells", 5);
        await Expect(_page.GetByText("No Spells Available")).ToBeVisibleAsync();
        await LevelUpNextAsync("Review", 6);
        await SaveLevelUpAsync(sheet, "Level 3 Fighter (Champion)");

        // Assert: still one Grom, at the new level
        await _page.GotoAsync("/characters");
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Grom", Exact = true })).ToHaveCountAsync(1);
        await Expect(_page.GetByText("Level 3 · 2014 rules")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Wizard_ForA2024Wizard_FinishesTheCharacterAndListsIt()
    {
        // Arrange
        await RegisterAndSignInAsync("wizard-2024");

        // Act: a human wizard, with a size, a skill and an Origin feat from the species, the
        // background's ability increases, languages, cantrips and spells to pick
        await StartCharacterAsync("Elara", "2024 rules");
        await PickAsync("Human");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Medium", Exact = true }).ClickAsync();
        await _page.GetByRole(AriaRole.Button, new() { Name = "Next: Choose Skills" }).ClickAsync();

        // The race's skills are a second page of the same step: wait for it, or the pick lands
        // on the size buttons still on screen (as it did on a slower CI runner)
        await Expect(_page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex("^Step 2: .+ Skill Proficiencies$") })).ToBeVisibleAsync();
        await PickFirstAsync(1);
        await NextAsync("Class");
        await PickAsync("Wizard");
        await NextAsync("Background");
        await PickAsync("Criminal");
        await _page.GetByRole(AriaRole.Combobox).Nth(0).SelectOptionAsync(new SelectOptionValue { Label = "Intelligence" });
        await _page.GetByRole(AriaRole.Combobox).Nth(1).SelectOptionAsync(new SelectOptionValue { Label = "Constitution" });
        await NextAsync("Languages");
        await PickFirstAsync(2);
        await NextAsync("Ability Scores");
        await StandardArrayAsync();
        await NextAsync("Proficiencies");
        await PickFirstAsync(2);
        await NextAsync("Improvements");
        await _page.GetByRole(AriaRole.Button, new() { Name = "Tough" }).ClickAsync();
        await NextAsync("Spells");
        await PickAsManyAsAllowedAsync("Cantrips");
        await PickAsManyAsAllowedAsync("Spells");
        await NextAsync("Review");
        await CreateAsync("Elara");

        // Assert
        await _page.GotoAsync("/characters");
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Elara", Exact = true })).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Wizard_WhenTheServerRefusesAPick_ShowsTheServersMessageOnTheStep()
    {
        // Arrange: the scores go out as a point buy no 27 points can pay for, so the real API
        // refuses them; the step has to show its reason rather than move on
        await RegisterAndSignInAsync("wizard-refused");
        await StartCharacterAsync("Grom", "2014 rules");
        await PickAsync("Half-Orc");
        await PickAsync("Standard Half-Orc");
        await NextAsync("Class");
        await PickAsync("Fighter");
        await NextAsync("Background");
        await PickAsync("Soldier");
        await NextAsync("Languages");
        await NextAsync("Ability Scores");
        await StandardArrayAsync();

        await _page.RouteAsync("**/ability-scores", route => route.ContinueAsync(new RouteContinueOptions
        {
            PostData = JsonSerializer.SerializeToUtf8Bytes(new
            {
                scores = new { STR = 15, DEX = 15, CON = 15, INT = 15, WIS = 15, CHA = 15 },
                method = "point-buy",
            }),
        }));

        // Act
        var refusal = await _page.RunAndWaitForResponseAsync(
            () => _page.GetByRole(AriaRole.Button, new() { Name = "Next: Proficiencies" }).ClickAsync(),
            response => response.Url.EndsWith("/ability-scores", StringComparison.Ordinal));

        // Assert
        Assert.Equal(400, refusal.Status);
        var problem = await refusal.JsonAsync();
        var reason = problem!.Value.GetProperty("errors")[0].GetProperty("detail").GetString()!;
        await Expect(_page.GetByText($"Failed to save ability scores: {reason}")).ToBeVisibleAsync();
        await Expect(_page.GetByRole(AriaRole.Heading, new() { Name = "Step 6: Ability Scores" })).ToBeVisibleAsync();
    }

    private static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);

    private void Log(string line)
    {
        lock (_browserLog)
        {
            _browserLog.Add($"{DateTime.UtcNow:HH:mm:ss.fff} {line}");
        }
    }

    [GeneratedRegex("^/character/[0-9a-f-]{36}$")]
    private static partial Regex CharacterSheetPath();

    private async Task RegisterAndSignInAsync(string userName)
    {
        await _page.GotoAsync("/register");
        await _page.Locator("#username").FillAsync(userName);
        await _page.Locator("#email").FillAsync($"{userName}@example.com");
        await _page.Locator("#password").FillAsync(Password);
        await _page.Locator("#confirmPassword").FillAsync(Password);
        await _page.Locator("#inviteCode").FillAsync(WizardHost.InviteCode);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Create Account" }).ClickAsync();

        await _page.WaitForURLAsync("**/login?registered=true");
        await _page.Locator("#email").FillAsync($"{userName}@example.com");
        await _page.Locator("#password").FillAsync(Password);
        await _page.GetByRole(AriaRole.Button, new() { Name = "Sign In" }).ClickAsync();
        await _page.WaitForURLAsync(url => !url.Contains("/login", StringComparison.Ordinal));
    }

    // A half-orc fighter, with skills, the Soldier's tool and a Fighting Style to pick; ends on his sheet
    private async Task CreateGromAsync()
    {
        await StartCharacterAsync("Grom", "2014 rules");
        await PickAsync("Half-Orc");
        await PickAsync("Standard Half-Orc");
        await NextAsync("Class");
        await PickAsync("Fighter");
        await NextAsync("Background");
        await PickAsync("Soldier");
        await NextAsync("Languages");
        await NextAsync("Ability Scores");
        await StandardArrayAsync();
        await NextAsync("Proficiencies");
        await PickFirstAsync(2);
        await PickToolAsync();
        await NextAsync("Improvements");
        await _page.GetByRole(AriaRole.Combobox).SelectOptionAsync(new SelectOptionValue { Label = "Defense" });
        await NextAsync("Spells");
        await Expect(_page.GetByText("No Spells Available")).ToBeVisibleAsync();
        await NextAsync("Review");
        await CreateAsync("Grom");
    }

    private async Task StartCharacterAsync(string name, string rules)
    {
        await _page.GotoAsync("/character/create");
        await _page.GetByPlaceholder("Enter your character's name").FillAsync(name);
        await _page.GetByRole(AriaRole.Button, new() { Name = rules }).ClickAsync();
        await NextAsync("Race");
    }

    // A room on a step: a race, class or background, by the name it shows
    private Task PickAsync(string name) =>
        _page.GetByRole(AriaRole.Button, new() { Name = name }).First.ClickAsync();

    // The first rows still open in a section of picks (skills, languages, spells)
    private async Task PickFirstAsync(int count, string? section = null)
    {
        var scope = section is null
            ? _page.Locator("body")
            : Section(_page.GetByRole(AriaRole.Heading, new() { Name = section, Exact = true }));

        // Picking one leaves the others open until the count is reached, so the indexes hold
        var open = scope.Locator("[data-testid=choice-row]:not([disabled])");

        for (var i = 0; i < count; i++)
        {
            await open.Nth(i).ClickAsync();
        }
    }

    // A section of picks: the room whose head holds the given heading
    private ILocator Section(ILocator heading) =>
        _page.Locator("[data-testid=choice-section]", new() { Has = heading }).Last;

    // A section's count box says how many the server allows ("0 of 6 chosen"); that many are picked
    private async Task PickAsManyAsAllowedAsync(string section)
    {
        var count = Section(_page.GetByRole(AriaRole.Heading, new() { Name = section, Exact = true })).Locator("[data-testid=choice-count]");
        var allowed = await count.GetAttributeAsync("data-total");

        await PickFirstAsync(int.Parse(allowed!, System.Globalization.CultureInfo.InvariantCulture), section);
    }

    // The first tool of the one tool choice the step offers ("Soldier: choose 1 tool")
    private Task PickToolAsync() =>
        Section(_page.Locator("h3", new() { HasTextRegex = new Regex("choose 1 tool") }))
            .Locator("[data-testid=choice-row]:not([disabled])").First.ClickAsync();

    private async Task StandardArrayAsync()
    {
        await _page.GetByRole(AriaRole.Button, new() { Name = "Standard Array" }).ClickAsync();
        await _page.GetByRole(AriaRole.Button, new() { Name = "Generate Standard Array" }).ClickAsync();

        foreach (var score in new[] { "15", "14", "13", "12", "10", "8" })
        {
            await _page.GetByRole(AriaRole.Button, new() { Name = score, Exact = true }).ClickAsync();
            await _page.GetByRole(AriaRole.Button, new() { Name = $"Assign {score}" }).First.ClickAsync();
        }
    }

    // Moves on only once the next step's heading shows, so the next pick is made on that step
    private async Task NextAsync(string step)
    {
        var number = WizardSteps.Names.ToList().IndexOf(step) + 1;

        var next = _page.GetByRole(AriaRole.Button, new() { Name = $"Next: {step}" });

        // A pick left undone keeps Next disabled; say so now rather than after the click's timeout
        await Expect(next).ToBeEnabledAsync(new() { Timeout = 5_000 });
        await next.ClickAsync();

        // Either the next step shows, or this one shows why the server refused the save
        var heading = _page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex($"^Step {number}: ") });
        var refusal = _page.Locator("[role=alert] p");
        await heading.Or(refusal).First.WaitForAsync();

        if (await refusal.IsVisibleAsync())
        {
            Assert.Fail($"Moving on to {step} was refused: {await refusal.InnerTextAsync()}");
        }

        if (_onAPhone)
        {
            await Expect(_page.GetByText($"Room {number} of {WizardSteps.Count}: {step}", new() { Exact = true })).ToBeVisibleAsync();
            await ExpectNoSidewaysScrollAsync();
        }
    }

    // At 375px wide nothing may push the page wider than the window, and nothing tapped is under 44px
    private async Task ExpectNoSidewaysScrollAsync()
    {
        var overflow = await _page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - window.innerWidth");

        Assert.True(overflow <= 0, $"{_page.Url} scrolls sideways by {overflow}px at 375px wide");

        // Every tap target on the page is big enough for a finger
        var tooSmall = await _page.EvaluateAsync<string[]>(
            """
            () => {
              const targets = document.querySelectorAll(
                'button, a[href], select, summary, input:not([type=hidden])');
              const small = [];
              for (const element of targets) {
                // A checkbox or radio is tapped through its label
                const target = element.matches('input[type=checkbox], input[type=radio]')
                  ? element.closest('label') ?? element
                  : element;
                const box = target.getBoundingClientRect();
                if (box.width === 0 || box.height === 0 || getComputedStyle(target).visibility === 'hidden') {
                  continue;
                }
                if (box.width < 44 - 0.5 || box.height < 44 - 0.5) {
                  const label = (target.getAttribute('aria-label') || target.innerText || target.id || '').trim().slice(0, 30);
                  small.push(`${target.tagName.toLowerCase()} "${label}" ${Math.round(box.width)}x${Math.round(box.height)}`);
                }
              }
              return small;
            }
            """);

        Assert.True(tooSmall.Length == 0, $"{_page.Url} has tap targets under 44x44px: {string.Join("; ", tooSmall)}");
    }

    // A level-up numbers its few steps as it shows them: the step comes up as "Step {shownAs}"
    private async Task LevelUpNextAsync(string step, int shownAs)
    {
        var next = _page.GetByRole(AriaRole.Button, new() { Name = $"Next: {step}" });
        await Expect(next).ToBeEnabledAsync(new() { Timeout = 5_000 });
        await next.ClickAsync();

        var heading = _page.GetByRole(AriaRole.Heading, new() { NameRegex = new Regex($"^Step {shownAs}: ") });
        var refusal = _page.Locator("[role=alert] p");
        await heading.Or(refusal).First.WaitForAsync();

        if (await refusal.IsVisibleAsync())
        {
            Assert.Fail($"Moving on to {step} was refused: {await refusal.InnerTextAsync()}");
        }
    }

    // Saving a level-up replaces the character, so the wizard goes back to the same sheet
    private async Task SaveLevelUpAsync(string sheet, string levelAndClass)
    {
        await _page.GetByRole(AriaRole.Button, new() { Name = "Save Changes" }).ClickAsync();
        await _page.WaitForURLAsync($"**{sheet}");
        await Expect(_page.GetByText(levelAndClass, new() { Exact = true })).ToBeVisibleAsync();
    }

    private async Task CreateAsync(string name)
    {
        await _page.GetByRole(AriaRole.Button, new() { Name = "Create Character" }).ClickAsync();
        await _page.WaitForURLAsync(url => CharacterSheetPath().IsMatch(new Uri(url).AbsolutePath));
        await Expect(_page.GetByText(name).First).ToBeVisibleAsync();
    }
}
