using Brainy.E2E.Tests.Infrastructure;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace Brainy.E2E.Tests;

public sealed class TaskNavigationTests(BrainyE2EFixture fixture) : E2ETestBase(fixture)
{
    [Fact]
    public async Task TaskTitles_OpenDetailsInProjectContext()
    {
        await RunAsync(async page =>
        {
            await page.RegisterNewUserAsync(BaseUrl);
            await page.GetByRole(AriaRole.Button, new() { Name = "Skip the tour", Exact = true }).ClickAsync();
            await page.CreateAreaAsync(BaseUrl, "Product");
            await page.CreateProjectAsync(BaseUrl, "Launch checklist", "Product");
            await page.CreateTaskFromTodayAsync(BaseUrl, "Review launch checklist", "Launch checklist");

            await page.GotoAsync($"{BaseUrl}/tasks-hub");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await page.GetByText("Review launch checklist", new() { Exact = true }).First.WaitForAsync();

            var screenshotDirectory = Environment.GetEnvironmentVariable("BRAINY_NAVIGATION_SCREENSHOTS");
            if (!string.IsNullOrWhiteSpace(screenshotDirectory))
            {
                await page.ScreenshotAsync(new()
                {
                    Path = Path.Combine(screenshotDirectory, "tasks-hub-after.png"),
                    FullPage = true
                });
            }

            var taskLink = page.GetByRole(AriaRole.Link, new() { Name = "Review launch checklist", Exact = true }).First;
            var taskHref = await taskLink.GetAttributeAsync("href");
            Assert.Contains("?task=", taskHref);
            await taskLink.FocusAsync();
            await page.Keyboard.PressAsync("Enter");
            var titleField = page.GetByLabel("Title", new() { Exact = true });
            await Expect(titleField).ToHaveValueAsync("Review launch checklist");
            if (!string.IsNullOrWhiteSpace(screenshotDirectory))
            {
                await page.ScreenshotAsync(new()
                {
                    Path = Path.Combine(screenshotDirectory, "task-details-after.png"),
                    FullPage = true
                });
            }
            await page.GetByLabel("Description", new() { Exact = true }).FillAsync("Check the release notes");
            await page.GetByLabel("Add a subtask").FillAsync("Verify release notes");
            await page.GetByRole(AriaRole.Button, new() { Name = "Add", Exact = true }).ClickAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Save changes", Exact = true }).ClickAsync();
            await Expect(titleField).Not.ToBeVisibleAsync();
            await Expect(page).ToHaveURLAsync($"{BaseUrl}{taskHref!.Split('?')[0]}");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await page.GetByRole(AriaRole.Link, new() { Name = "Review launch checklist", Exact = true }).First.WaitForAsync();
            if (!string.IsNullOrWhiteSpace(screenshotDirectory))
            {
                await page.ScreenshotAsync(new()
                {
                    Path = Path.Combine(screenshotDirectory, "project-list-after.png"),
                    FullPage = true
                });
            }

            await page.GetByText("Board", new() { Exact = true }).ClickAsync();
            // Opening the same task again after closing the query-driven dialog must work.
            await page.GetByRole(AriaRole.Link, new() { Name = "Review launch checklist", Exact = true }).First.ClickAsync();
            await Expect(page).ToHaveURLAsync($"{BaseUrl}{taskHref}");
            await Expect(titleField).ToHaveValueAsync("Review launch checklist");
            await Expect(page.GetByLabel("Description", new() { Exact = true })).ToHaveValueAsync("Check the release notes");
            await page.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
            await Expect(titleField).Not.ToBeVisibleAsync();

            await page.Locator(".mud-tab").Filter(new() { HasText = "Tasks" }).ClickAsync();
            await page.GetByRole(AriaRole.Link, new() { Name = "Review launch checklist", Exact = true }).ClickAsync();
            await Expect(titleField).ToHaveValueAsync("Review launch checklist");
            await page.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
            await Expect(titleField).Not.ToBeVisibleAsync();

            await page.SetCurrentFocusAsync(BaseUrl, "Review launch checklist");
            await page.GotoAsync($"{BaseUrl}/today");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await page.GetByRole(AriaRole.Link, new() { Name = "Verify release notes", Exact = true }).First.ClickAsync();
            await Expect(titleField).ToHaveValueAsync("Verify release notes");
            await page.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();

            await page.GotoAsync($"{BaseUrl}/search?q=Review%20launch%20checklist");
            await page.GetByRole(AriaRole.Link).Filter(new() { HasText = "Review launch checklist" }).First.ClickAsync();
            await Expect(titleField).ToHaveValueAsync("Review launch checklist");
            await page.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
            await Expect(titleField).Not.ToBeVisibleAsync();
            var row = page.Locator(".tl-row").Filter(new() { HasText = "Review launch checklist" });
            await row.Locator(".tl-check").ClickAsync();
            await Expect(row).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("tl-row--done"));
            await Expect(page).ToHaveURLAsync($"{BaseUrl}{taskHref.Split('?')[0]}");
        });
    }

    [Fact]
    public async Task TaskDeepLink_RejectsWrongProjectAndAnotherUser()
    {
        await RunAsync(async page =>
        {
            await page.RegisterNewUserAsync(BaseUrl);
            await page.GetByRole(AriaRole.Button, new() { Name = "Skip the tour", Exact = true }).ClickAsync();
            await page.CreateAreaAsync(BaseUrl, "Product");
            await page.CreateProjectAsync(BaseUrl, "Launch", "Product");
            await page.CreateTaskFromTodayAsync(BaseUrl, "Private launch task", "Launch");
            await page.GotoAsync($"{BaseUrl}/tasks-hub");
            var link = page.GetByRole(AriaRole.Link, new() { Name = "Private launch task", Exact = true }).First;
            var taskHref = await link.GetAttributeAsync("href");
            Assert.NotNull(taskHref);

            await page.CreateProjectAsync(BaseUrl, "Unrelated project", "Product");
            await page.WaitForURLAsync("**/projects/*");
            var wrongProjectUrl = page.Url;
            await page.GotoAsync($"{wrongProjectUrl}?{taskHref.Split('?')[1]}");
            await Expect(page.GetByText("This task is unavailable in this project.", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByLabel("Title", new() { Exact = true })).Not.ToBeVisibleAsync();

            await page.GotoAsync($"{BaseUrl}{taskHref.Split('?')[0]}?task={Guid.NewGuid()}");
            await Expect(page.GetByText("This task is unavailable in this project.", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByLabel("Title", new() { Exact = true })).Not.ToBeVisibleAsync();

            await page.GotoAsync($"{BaseUrl}{taskHref.Split('?')[0]}");
            var taskRow = page.Locator(".tl-row").Filter(new() { HasText = "Private launch task" });
            await taskRow.Locator(".tl-action--archive").ClickAsync();
            await page.GetByLabel("Why archive? (optional)").FillAsync("Launch was cancelled");
            await page.Locator(".mud-dialog").GetByRole(AriaRole.Button, new() { Name = "Archive", Exact = true }).ClickAsync();
            await Expect(taskRow).Not.ToBeVisibleAsync();
            await page.GotoAsync($"{BaseUrl}{taskHref}");
            await Expect(page.GetByText("This task is unavailable in this project.", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByLabel("Title", new() { Exact = true })).Not.ToBeVisibleAsync();
            await page.GotoAsync($"{BaseUrl}/archives");
            var archiveRow = page.Locator(".arc-ledger-item").Filter(new() { HasText = "Private launch task" });
            await archiveRow.GetByRole(AriaRole.Button, new() { Name = "View", Exact = true }).ClickAsync();
            await Expect(page.GetByText("Archived context · Read only", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByText("Archived because: Launch was cancelled", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByLabel("Title", new() { Exact = true })).Not.ToBeVisibleAsync();
            await page.GetByRole(AriaRole.Button, new() { Name = "Close", Exact = true }).ClickAsync();

            await page.Context.ClearCookiesAsync();
            await page.RegisterNewUserAsync(BaseUrl);
            await page.GotoAsync($"{BaseUrl}{taskHref}");
            await Expect(page.GetByText("This task is unavailable in this project.", new() { Exact = true })).ToBeVisibleAsync();
            await Expect(page.GetByLabel("Title", new() { Exact = true })).Not.ToBeVisibleAsync();
            await Expect(page.GetByText("Private launch task", new() { Exact = true })).Not.ToBeVisibleAsync();
        });
    }
}
