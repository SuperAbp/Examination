using System;
using System.Threading.Tasks;
using Microsoft.Playwright;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;

public static class PlaywrightPageExtensions
{
    public static Task<IResponse?> GotoDomLoadedAsync(this IPage page, string url)
    {
        return page.GotoAsync(url, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
    }

    public static Task WaitForVisibleTextAsync(this IPage page, string text)
    {
        return page.GetByText(text).And(page.Locator(":visible")).First.WaitForAsync();
    }

    public static Task WaitForHeadingAsync(this IPage page, string name)
    {
        return page.GetByRole(AriaRole.Heading, new PageGetByRoleOptions { Name = name }).WaitForAsync();
    }

    public static Task WaitForBlazorInteractiveAsync(this IPage page)
    {
        return page.Locator("[data-blazor-interactive='true']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached
        });
    }

    public static async Task WaitForButtonAsync(this IPage page, string name)
    {
        await page.WaitForBlazorInteractiveAsync();
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = name }).WaitForAsync();
    }

    public static Task SelectDropdownOptionAsync(this IPage page, string label, string optionText)
    {
        return page.SelectDropdownOptionAsync(page.Locator("body"), label, optionText);
    }

    public static async Task SelectDropdownOptionAsync(this IPage page, ILocator scope, string label, string optionText)
    {
        var trigger = scope.GetByLabel(label, new LocatorGetByLabelOptions { Exact = true })
            .And(page.Locator(":visible"))
            .First;
        await trigger.WaitForAsync();
        var option = page.GetByText(optionText, new PageGetByTextOptions { Exact = true })
            .And(page.Locator(":visible"))
            .Last;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await trigger.ClickAsync();
            try
            {
                await option.WaitForAsync(new LocatorWaitForOptions { Timeout = 3000 });
                break;
            }
            catch (TimeoutException) when (attempt < 4)
            {
                // Blazor Web App interactive circuit may still be hydrating after SSR.
            }
        }

        await option.ClickAsync();
    }
}
