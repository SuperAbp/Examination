using System;
using System.Linq;
using SuperAbp.Exam.QuestionManagement.Questions;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Modularity;
using Xunit;
using Volo.Abp.Validation;

namespace SuperAbp.Exam.Questions;

public abstract class QuestionAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IQuestionAppService _questionAppService;
    private readonly IQuestionRepository _questionRepository;
    private readonly QuestionManager _questionManager;

    protected QuestionAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _questionAppService = GetRequiredService<IQuestionAppService>();
        _questionRepository = GetRequiredService<IQuestionRepository>();
        _questionManager = GetRequiredService<QuestionManager>();
    }

    [Fact]
    public async Task Should_Get_List()
    {
        PagedResultDto<QuestionListDto> result = await _questionAppService.GetListAsync(new GetQuestionsInput() { QuestionBankId = _testData.QuestionBank1Id });
        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Should_Get_List_Throw_Not_Validation()
    {
        await Should.ThrowAsync<AbpValidationException>(
            async () => await _questionAppService.GetListAsync(new GetQuestionsInput()));
    }

    [Fact]
    public async Task Should_Get_Ids()
    {
        ListResultDto<Guid> result = await _questionAppService.GetIdsAsync(new GetQuestionsInput() { QuestionBankId = _testData.QuestionBank1Id });
        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Should_Get_Ids_Throw_Not_Validation()
    {
        await Should.ThrowAsync<AbpValidationException>(
            async () => await _questionAppService.GetIdsAsync(new GetQuestionsInput()));
    }

    [Fact]
    public async Task Should_Get()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var q11 = await _questionRepository.GetAsync(_testData.Question11Id);
            await _questionManager.SetKnowledgePointAsync(q11, [_testData.KnowledgePoint11Id]);
        });

        QuestionDetailDto result = await _questionAppService.GetAsync(_testData.Question11Id);
        result.ShouldNotBeNull();
        result.KnowledgePointIds.ShouldBe([_testData.KnowledgePoint11Id]);
        result.KnowledgePoints.ShouldBe([_testData.KnowledgePoint11Name]);
    }

    [Fact]
    public async Task Should_Filter_By_KnowledgePointId_Including_Descendants_And_Deduplicate()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var q11 = await _questionRepository.GetAsync(_testData.Question11Id);
            var q12 = await _questionRepository.GetAsync(_testData.Question12Id);
            var q13 = await _questionRepository.GetAsync(_testData.Question13Id);
            await _questionManager.SetKnowledgePointAsync(q11, [_testData.KnowledgePoint1Id, _testData.KnowledgePoint11Id]);
            await _questionManager.SetKnowledgePointAsync(q12, [_testData.KnowledgePoint11Id]);
            await _questionManager.SetKnowledgePointAsync(q13, [_testData.KnowledgePoint2Id]);
        });

        // Parent node includes self + child, deduplicated.
        var parentList = await _questionAppService.GetListAsync(new GetQuestionsInput
        {
            QuestionBankId = _testData.QuestionBank1Id,
            KnowledgePointId = _testData.KnowledgePoint1Id
        });
        parentList.TotalCount.ShouldBe(2);
        parentList.Items.Select(x => x.Id).ShouldBe([_testData.Question11Id, _testData.Question12Id], ignoreOrder: true);

        var parentIds = await _questionAppService.GetIdsAsync(new GetQuestionsInput
        {
            QuestionBankId = _testData.QuestionBank1Id,
            KnowledgePointId = _testData.KnowledgePoint1Id
        });
        parentIds.Items.Count.ShouldBe(2);
        parentIds.Items.ShouldBe([_testData.Question11Id, _testData.Question12Id], ignoreOrder: true);

        // Leaf node returns only questions tagged with that leaf.
        var siblingIds = await _questionAppService.GetIdsAsync(new GetQuestionsInput
        {
            QuestionBankId = _testData.QuestionBank1Id,
            KnowledgePointId = _testData.KnowledgePoint2Id
        });
        siblingIds.Items.ShouldBe([_testData.Question13Id]);

        // Cross-bank knowledge point returns empty for Bank 1.
        var crossBankIds = await _questionAppService.GetIdsAsync(new GetQuestionsInput
        {
            QuestionBankId = _testData.QuestionBank1Id,
            KnowledgePointId = _testData.KnowledgePointBank2Id
        });
        crossBankIds.Items.ShouldBeEmpty();
    }
}