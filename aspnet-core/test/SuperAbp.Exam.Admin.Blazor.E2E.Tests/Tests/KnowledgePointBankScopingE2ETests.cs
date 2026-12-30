using System;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class KnowledgePointBankScopingE2ETests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public KnowledgePointBankScopingE2ETests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Admin_Can_Open_Bank_KnowledgePoints_From_QuestionBanks_And_Manage_Isolated_Tree()
    {
        var newKnowledgePointName = $"E2E Bank1 KP {Guid.NewGuid():N}";
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/question-banks");
            await page.WaitForHeadingAsync("Question Banks");
            await page.WaitForBlazorInteractiveAsync();

            var bank1Row = page.Locator("table tbody tr", new PageLocatorOptions { HasTextString = _fixture.TestData.QuestionBank1Title }).First;
            await bank1Row.WaitForAsync();
            await bank1Row.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Manage Knowledge Points" }).ClickAsync();

            await page.WaitForHeadingAsync("Knowledge Points");
            page.Url.ShouldContain($"/question-management/knowledge-points?questionBankId={_fixture.TestData.QuestionBank1Id}");

            await page.WaitForVisibleTextAsync(_fixture.TestData.KnowledgePoint1Name);
            (await page.Locator("table tbody").InnerTextAsync()).ShouldNotContain(_fixture.TestData.KnowledgePointBank2Name);

            // Create a new knowledge point inside Bank 1.
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Knowledge Point" }).First.ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog);
            await dialog.WaitForAsync();
            await dialog.GetByLabel("Name", new LocatorGetByLabelOptions { Exact = true }).FillAsync(newKnowledgePointName);
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Save", Exact = true }).ClickAsync();

            await page.WaitForVisibleTextAsync("Saved successfully");
            await page.WaitForVisibleTextAsync(newKnowledgePointName);

            // Switch to Bank 2 and confirm isolation.
            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank2Title);
            await page.WaitForVisibleTextAsync(_fixture.TestData.KnowledgePointBank2Name);
            var bank2Body = await page.Locator("table tbody").InnerTextAsync();
            bank2Body.ShouldNotContain(_fixture.TestData.KnowledgePoint1Name);
            bank2Body.ShouldNotContain(newKnowledgePointName);
        }
    }

    [Fact]
    public async Task QuestionEditForm_Should_Cascade_And_Reset_KnowledgePoints_When_Switching_QuestionBank()
    {
        var stem = $"E2E Cascade Question {Guid.NewGuid():N}";
        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/edit");
            await page.WaitForHeadingAsync("New Question");
            await page.WaitForBlazorInteractiveAsync();

            await page.SelectDropdownOptionAsync("Question Type", "Single Choice");
            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank1Title);

            // Select Bank 1 knowledge point (Bank 2 knowledge point must not appear).
            var kpTrigger = page.GetByLabel("Knowledge Point", new PageGetByLabelOptions { Exact = true })
                .And(page.Locator(":visible"))
                .First;
            await kpTrigger.ClickAsync();
            await page.GetByText(_fixture.TestData.KnowledgePoint1Name, new PageGetByTextOptions { Exact = true })
                .And(page.Locator(":visible"))
                .Last
                .ClickAsync();
            (await page.GetByText(_fixture.TestData.KnowledgePointBank2Name, new PageGetByTextOptions { Exact = true })
                .And(page.Locator(":visible"))
                .CountAsync()).ShouldBe(0);
            await page.Keyboard.PressAsync("Escape");

            // Switch to Bank 2 -> previous selection clears and Bank 2 knowledge point is selectable.
            await page.SelectDropdownOptionAsync("Question Bank", _fixture.TestData.QuestionBank2Title);
            await kpTrigger.ClickAsync();
            var bank2KpOption = page.GetByText(_fixture.TestData.KnowledgePointBank2Name, new PageGetByTextOptions { Exact = true })
                .And(page.Locator(":visible"))
                .Last;
            await bank2KpOption.WaitForAsync();
            await bank2KpOption.ClickAsync();
            await page.Keyboard.PressAsync("Escape");

            await page.GetByLabel("Question Content").FillAsync(stem);
            var rows = page.Locator("table tbody tr");
            await rows.Nth(1).WaitForAsync();
            await rows.Nth(0).Locator("textarea").Nth(0).FillAsync("Option A");
            await rows.Nth(0).GetByRole(AriaRole.Checkbox, new LocatorGetByRoleOptions { Name = "Answer" }).CheckAsync();
            await rows.Nth(1).Locator("textarea").Nth(0).FillAsync("Option B");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit" }).ClickAsync();
            await page.WaitForVisibleTextAsync("Saved successfully");
            await page.WaitForHeadingAsync("Questions");

            await page.GetByLabel("Question Content").FillAsync(stem);
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search" }).ClickAsync();
            var createdRow = page.Locator("table tbody tr", new PageLocatorOptions { HasTextString = stem }).First;
            await createdRow.WaitForAsync();
            var rowText = await createdRow.InnerTextAsync();
            rowText.ShouldContain(_fixture.TestData.QuestionBank2Title);
            rowText.ShouldContain(_fixture.TestData.KnowledgePointBank2Name);
            rowText.ShouldNotContain(_fixture.TestData.KnowledgePoint1Name);
        }
    }
}
