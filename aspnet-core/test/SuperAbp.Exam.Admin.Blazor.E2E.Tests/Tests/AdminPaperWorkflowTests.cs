using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Shouldly;
using SuperAbp.Exam.Admin.Blazor.E2E.Auth;
using SuperAbp.Exam.Admin.Blazor.E2E.Fixtures;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.PaperManagement.Papers;
using SuperAbp.Exam.Permissions;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp.Uow;
using Xunit;

namespace SuperAbp.Exam.Admin.Blazor.E2E.Tests;

[Collection(ExamAdminBlazorE2ECollection.Name)]
public class AdminPaperWorkflowTests
{
    private readonly ExamAdminBlazorE2EFixture _fixture;

    public AdminPaperWorkflowTests(ExamAdminBlazorE2EFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Paper_Create_And_Edit_Routes_And_Api_Enforce_FineGrained_Permissions()
    {
        // 1. User with only Papers.Default: can view list, blocked from create/edit routes and mutating APIs.
        var readerIdentity = TestAuthIdentity.WithPermissions(
            "e2e-paper-reader",
            ExamPermissions.Papers.Default);

        var (readerContext, readerPage) = await _fixture.CreateAuthenticatedPageAsync(readerIdentity);
        await using (readerContext)
        {
            await readerPage.GotoDomLoadedAsync("/paper-management/papers");
            await readerPage.WaitForHeadingAsync("Papers");
            await readerPage.WaitForVisibleTextAsync(_fixture.TestData.Paper1Name);
            (await readerPage.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Paper" }).CountAsync()).ShouldBe(0);

            var createFixedResponse = await readerPage.GotoDomLoadedAsync($"/paper-management/papers/create/{PaperType.Fixed.Value}");
            createFixedResponse.ShouldNotBeNull();
            createFixedResponse.Ok.ShouldBeFalse();
            readerPage.Url.ShouldContain("/Account/AccessDenied");

            var createRandomResponse = await readerPage.GotoDomLoadedAsync($"/paper-management/papers/create/{PaperType.Random.Value}");
            createRandomResponse.ShouldNotBeNull();
            createRandomResponse.Ok.ShouldBeFalse();
            readerPage.Url.ShouldContain("/Account/AccessDenied");

            var editResponse = await readerPage.GotoDomLoadedAsync($"/paper-management/papers/edit/{_fixture.TestData.Paper1Id}/{PaperType.Fixed.Value}");
            editResponse.ShouldNotBeNull();
            editResponse.Ok.ShouldBeFalse();
            readerPage.Url.ShouldContain("/Account/AccessDenied");

            var readerHeaders = await BuildAjaxHeadersAsync(readerContext);
            var validPayload = BuildValidFixedPaperPayload();

            var postApi = await readerContext.APIRequest.PostAsync(
                "/api/paper",
                new APIRequestContextOptions
                {
                    Headers = readerHeaders,
                    DataObject = validPayload
                });
            postApi.Status.ShouldBe((int)HttpStatusCode.Forbidden);

            var putApi = await readerContext.APIRequest.PutAsync(
                $"/api/paper/{_fixture.TestData.Paper1Id}",
                new APIRequestContextOptions
                {
                    Headers = readerHeaders,
                    DataObject = validPayload
                });
            putApi.Status.ShouldBe((int)HttpStatusCode.Forbidden);

            var deleteApi = await readerContext.APIRequest.DeleteAsync(
                $"/api/paper/{_fixture.TestData.Paper1Id}",
                new APIRequestContextOptions { Headers = readerHeaders });
            deleteApi.Status.ShouldBe((int)HttpStatusCode.Forbidden);
        }

        // 2. User with Papers.Default + Papers.Create: can access create route, blocked from edit route & PUT API.
        var creatorIdentity = TestAuthIdentity.WithPermissions(
            "e2e-paper-creator",
            ExamPermissions.Papers.Default,
            ExamPermissions.Papers.Create);

        var (creatorContext, creatorPage) = await _fixture.CreateAuthenticatedPageAsync(creatorIdentity);
        await using (creatorContext)
        {
            await creatorPage.GotoDomLoadedAsync($"/paper-management/papers/create/{PaperType.Fixed.Value}");
            await creatorPage.WaitForHeadingAsync("New Paper");

            var editResponse = await creatorPage.GotoDomLoadedAsync($"/paper-management/papers/edit/{_fixture.TestData.Paper1Id}/{PaperType.Fixed.Value}");
            editResponse.ShouldNotBeNull();
            editResponse.Ok.ShouldBeFalse();
            creatorPage.Url.ShouldContain("/Account/AccessDenied");

            var creatorHeaders = await BuildAjaxHeadersAsync(creatorContext);
            var putApi = await creatorContext.APIRequest.PutAsync(
                $"/api/paper/{_fixture.TestData.Paper1Id}",
                new APIRequestContextOptions
                {
                    Headers = creatorHeaders,
                    DataObject = BuildValidFixedPaperPayload()
                });
            putApi.Status.ShouldBe((int)HttpStatusCode.Forbidden);
        }

        // 3. User with Papers.Default + Papers.Update: can access edit route, blocked from create route & POST API.
        var editorIdentity = TestAuthIdentity.WithPermissions(
            "e2e-paper-editor",
            ExamPermissions.Papers.Default,
            ExamPermissions.Papers.Update);

        var (editorContext, editorPage) = await _fixture.CreateAuthenticatedPageAsync(editorIdentity);
        await using (editorContext)
        {
            await editorPage.GotoDomLoadedAsync($"/paper-management/papers/edit/{_fixture.TestData.Paper1Id}/{PaperType.Fixed.Value}");
            await editorPage.WaitForHeadingAsync("Edit");

            var createResponse = await editorPage.GotoDomLoadedAsync($"/paper-management/papers/create/{PaperType.Fixed.Value}");
            createResponse.ShouldNotBeNull();
            createResponse.Ok.ShouldBeFalse();
            editorPage.Url.ShouldContain("/Account/AccessDenied");

            var editorHeaders = await BuildAjaxHeadersAsync(editorContext);
            var postApi = await editorContext.APIRequest.PostAsync(
                "/api/paper",
                new APIRequestContextOptions
                {
                    Headers = editorHeaders,
                    DataObject = BuildValidFixedPaperPayload()
                });
            postApi.Status.ShouldBe((int)HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Admin_Can_Create_Fixed_Paper_Select_Questions_Calculate_Scores_And_Echo_On_Edit()
    {
        var token = Guid.NewGuid().ToString("N");
        var questionPrefix = $"E2E Fixed {token}";
        var q1Content = $"{questionPrefix} Q1";
        var q2Content = $"{questionPrefix} Q2";
        var q3Content = $"{questionPrefix} Q3";
        var paperName = $"E2E Fixed Paper {token}";
        const string paperDescription = "Fixed paper E2E description";
        const string section1Title = "Part A Single & Multi";
        const string section2Title = "Part B True or False";

        // Seed dedicated questions for this test so QuestionSelectDialog search is 100% isolated from other tests.
        using (var scope = _fixture.Host.Services.CreateScope())
        {
            var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var questionRepository = scope.ServiceProvider.GetRequiredService<IQuestionRepository>();
            var questionManager = scope.ServiceProvider.GetRequiredService<QuestionManager>();

            using var uow = uowManager.Begin();
            var q1 = await questionManager.CreateAsync(_fixture.TestData.QuestionBank1Id, QuestionType.SingleSelect, q1Content);
            q1.AddOption(Guid.NewGuid(), "Option A", true);
            q1.AddOption(Guid.NewGuid(), "Option B", false);
            await questionRepository.InsertAsync(q1, autoSave: true);

            var q2 = await questionManager.CreateAsync(_fixture.TestData.QuestionBank1Id, QuestionType.MultiSelect, q2Content);
            q2.AddOption(Guid.NewGuid(), "Option A", true);
            q2.AddOption(Guid.NewGuid(), "Option B", true);
            q2.AddOption(Guid.NewGuid(), "Option C", false);
            await questionRepository.InsertAsync(q2, autoSave: true);

            var q3 = await questionManager.CreateAsync(_fixture.TestData.QuestionBank1Id, QuestionType.Judge, q3Content);
            q3.AddOption(Guid.NewGuid(), "对", true);
            q3.AddOption(Guid.NewGuid(), "错", false);
            await questionRepository.InsertAsync(q3, autoSave: true);

            await uow.CompleteAsync();
        }

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/paper-management/papers");
            await page.WaitForHeadingAsync("Papers");
            await page.WaitForVisibleTextAsync(_fixture.TestData.Paper1Name);

            // Open paper type dialog and choose Fixed Questions
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Paper" }).ClickAsync();
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Fixed Questions" }).ClickAsync();
            await page.WaitForButtonAsync("Add Section");
            page.Url.ShouldContain($"/paper-management/papers/create/{PaperType.Fixed.Value}");

            // Fill paper metadata
            await page.GetByLabel("Name", new PageGetByLabelOptions { Exact = true }).FillAsync(paperName);
            await page.GetByLabel("Description", new PageGetByLabelOptions { Exact = true }).FillAsync(paperDescription);

            // Section 1: add section, configure title & score each = 5, select 2 questions
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Add Section" }).ClickAsync();
            var titleInputs = page.GetByLabel("Title", new PageGetByLabelOptions { Exact = true });
            await titleInputs.Nth(0).FillAsync(section1Title);
            var scoreEachInputs = page.GetByLabel("Score Each", new PageGetByLabelOptions { Exact = true });
            await scoreEachInputs.Nth(0).FillAsync("5");
            await scoreEachInputs.Nth(0).PressAsync("Tab");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Select Questions" }).Nth(0).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog);
            await dialog.WaitForAsync();
            await dialog.GetByLabel("Question Content", new LocatorGetByLabelOptions { Exact = true }).FillAsync(questionPrefix);
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Search", Exact = true }).ClickAsync();
            await Assertions.Expect(dialog.Locator("tbody tr")).ToHaveCountAsync(3);
            await dialog.GetByText(q1Content).WaitForAsync();
            await dialog.GetByText(q2Content).WaitForAsync();

            await dialog.Locator("tr", new LocatorLocatorOptions { HasText = q1Content })
                .GetByRole(AriaRole.Checkbox).ClickAsync();
            await dialog.Locator("tr", new LocatorLocatorOptions { HasText = q2Content })
                .GetByRole(AriaRole.Checkbox).ClickAsync();

            var submitSelectedBtn = dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Submit Selected (2)" });
            await submitSelectedBtn.WaitForAsync();
            await submitSelectedBtn.ClickAsync();

            await page.WaitForVisibleTextAsync(q1Content);
            await page.WaitForVisibleTextAsync(q2Content);
            await page.WaitForVisibleTextAsync("Total 2 Count");
            await page.WaitForVisibleTextAsync("10");

            // Verify CSS isolation is loaded (option box has flex layout + solid border) and no per-question Score input exists
            (await page.GetByLabel("Score", new PageGetByLabelOptions { Exact = true }).CountAsync()).ShouldBe(0);
            var firstOptionStyle = await page.Locator(".question-options .option").First
                .EvaluateAsync<string>("el => { const s = getComputedStyle(el); return `${s.display}|${s.borderTopStyle}`; }");
            firstOptionStyle.ShouldBe("flex|solid");

            // Verify first question hides Move Up, second question hides Move Down
            var questionItems = page.Locator(".paper-question-item");
            await Assertions.Expect(questionItems).ToHaveCountAsync(2);
            (await questionItems.Nth(0).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Move Up" }).CountAsync()).ShouldBe(0);
            (await questionItems.Nth(0).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Move Down" }).CountAsync()).ShouldBe(1);
            (await questionItems.Nth(1).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Move Up" }).CountAsync()).ShouldBe(1);
            (await questionItems.Nth(1).GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Move Down" }).CountAsync()).ShouldBe(0);

            // Change Section 1 Score Each from 5 to 6.5 -> paper total updates from 10 to 13
            await scoreEachInputs.Nth(0).FillAsync("6.5");
            await scoreEachInputs.Nth(0).PressAsync("Tab");
            await page.WaitForVisibleTextAsync("13");

            // Section 2: add section, configure title & score each = 3, select 1 question
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Add Section" }).ClickAsync();
            await titleInputs.Nth(1).FillAsync(section2Title);
            await scoreEachInputs.Nth(1).FillAsync("3");
            await scoreEachInputs.Nth(1).PressAsync("Tab");

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Select Questions" }).Nth(1).ClickAsync();
            await dialog.WaitForAsync();
            await dialog.GetByLabel("Question Content", new LocatorGetByLabelOptions { Exact = true }).FillAsync(questionPrefix);
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Search", Exact = true }).ClickAsync();
            await Assertions.Expect(dialog.Locator("tbody tr")).ToHaveCountAsync(1);
            await dialog.GetByText(q3Content).WaitForAsync();
            await dialog.Locator("tr", new LocatorLocatorOptions { HasText = q3Content })
                .GetByRole(AriaRole.Checkbox).ClickAsync();
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Submit Selected (1)" }).ClickAsync();

            await page.WaitForVisibleTextAsync(q3Content);
            await page.WaitForVisibleTextAsync("16");

            // Verify right-side tree anchor navigation renders Configuration, sections, and questions
            var anchorNav = page.Locator("nav.paper-anchor-nav");
            await anchorNav.WaitForAsync();
            var anchorText = await anchorNav.InnerTextAsync();
            anchorText.ShouldContain("Configuration");
            anchorText.ShouldContain(section1Title);
            anchorText.ShouldContain("Question 1");
            anchorText.ShouldContain("Question 2");
            anchorText.ShouldContain(section2Title);

            // Save paper
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit", Exact = true }).ClickAsync();
            await page.WaitForHeadingAsync("Papers");
            page.Url.ShouldEndWith("/paper-management/papers");

            // Verify persisted paper and total score in list (2 * 6.5 + 1 * 3 = 16)
            var paperRow = page.Locator("tr", new PageLocatorOptions { HasText = paperName });
            await paperRow.WaitForAsync();
            var paperRowText = await paperRow.InnerTextAsync();
            paperRowText.ShouldContain("Fixed Questions");
            paperRowText.ShouldContain("16");

            // Re-open edit and verify echo
            await paperRow.GetByRole(AriaRole.Button).First.ClickAsync();
            await page.WaitForHeadingAsync("Edit");
            page.Url.ShouldMatch($"/paper-management/papers/edit/[0-9a-fA-F-]+/{PaperType.Fixed.Value}$");

            (await page.GetByLabel("Name", new PageGetByLabelOptions { Exact = true }).InputValueAsync()).ShouldBe(paperName);
            (await page.GetByLabel("Description", new PageGetByLabelOptions { Exact = true }).InputValueAsync()).ShouldBe(paperDescription);
            await page.WaitForVisibleTextAsync("16");

            (await page.GetByLabel("Title", new PageGetByLabelOptions { Exact = true }).Nth(0).InputValueAsync()).ShouldBe(section1Title);
            (await page.GetByLabel("Title", new PageGetByLabelOptions { Exact = true }).Nth(1).InputValueAsync()).ShouldBe(section2Title);
            await page.WaitForVisibleTextAsync(q1Content);
            await page.WaitForVisibleTextAsync(q2Content);
            await page.WaitForVisibleTextAsync(q3Content);

            var echoedScoreEach = page.GetByLabel("Score Each", new PageGetByLabelOptions { Exact = true });
            decimal.Parse(await echoedScoreEach.Nth(0).InputValueAsync()).ShouldBe(6.5m);
            decimal.Parse(await echoedScoreEach.Nth(1).InputValueAsync()).ShouldBe(3m);
            (await page.GetByLabel("Score", new PageGetByLabelOptions { Exact = true }).CountAsync()).ShouldBe(0);
        }
    }

    [Fact]
    public async Task Admin_Can_Create_Random_Paper_Configure_Rules_With_KnowledgePoint_And_Echo_On_Edit()
    {
        var token = Guid.NewGuid().ToString("N");
        var paperName = $"E2E Random Paper {token}";
        var bank1Title = $"E2E Random Bank1 {token}";
        var bank2Title = $"E2E Random Bank2 {token}";
        var knowledgePointName = $"E2E Random KP {token}";
        const string paperDescription = "Random paper E2E description";
        const string sectionTitle = "Random Section KnowledgePoint";

        // Seed dedicated QuestionBanks and KnowledgePoint so available counts are 100% isolated and order-independent.
        using (var scope = _fixture.Host.Services.CreateScope())
        {
            var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var questionBankManager = scope.ServiceProvider.GetRequiredService<QuestionBankManager>();
            var questionBankRepository = scope.ServiceProvider.GetRequiredService<IQuestionBankRepository>();
            var knowledgePointRepository = scope.ServiceProvider.GetRequiredService<IKnowledgePointRepository>();
            var questionRepository = scope.ServiceProvider.GetRequiredService<IQuestionRepository>();
            var questionManager = scope.ServiceProvider.GetRequiredService<QuestionManager>();

            using var uow = uowManager.Begin();

            var bank1 = await questionBankManager.CreateAsync(bank1Title);
            var bank2 = await questionBankManager.CreateAsync(bank2Title);
            await questionBankRepository.InsertManyAsync([bank1, bank2], autoSave: true);

            var knowledgePoint = new KnowledgePoint(Guid.NewGuid(), bank1.Id, knowledgePointName);
            await knowledgePointRepository.InsertAsync(knowledgePoint, autoSave: true);

            for (var i = 1; i <= 2; i++)
            {
                var q = await questionManager.CreateAsync(
                    bank1.Id,
                    QuestionType.SingleSelect,
                    $"E2E Random KP Question {i} {token}");
                q.AddOption(Guid.NewGuid(), "Option A", true);
                q.AddOption(Guid.NewGuid(), "Option B", false);
                await questionRepository.InsertAsync(q, autoSave: true);
                await questionManager.SetKnowledgePointAsync(q, [knowledgePoint.Id]);
            }

            var judgeQuestion = await questionManager.CreateAsync(
                bank2.Id,
                QuestionType.Judge,
                $"E2E Random Judge Question {token}");
            judgeQuestion.AddOption(Guid.NewGuid(), "对", true);
            judgeQuestion.AddOption(Guid.NewGuid(), "错", false);
            await questionRepository.InsertAsync(judgeQuestion, autoSave: true);

            await uow.CompleteAsync();
        }

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync("/paper-management/papers");
            await page.WaitForHeadingAsync("Papers");
            await page.WaitForVisibleTextAsync(_fixture.TestData.Paper1Name);

            // Open paper type dialog and choose Random Questions
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "New Paper" }).ClickAsync();
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Random Questions" }).ClickAsync();
            await page.WaitForButtonAsync("Add Section");
            page.Url.ShouldContain($"/paper-management/papers/create/{PaperType.Random.Value}");

            // Fill paper metadata
            await page.GetByLabel("Name", new PageGetByLabelOptions { Exact = true }).FillAsync(paperName);
            await page.GetByLabel("Description", new PageGetByLabelOptions { Exact = true }).FillAsync(paperDescription);

            // Add section and configure title & Score Each = 4
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Add Section" }).ClickAsync();
            await page.GetByLabel("Title", new PageGetByLabelOptions { Exact = true }).FillAsync(sectionTitle);
            var scoreEachInput = page.GetByLabel("Score Each", new PageGetByLabelOptions { Exact = true });
            await scoreEachInput.FillAsync("4");
            await scoreEachInput.PressAsync("Tab");

            // Add Rule 1: bank1 + Single Choice + knowledgePoint + Count 2
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Add Rule" }).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog);
            await dialog.WaitForAsync();

            await page.SelectDropdownOptionAsync(dialog, "Question Bank", bank1Title);
            await page.SelectDropdownOptionAsync(dialog, "Question Type", "Single Choice");
            await page.SelectDropdownOptionAsync(dialog, "Knowledge Point", knowledgePointName);

            await dialog.GetByText("2 available").WaitForAsync();
            var countInput = dialog.GetByLabel("Count", new LocatorGetByLabelOptions { Exact = true });
            await countInput.FillAsync("2");
            await countInput.PressAsync("Tab");

            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Submit", Exact = true }).ClickAsync();

            // Verify Rule 1 row and live score (2 * 4 = 8)
            var rule1Row = page.Locator("tr", new PageLocatorOptions { HasText = knowledgePointName });
            await rule1Row.WaitForAsync();
            var rule1Text = await rule1Row.InnerTextAsync();
            rule1Text.ShouldContain(bank1Title);
            rule1Text.ShouldContain("Single Choice");
            rule1Text.ShouldContain("2");
            await page.WaitForVisibleTextAsync("Total 2 Count");

            // Add Rule 2: bank2 + True or False + no KnowledgePoint + Count 1
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Add Rule" }).ClickAsync();
            await dialog.WaitForAsync();

            await page.SelectDropdownOptionAsync(dialog, "Question Bank", bank2Title);
            await page.SelectDropdownOptionAsync(dialog, "Question Type", "True or False");

            await dialog.GetByText("1 available").WaitForAsync();
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Submit", Exact = true }).ClickAsync();

            // Verify Rule 2 row and live total score (3 * 4 = 12)
            var rule2Row = page.Locator("tr", new PageLocatorOptions { HasText = bank2Title });
            await rule2Row.WaitForAsync();
            await page.WaitForVisibleTextAsync("Total 3 Count");
            await page.WaitForVisibleTextAsync("12");

            // Save random paper
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Submit", Exact = true }).ClickAsync();
            await page.WaitForHeadingAsync("Papers");
            page.Url.ShouldEndWith("/paper-management/papers");

            // Verify persisted random paper and accurate total score (12) in list
            await page.GetByLabel("Name", new PageGetByLabelOptions { Exact = true }).FillAsync(paperName);
            await page.SelectDropdownOptionAsync("Paper Type", "Random Questions");
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Search", Exact = true }).ClickAsync();

            var paperRow = page.Locator("tr", new PageLocatorOptions { HasText = paperName });
            await paperRow.WaitForAsync();
            var paperRowText = await paperRow.InnerTextAsync();
            paperRowText.ShouldContain("Random Questions");
            paperRowText.ShouldContain("12");

            // Re-open edit and verify rule + score echo
            await paperRow.GetByRole(AriaRole.Button).First.ClickAsync();
            await page.WaitForHeadingAsync("Edit");
            page.Url.ShouldMatch($"/paper-management/papers/edit/[0-9a-fA-F-]+/{PaperType.Random.Value}$");

            (await page.GetByLabel("Name", new PageGetByLabelOptions { Exact = true }).InputValueAsync()).ShouldBe(paperName);
            (await page.GetByLabel("Description", new PageGetByLabelOptions { Exact = true }).InputValueAsync()).ShouldBe(paperDescription);
            (await page.GetByLabel("Title", new PageGetByLabelOptions { Exact = true }).InputValueAsync()).ShouldBe(sectionTitle);
            decimal.Parse(await page.GetByLabel("Score Each", new PageGetByLabelOptions { Exact = true }).InputValueAsync()).ShouldBe(4m);
            await page.WaitForVisibleTextAsync("Total 3 Count");
            await page.WaitForVisibleTextAsync("12");

            var echoedRule1 = page.Locator("tr", new PageLocatorOptions { HasText = knowledgePointName });
            await echoedRule1.WaitForAsync();
            var echoedRule1Text = await echoedRule1.InnerTextAsync();
            echoedRule1Text.ShouldContain(bank1Title);
            echoedRule1Text.ShouldContain("Single Choice");
            echoedRule1Text.ShouldContain(knowledgePointName);
            echoedRule1Text.ShouldContain("2");

            var echoedRule2 = page.Locator("tr", new PageLocatorOptions { HasText = bank2Title });
            await echoedRule2.WaitForAsync();
            var echoedRule2Text = await echoedRule2.InnerTextAsync();
            echoedRule2Text.ShouldContain(bank2Title);
            echoedRule2Text.ShouldContain("True or False");
            echoedRule2Text.ShouldContain("1");
        }
    }

    [Fact]
    public async Task QuestionSelectDialog_Supports_Selected_Tab_Single_Batch_And_Clear_Removal()
    {
        var token = Guid.NewGuid().ToString("N");
        var questionPrefix = $"E2E Picker {token}";
        var q1Content = $"{questionPrefix} Q1";
        var q2Content = $"{questionPrefix} Q2";
        var q3Content = $"{questionPrefix} Q3";
        var q4Content = $"{questionPrefix} Q4";

        using (var scope = _fixture.Host.Services.CreateScope())
        {
            var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
            var questionRepository = scope.ServiceProvider.GetRequiredService<IQuestionRepository>();
            var questionManager = scope.ServiceProvider.GetRequiredService<QuestionManager>();

            using var uow = uowManager.Begin();
            foreach (var content in new[] { q1Content, q2Content, q3Content, q4Content })
            {
                var q = await questionManager.CreateAsync(_fixture.TestData.QuestionBank1Id, QuestionType.SingleSelect, content);
                q.AddOption(Guid.NewGuid(), "Option A", true);
                q.AddOption(Guid.NewGuid(), "Option B", false);
                await questionRepository.InsertAsync(q, autoSave: true);
            }

            await uow.CompleteAsync();
        }

        var (context, page) = await _fixture.CreateAuthenticatedPageAsync();
        await using (context)
        {
            await page.GotoDomLoadedAsync($"/paper-management/papers/create/{PaperType.Fixed.Value}");
            await page.WaitForButtonAsync("Add Section");
            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Add Section" }).ClickAsync();

            await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Select Questions" }).Nth(0).ClickAsync();
            var dialog = page.GetByRole(AriaRole.Dialog);
            await dialog.WaitForAsync();

            // Submit is disabled when 0 questions are selected
            var submitBtn = dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Submit Selected (0)" });
            await Assertions.Expect(submitBtn).ToBeDisabledAsync();

            // Empty state in Selected Questions tab can switch back to All Questions
            await dialog.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "Selected Questions (0)" }).ClickAsync();
            await dialog.GetByText("No questions selected yet").WaitForAsync();
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Browse All Questions" }).ClickAsync();

            // Filter and select 4 questions
            await dialog.GetByLabel("Question Content", new LocatorGetByLabelOptions { Exact = true }).FillAsync(questionPrefix);
            await dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Search", Exact = true }).ClickAsync();
            var activePanel = dialog.GetByRole(AriaRole.Tabpanel);
            await Assertions.Expect(activePanel.Locator("tbody tr")).ToHaveCountAsync(4);

            foreach (var content in new[] { q1Content, q2Content, q3Content, q4Content })
            {
                await activePanel.Locator("tr", new LocatorLocatorOptions { HasText = content })
                    .GetByRole(AriaRole.Checkbox).ClickAsync();
            }

            await Assertions.Expect(dialog.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "Selected Questions (4)" })).ToBeVisibleAsync();
            await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Submit Selected (4)" })).ToBeEnabledAsync();

            // Switch to Selected Questions tab and verify rows + single direct removal
            await dialog.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "Selected Questions (4)" }).ClickAsync();
            await Assertions.Expect(activePanel.Locator("tbody tr")).ToHaveCountAsync(4);
            await activePanel.Locator("tr", new LocatorLocatorOptions { HasText = q1Content })
                .GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Remove" }).ClickAsync();

            await Assertions.Expect(dialog.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "Selected Questions (3)" })).ToBeVisibleAsync();
            await Assertions.Expect(activePanel.Locator("tbody tr")).ToHaveCountAsync(3);

            // Batch remove with confirmation popover (cancel then confirm)
            var batchRemoveBtn = activePanel.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Remove Selected" });
            await Assertions.Expect(batchRemoveBtn).ToBeDisabledAsync();

            await activePanel.Locator("tr", new LocatorLocatorOptions { HasText = q2Content })
                .GetByRole(AriaRole.Checkbox).ClickAsync();
            await activePanel.Locator("tr", new LocatorLocatorOptions { HasText = q3Content })
                .GetByRole(AriaRole.Checkbox).ClickAsync();

            await activePanel.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Remove Selected (2)" }).ClickAsync();
            var batchConfirm = page.GetByRole(AriaRole.Alertdialog, new PageGetByRoleOptions { Name = "Remove Selected" });
            await batchConfirm.GetByText("Remove 2 selected question(s)?").WaitForAsync();
            await batchConfirm.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Cancel", Exact = true }).ClickAsync();
            await Assertions.Expect(activePanel.Locator("tbody tr")).ToHaveCountAsync(3);

            await activePanel.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Remove Selected (2)" }).ClickAsync();
            await batchConfirm.GetByText("Remove 2 selected question(s)?").WaitForAsync();
            await batchConfirm.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Confirm", Exact = true }).ClickAsync();

            await Assertions.Expect(dialog.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "Selected Questions (1)" })).ToBeVisibleAsync();
            await Assertions.Expect(activePanel.Locator("tbody tr")).ToHaveCountAsync(1);
            await activePanel.GetByText(q4Content).WaitForAsync();

            // Verify All Questions tab preserved filter and synced checkbox state
            await dialog.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "All Questions" }).ClickAsync();
            await Assertions.Expect(activePanel.Locator("tbody tr")).ToHaveCountAsync(4);
            (await dialog.GetByLabel("Question Content", new LocatorGetByLabelOptions { Exact = true }).InputValueAsync()).ShouldBe(questionPrefix);
            await Assertions.Expect(activePanel.Locator("tr", new LocatorLocatorOptions { HasText = q1Content }).GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
            await Assertions.Expect(activePanel.Locator("tr", new LocatorLocatorOptions { HasText = q2Content }).GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
            await Assertions.Expect(activePanel.Locator("tr", new LocatorLocatorOptions { HasText = q3Content }).GetByRole(AriaRole.Checkbox)).Not.ToBeCheckedAsync();
            await Assertions.Expect(activePanel.Locator("tr", new LocatorLocatorOptions { HasText = q4Content }).GetByRole(AriaRole.Checkbox)).ToBeCheckedAsync();

            // Clear Selected with confirmation popover
            await dialog.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "Selected Questions (1)" }).ClickAsync();
            await activePanel.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Clear Selected" }).ClickAsync();
            var clearConfirm = page.GetByRole(AriaRole.Alertdialog, new PageGetByRoleOptions { Name = "Clear Selected" });
            await clearConfirm.GetByText("Clear all selected questions?").WaitForAsync();
            await clearConfirm.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Confirm", Exact = true }).ClickAsync();

            await dialog.GetByText("No questions selected yet").WaitForAsync();
            await Assertions.Expect(dialog.GetByRole(AriaRole.Tab, new LocatorGetByRoleOptions { Name = "Selected Questions (0)" })).ToBeVisibleAsync();
            await Assertions.Expect(dialog.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { Name = "Submit Selected (0)" })).ToBeDisabledAsync();
        }
    }

    private async Task<Dictionary<string, string>> BuildAjaxHeadersAsync(IBrowserContext context)
    {
        var headers = new Dictionary<string, string>
        {
            ["X-Requested-With"] = "XMLHttpRequest"
        };

        var cookies = await context.CookiesAsync();
        var xsrf = cookies.FirstOrDefault(c => c.Name == "XSRF-TOKEN");
        if (xsrf is not null && !string.IsNullOrWhiteSpace(xsrf.Value))
        {
            headers["RequestVerificationToken"] = xsrf.Value;
        }

        return headers;
    }

    private object BuildValidFixedPaperPayload()
    {
        return new
        {
            name = "Permission Probe Paper",
            description = "Probe",
            paperType = PaperType.Fixed.Value,
            sections = new[]
            {
                new
                {
                    title = "Section 1",
                    scoreEach = 2m,
                    order = 0,
                    paperQuestions = new[]
                    {
                        new
                        {
                            questionId = _fixture.TestData.Question11Id,
                            score = 2m,
                            order = 0
                        }
                    },
                    paperQuestionRules = new object[0]
                }
            }
        };
    }
}
