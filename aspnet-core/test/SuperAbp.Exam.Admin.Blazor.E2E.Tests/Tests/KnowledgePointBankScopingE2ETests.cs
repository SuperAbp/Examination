using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using Volo.Abp.Uow;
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
        var token = Guid.NewGuid().ToString("N")[..8];
        var (bank1Id, bank1Title, bank1KpName, _, bank2Title, bank2KpName) = await SeedIsolatedBanksWithKnowledgePointsAsync(token);
        var newKnowledgePointName = $"E2E New Bank1 KP {token}";

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/question-banks");
            await page.WaitForHeadingAsync("Question Banks");
            await page.WaitForBlazorInteractiveAsync();

            // Search by unique bank title so this test never depends on page-1 ordering.
            await page.GetByLabel("Title", new PageGetByLabelOptions { Exact = true }).FillAsync(bank1Title);
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search", Exact = true }).ClickAsync();

            var bank1Row = page.Locator("table tbody tr", new PageLocatorOptions { HasTextString = bank1Title }).First;
            await bank1Row.WaitForAsync();
            await bank1Row.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Manage Knowledge Points" }).ClickAsync();

            await page.WaitForHeadingAsync("Knowledge Points");
            page.Url.ShouldContain($"/question-management/knowledge-points?questionBankId={bank1Id}");

            await page.WaitForVisibleTextAsync(bank1KpName);
            (await page.Locator("table tbody").InnerTextAsync()).ShouldNotContain(bank2KpName);

            // Create a new knowledge point inside Bank 1.
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Knowledge Point" }).First.ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog);
            await dialog.WaitForAsync();
            await dialog.GetByLabel("Name", new LocatorGetByLabelOptions { Exact = true }).FillAsync(newKnowledgePointName);
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Save", Exact = true }).ClickAsync();

            await page.WaitForVisibleTextAsync("Saved successfully");
            await page.WaitForVisibleTextAsync(newKnowledgePointName);

            // Switch to Bank 2 and confirm isolation.
            await page.SelectDropdownOptionAsync("Question Bank", bank2Title);
            await page.WaitForVisibleTextAsync(bank2KpName);
            var bank2Body = await page.Locator("table tbody").InnerTextAsync();
            bank2Body.ShouldNotContain(bank1KpName);
            bank2Body.ShouldNotContain(newKnowledgePointName);
        }
    }

    [Fact]
    public async Task QuestionEditForm_Should_Cascade_And_Reset_KnowledgePoints_When_Switching_QuestionBank()
    {
        var token = Guid.NewGuid().ToString("N")[..8];
        var (_, bank1Title, bank1KpName, _, bank2Title, bank2KpName) = await SeedIsolatedBanksWithKnowledgePointsAsync(token);
        var stem = $"E2E Cascade Question {token}";

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/question-management/questions/edit");
            await page.WaitForHeadingAsync("New Question");
            await page.WaitForBlazorInteractiveAsync();

            await page.SelectDropdownOptionAsync("Question Type", "Single Choice");
            await page.SelectDropdownOptionAsync("Question Bank", bank1Title);

            // Select Bank 1 knowledge point (Bank 2 knowledge point must not appear).
            var kpTrigger = page.GetByLabel("Knowledge Point", new PageGetByLabelOptions { Exact = true })
                .And(page.Locator(":visible"))
                .First;
            await kpTrigger.ClickAsync();
            await page.GetByText(bank1KpName, new PageGetByTextOptions { Exact = true })
                .And(page.Locator(":visible"))
                .Last
                .ClickAsync();
            (await page.GetByText(bank2KpName, new PageGetByTextOptions { Exact = true })
                .And(page.Locator(":visible"))
                .CountAsync()).ShouldBe(0);
            await page.Keyboard.PressAsync("Escape");

            // Switch to Bank 2 -> previous selection clears and Bank 2 knowledge point is selectable.
            await page.SelectDropdownOptionAsync("Question Bank", bank2Title);
            await kpTrigger.ClickAsync();
            var bank2KpOption = page.GetByText(bank2KpName, new PageGetByTextOptions { Exact = true })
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
            rowText.ShouldContain(bank2Title);
            rowText.ShouldContain(bank2KpName);
            rowText.ShouldNotContain(bank1KpName);
        }
    }

    private async Task<(Guid Bank1Id, string Bank1Title, string Bank1KpName, Guid Bank2Id, string Bank2Title, string Bank2KpName)>
        SeedIsolatedBanksWithKnowledgePointsAsync(string token)
    {
        var bank1Title = $"E2E KP Bank1 {token}";
        var bank2Title = $"E2E KP Bank2 {token}";
        var bank1KpName = $"E2E KP1 {token}";
        var bank2KpName = $"E2E KP2 {token}";

        using var scope = _fixture.Host.Services.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var questionBankManager = scope.ServiceProvider.GetRequiredService<QuestionBankManager>();
        var questionBankRepository = scope.ServiceProvider.GetRequiredService<IQuestionBankRepository>();
        var knowledgePointManager = scope.ServiceProvider.GetRequiredService<KnowledgePointManager>();
        var knowledgePointRepository = scope.ServiceProvider.GetRequiredService<IKnowledgePointRepository>();

        using var uow = uowManager.Begin();

        var bank1 = await questionBankManager.CreateAsync(bank1Title);
        var bank2 = await questionBankManager.CreateAsync(bank2Title);
        await questionBankRepository.InsertManyAsync([bank1, bank2], autoSave: true);

        var kp1 = await knowledgePointManager.CreateAsync(bank1.Id, bank1KpName);
        var kp2 = await knowledgePointManager.CreateAsync(bank2.Id, bank2KpName);
        await knowledgePointRepository.InsertManyAsync([kp1, kp2], autoSave: true);

        await uow.CompleteAsync();

        return (bank1.Id, bank1Title, bank1KpName, bank2.Id, bank2Title, bank2KpName);
    }
}
