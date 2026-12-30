using System;
using System.Threading.Tasks;
using Shouldly;
using SuperAbp.Exam.Admin.KnowledgePoints;
using SuperAbp.Exam.Admin.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.Admin.QuestionManagement.Questions;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp.Modularity;
using Xunit;
using AdminQuestionCreateOrUpdateAnswerDto = SuperAbp.Exam.Admin.QuestionManagement.Questions.QuestionCreateOrUpdateAnswerDto;
using UserQuestionBankDetailDto = SuperAbp.Exam.QuestionManagement.QuestionBanks.QuestionBankDetailDto;
using UserQuestionBankListDto = SuperAbp.Exam.QuestionManagement.QuestionBanks.QuestionBankListDto;
using UserGetQuestionBanksInput = SuperAbp.Exam.QuestionManagement.QuestionBanks.GetQuestionBanksInput;

namespace SuperAbp.Exam.Questions;

public abstract class QuestionBankContentVersionTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IQuestionBankAppService _questionBankAppService;
    private readonly IQuestionBankAdminAppService _questionBankAdminAppService;
    private readonly IQuestionAdminAppService _questionAdminAppService;
    private readonly IKnowledgePointAdminAppService _knowledgePointAdminAppService;
    private readonly IQuestionBankRepository _questionBankRepository;

    protected QuestionBankContentVersionTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _questionBankAppService = GetRequiredService<IQuestionBankAppService>();
        _questionBankAdminAppService = GetRequiredService<IQuestionBankAdminAppService>();
        _questionAdminAppService = GetRequiredService<IQuestionAdminAppService>();
        _knowledgePointAdminAppService = GetRequiredService<IKnowledgePointAdminAppService>();
        _questionBankRepository = GetRequiredService<IQuestionBankRepository>();
    }

    [Fact]
    public async Task Should_Expose_ContentVersion_In_List_And_Detail_Dtos()
    {
        UserQuestionBankDetailDto detail = await _questionBankAppService.GetAsync(_testData.QuestionBank1Id);
        detail.ContentVersion.ShouldBeGreaterThanOrEqualTo(1);

        var list = await _questionBankAppService.GetListAsync(new UserGetQuestionBanksInput());
        list.Items.ShouldContain(x => x.Id == _testData.QuestionBank1Id && x.ContentVersion == detail.ContentVersion);
    }

    [Fact]
    public async Task Should_Increment_ContentVersion_On_QuestionBank_Update()
    {
        long before = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;

        await _questionBankAdminAppService.UpdateAsync(_testData.QuestionBank1Id, new QuestionBankUpdateDto
        {
            Title = _testData.QuestionBank1Title + "-Updated",
            Remark = "Updated remark"
        });

        long after = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        after.ShouldBeGreaterThan(before);
    }

    [Fact]
    public async Task Should_Increment_ContentVersion_On_Question_Create_Update_Option_KnowledgePoint_And_Delete()
    {
        long v0 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;

        var created = await _questionAdminAppService.CreateAsync(new QuestionCreateDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.SingleSelect.Value,
            Content = "Version test question " + Guid.NewGuid(),
            Analysis = "Analysis",
            KnowledgePointIds = [_testData.KnowledgePoint1Id],
            Options =
            [
                new AdminQuestionCreateOrUpdateAnswerDto { Content = "Opt A", Right = true, Sort = 0 },
                new AdminQuestionCreateOrUpdateAnswerDto { Content = "Opt B", Right = false, Sort = 1 }
            ]
        });

        long v1 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        v1.ShouldBeGreaterThan(v0);

        var editor = await _questionAdminAppService.GetEditorAsync(created.Id);
        await _questionAdminAppService.UpdateAsync(created.Id, new QuestionUpdateDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            Content = editor.Content + " updated",
            Analysis = "Updated analysis",
            KnowledgePointIds = [_testData.KnowledgePoint2Id],
            Options =
            [
                new AdminQuestionCreateOrUpdateAnswerDto { Id = editor.Answers[0].Id, Content = "Opt A updated", Right = true, Sort = 0 },
                new AdminQuestionCreateOrUpdateAnswerDto { Id = editor.Answers[1].Id, Content = "Opt B", Right = false, Sort = 1 }
            ]
        });

        long v2 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        v2.ShouldBeGreaterThan(v1);

        await _questionAdminAppService.DeleteAnswerAsync(created.Id, editor.Answers[1].Id);
        long v3 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        v3.ShouldBeGreaterThan(v2);

        await _questionAdminAppService.DeleteAsync(created.Id);
        long v4 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        v4.ShouldBeGreaterThan(v3);
    }

    [Fact]
    public async Task Should_Increment_Both_Banks_ContentVersion_When_Moving_Question()
    {
        long bank1Before = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        long bank2Before = (await _questionBankRepository.GetAsync(_testData.QuestionBank2Id)).ContentVersion;

        var editor = await _questionAdminAppService.GetEditorAsync(_testData.Question11Id);
        await _questionAdminAppService.UpdateAsync(_testData.Question11Id, new QuestionUpdateDto
        {
            QuestionBankId = _testData.QuestionBank2Id,
            Content = editor.Content,
            Analysis = editor.Analysis,
            FixedOrder = editor.FixedOrder,
            RequiredAnswerCount = editor.RequiredAnswerCount,
            KnowledgePointIds = editor.KnowledgePointIds,
            Options = editor.Answers.ConvertAll(a => new AdminQuestionCreateOrUpdateAnswerDto
            {
                Id = a.Id,
                Content = a.Content,
                Right = a.Right,
                Sort = a.Sort,
                Analysis = a.Analysis
            }).ToArray()
        });

        long bank1After = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        long bank2After = (await _questionBankRepository.GetAsync(_testData.QuestionBank2Id)).ContentVersion;

        bank1After.ShouldBeGreaterThan(bank1Before);
        bank2After.ShouldBeGreaterThan(bank2Before);
    }

    [Fact]
    public async Task Should_Increment_ContentVersion_On_Bulk_Import()
    {
        long before = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;

        string importContent =
            "1. Bulk import test question " + Guid.NewGuid() + "\n" +
            "A. Option 1\n" +
            "B. Option 2\n" +
            "答案：A\n" +
            "解析：Import analysis";

        await _questionAdminAppService.ImportAsync(new QuestionImportDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.SingleSelect.Value,
            Content = importContent
        });

        long after = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        after.ShouldBeGreaterThan(before);
    }

    [Fact]
    public async Task Should_Increment_ContentVersion_On_KnowledgePoint_Create_Update_And_Delete()
    {
        long bank1V0 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        long bank2Before = (await _questionBankRepository.GetAsync(_testData.QuestionBank2Id)).ContentVersion;

        Guid kpId = await _knowledgePointAdminAppService.CreateAsync(new KnowledgePointCreateDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            Name = "Versioned KP " + Guid.NewGuid()
        });
        long bank1V1 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        bank1V1.ShouldBeGreaterThan(bank1V0);

        await _knowledgePointAdminAppService.UpdateAsync(kpId, new KnowledgePointUpdateDto
        {
            Name = "Versioned KP Renamed " + Guid.NewGuid()
        });
        long bank1V2 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        bank1V2.ShouldBeGreaterThan(bank1V1);

        await _knowledgePointAdminAppService.DeleteAsync(kpId);
        long bank1V3 = (await _questionBankRepository.GetAsync(_testData.QuestionBank1Id)).ContentVersion;
        bank1V3.ShouldBeGreaterThan(bank1V2);

        long bank2After = (await _questionBankRepository.GetAsync(_testData.QuestionBank2Id)).ContentVersion;
        bank2After.ShouldBe(bank2Before);
    }
}
