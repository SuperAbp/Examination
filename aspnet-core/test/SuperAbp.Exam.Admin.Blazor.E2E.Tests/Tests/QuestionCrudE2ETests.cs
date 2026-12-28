using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class QuestionCrudE2ETests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public QuestionCrudE2ETests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Admin_Can_Create_SingleChoice_Question_And_Verify_Reload_Echo()
    {
        var stem = $"E2E Single Choice {Guid.NewGuid():N}";
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/edit");
            await page.WaitForHeadingAsync("New Question");

            await page.SelectDropdownOptionAsync("Question Type", "Single Choice");
            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank1Title);
            await page.GetByLabel("Question Content").FillAsync(stem);
            await page.GetByLabel("Analysis").FillAsync("Single choice analysis");

            var rows = page.Locator("table tbody tr");
            await rows.Nth(1).WaitForAsync();

            await rows.Nth(0).Locator("textarea").Nth(0).FillAsync("Option A");
            await rows.Nth(1).Locator("textarea").Nth(0).FillAsync("Option B");
            await rows.Nth(1).GetByRole(AriaRole.Checkbox, new LocatorGetByRoleOptions { Name = "Answer" }).CheckAsync();

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" }).ClickAsync();
            await page.WaitForVisibleTextAsync("Saved successfully");
            await page.WaitForHeadingAsync("Questions");

            await OpenQuestionEditFromListAsync(page, stem, "Single Choice");

            (await page.GetByLabel("Question Content").InputValueAsync()).ShouldBe(stem);
            (await page.GetByLabel("Analysis").InputValueAsync()).ShouldBe("Single choice analysis");

            var options = await ReadChoiceOptionsAsync(page);
            options.Count.ShouldBe(2);
            options["Option A"].ShouldBeFalse();
            options["Option B"].ShouldBeTrue();
        }
    }

    [Fact]
    public async Task Admin_Can_Create_MultiChoice_Question_And_Verify_Reload_Echo()
    {
        var stem = $"E2E Multi Choice {Guid.NewGuid():N}";
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/edit");
            await page.WaitForHeadingAsync("New Question");

            await page.SelectDropdownOptionAsync("Question Type", "Multiple Choice");
            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank1Title);
            await page.GetByLabel("Question Content").FillAsync(stem);
            await page.GetByLabel("Analysis").FillAsync("Multi choice analysis");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Answer" }).ClickAsync();
            var rows = page.Locator("table tbody tr");
            await rows.Nth(2).WaitForAsync();

            await rows.Nth(0).Locator("textarea").Nth(0).FillAsync("Multi A");
            await rows.Nth(0).GetByRole(AriaRole.Checkbox, new LocatorGetByRoleOptions { Name = "Answer" }).CheckAsync();
            await rows.Nth(1).Locator("textarea").Nth(0).FillAsync("Multi B");
            await rows.Nth(1).GetByRole(AriaRole.Checkbox, new LocatorGetByRoleOptions { Name = "Answer" }).CheckAsync();
            await rows.Nth(2).Locator("textarea").Nth(0).FillAsync("Multi C");
            await rows.Nth(2).Locator("textarea").Nth(0).BlurAsync();

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" }).ClickAsync();
            await page.WaitForVisibleTextAsync("Saved successfully");
            await page.WaitForHeadingAsync("Questions");

            await OpenQuestionEditFromListAsync(page, stem, "Multiple Choice");

            (await page.GetByLabel("Question Content").InputValueAsync()).ShouldBe(stem);
            var options = await ReadChoiceOptionsAsync(page);
            options.Count.ShouldBe(3);
            options["Multi A"].ShouldBeTrue();
            options["Multi B"].ShouldBeTrue();
            options["Multi C"].ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Admin_Can_Create_Judge_Question_And_Verify_Reload_Echo()
    {
        var stem = $"E2E Judge {Guid.NewGuid():N}";
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/edit");
            await page.WaitForHeadingAsync("New Question");

            await page.SelectDropdownOptionAsync("Question Type", "True or False");
            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank1Title);
            await page.GetByLabel("Question Content").FillAsync(stem);
            await page.GetByLabel("Analysis").FillAsync("Judge analysis");

            var rows = page.Locator("table tbody tr");
            await rows.Nth(1).WaitForAsync();
            (await rows.Nth(0).InnerTextAsync()).ShouldContain("对");
            (await rows.Nth(1).InnerTextAsync()).ShouldContain("错");

            // Switch answer to "错" (row 1)
            await rows.Nth(1).GetByRole(AriaRole.Checkbox, new LocatorGetByRoleOptions { Name = "Answer" }).CheckAsync();

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" }).ClickAsync();
            await page.WaitForVisibleTextAsync("Saved successfully");
            await page.WaitForHeadingAsync("Questions");

            await OpenQuestionEditFromListAsync(page, stem, "True or False");

            (await page.GetByLabel("Question Content").InputValueAsync()).ShouldBe(stem);
            var editRows = page.Locator("table tbody tr");
            (await editRows.CountAsync()).ShouldBe(2);

            var judgeOptions = new Dictionary<string, bool>(StringComparer.Ordinal);
            for (var i = 0; i < 2; i++)
            {
                var rowText = await editRows.Nth(i).Locator("td").Nth(1).InnerTextAsync();
                var isChecked = await editRows.Nth(i).GetByRole(AriaRole.Checkbox, new LocatorGetByRoleOptions { Name = "Answer" }).IsCheckedAsync();
                judgeOptions[rowText.Trim()] = isChecked;
            }

            judgeOptions["对"].ShouldBeFalse();
            judgeOptions["错"].ShouldBeTrue();
        }
    }

    [Fact]
    public async Task Admin_Can_Create_FillInTheBlanks_With_NonFixedOrder_Validation_And_Verify_Reload_Echo()
    {
        var stem = $"E2E Fill Blanks {Guid.NewGuid():N}";
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/edit");
            await page.WaitForHeadingAsync("New Question");

            await page.SelectDropdownOptionAsync("Question Type", "Fill In The Blanks");
            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank1Title);
            await page.GetByLabel("Question Content").FillAsync(stem);
            await page.GetByLabel("Analysis").FillAsync("Fill blanks analysis");

            // Add a 3rd blank answer so we have 3 options total
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Answer" }).ClickAsync();
            var rows = page.Locator("table tbody tr");
            await rows.Nth(2).WaitForAsync();

            await rows.Nth(0).Locator("textarea").Nth(0).FillAsync("BlankAlpha");
            await rows.Nth(1).Locator("textarea").Nth(0).FillAsync("BlankBeta");
            await rows.Nth(2).Locator("textarea").Nth(0).FillAsync("BlankGamma");
            await rows.Nth(2).Locator("textarea").Nth(0).BlurAsync();

            // Fixed Order defaults to true; Required Answer Count should be hidden initially
            var fixedOrderSwitch = page.GetByLabel("Fixed Order");
            (await fixedOrderSwitch.IsCheckedAsync()).ShouldBeTrue();
            (await page.GetByLabel("Required Answer Count").CountAsync()).ShouldBe(0);

            // Turn Fixed Order OFF -> Required Answer Count becomes visible
            await fixedOrderSwitch.UncheckAsync();
            var requiredCountInput = page.GetByLabel("Required Answer Count");
            await requiredCountInput.WaitForAsync();

            // Set Required Answer Count = 3, then remove the 3rd option so requiredAnswerCount (3) > options.Count (2)
            // to verify validation catches out-of-range required count
            await requiredCountInput.FillAsync("3");
            await requiredCountInput.BlurAsync();
            await rows.Nth(2).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Delete" }).ClickAsync();
            await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Delete" }).ClickAsync();
            await page.WaitForFunctionAsync("() => document.querySelectorAll('table tbody tr').length === 2");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" }).ClickAsync();
            await page.WaitForVisibleTextAsync("The Required Answer Count field is required.");
            page.Url.ShouldContain("/question-management/questions/edit");

            // Re-add 3rd option and configure valid Required Answer Count = 2
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Answer" }).ClickAsync();
            await rows.Nth(2).WaitForAsync();
            await rows.Nth(2).Locator("textarea").Nth(0).FillAsync("BlankGamma");
            await rows.Nth(2).Locator("textarea").Nth(0).BlurAsync();

            await requiredCountInput.FillAsync("2");
            await requiredCountInput.BlurAsync();

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" }).ClickAsync();
            await page.WaitForVisibleTextAsync("Saved successfully");
            await page.WaitForHeadingAsync("Questions");

            await OpenQuestionEditFromListAsync(page, stem, "Fill In The Blanks");

            (await page.GetByLabel("Question Content").InputValueAsync()).ShouldBe(stem);
            (await page.GetByLabel("Fixed Order").IsCheckedAsync()).ShouldBeFalse();
            (await page.GetByLabel("Required Answer Count").InputValueAsync()).ShouldBe("2");

            var editRows = page.Locator("table tbody tr");
            (await editRows.CountAsync()).ShouldBe(3);
            var blanks = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < 3; i++)
            {
                blanks.Add(await editRows.Nth(i).Locator("textarea").Nth(0).InputValueAsync());
            }

            blanks.ShouldContain("BlankAlpha");
            blanks.ShouldContain("BlankBeta");
            blanks.ShouldContain("BlankGamma");
        }
    }

    private static async Task<Dictionary<string, bool>> ReadChoiceOptionsAsync(IPage page)
    {
        var result = new Dictionary<string, bool>(StringComparer.Ordinal);
        var editRows = page.Locator("table tbody tr");
        var count = await editRows.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var text = await editRows.Nth(i).Locator("textarea").Nth(0).InputValueAsync();
            var isChecked = await editRows.Nth(i).GetByRole(AriaRole.Checkbox, new LocatorGetByRoleOptions { Name = "Answer" }).IsCheckedAsync();
            result[text] = isChecked;
        }
        return result;
    }

    private static async Task OpenQuestionEditFromListAsync(IPage page, string stem, string expectedTypeLabel)
    {
        await page.GetByLabel("Question Content").FillAsync(stem);
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search" }).ClickAsync();

        var row = page.Locator("table tbody tr", new PageLocatorOptions { HasTextString = stem }).First;
        await row.WaitForAsync();
        (await row.InnerTextAsync()).ShouldContain(expectedTypeLabel);

        await row.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Edit" }).ClickAsync();
        await page.WaitForHeadingAsync("Edit");
    }
}
