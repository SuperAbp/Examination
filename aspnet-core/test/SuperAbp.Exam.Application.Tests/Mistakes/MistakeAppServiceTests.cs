using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp.Modularity;
using Xunit;

namespace SuperAbp.Exam.Mistakes;

public abstract class MistakeAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IMistakeAppService _mistakeAppService;
    private readonly IQuestionAppService _questionAppService;
    private readonly IMistakeRepository _mistakeRepository;
    private readonly IQuestionRepository _questionRepository;
    private readonly QuestionManager _questionManager;

    protected MistakeAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _mistakeAppService = GetRequiredService<IMistakeAppService>();
        _questionAppService = GetRequiredService<IQuestionAppService>();
        _mistakeRepository = GetRequiredService<IMistakeRepository>();
        _questionRepository = GetRequiredService<IQuestionRepository>();
        _questionManager = GetRequiredService<QuestionManager>();
    }

    [Fact]
    public async Task Should_Filter_Mistakes_By_Bank_And_KnowledgePoint_Subtree_With_Details_And_QuestionIds()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var q11 = await _questionRepository.GetAsync(_testData.Question11Id);
            var q12 = await _questionRepository.GetAsync(_testData.Question12Id);
            var q21 = await _questionRepository.GetAsync(_testData.Question21Id);
            await _questionManager.SetKnowledgePointAsync(q11, [_testData.KnowledgePoint1Id, _testData.KnowledgePoint11Id]);
            await _questionManager.SetKnowledgePointAsync(q12, [_testData.KnowledgePoint11Id]);
            await _questionManager.SetKnowledgePointAsync(q21, [_testData.KnowledgePointBank2Id]);

            await _mistakeRepository.InsertAsync(new Mistake(Guid.NewGuid(), _testData.Question11Id, _testData.User1Id) { ErrorCount = 2 });
            await _mistakeRepository.InsertAsync(new Mistake(Guid.NewGuid(), _testData.Question12Id, _testData.User1Id) { ErrorCount = 1 });
            await _mistakeRepository.InsertAsync(new Mistake(Guid.NewGuid(), _testData.Question13Id, _testData.User1Id) { ErrorCount = 1 });
            await _mistakeRepository.InsertAsync(new Mistake(Guid.NewGuid(), _testData.Question21Id, _testData.User1Id) { ErrorCount = 3 });
        });

        // 1. All mistakes include bank info and knowledge points
        var all = await _mistakeAppService.GetListAsync(new GetMistakesInput { MaxResultCount = 20 });
        all.TotalCount.ShouldBe(4);
        var q11Dto = all.Items.Single(x => x.QuestionId == _testData.Question11Id);
        q11Dto.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        q11Dto.QuestionBankTitle.ShouldBe(_testData.QuestionBank1Title);
        q11Dto.KnowledgePointIds.ShouldContain(_testData.KnowledgePoint1Id);
        q11Dto.KnowledgePointIds.ShouldContain(_testData.KnowledgePoint11Id);
        q11Dto.KnowledgePoints.ShouldContain(_testData.KnowledgePoint1Name);
        q11Dto.KnowledgePoints.ShouldContain(_testData.KnowledgePoint11Name);

        // 2. Filter by Bank1 + parent KP1 deduplicates Q11 & Q12 and excludes untagged Q13 & Bank2 Q21
        var kp1List = await _mistakeAppService.GetListAsync(new GetMistakesInput
        {
            QuestionBankId = _testData.QuestionBank1Id,
            KnowledgePointId = _testData.KnowledgePoint1Id,
            MaxResultCount = 20
        });
        kp1List.TotalCount.ShouldBe(2);
        kp1List.Items.Select(x => x.QuestionId).ShouldBe(
            [_testData.Question11Id, _testData.Question12Id],
            ignoreOrder: true);

        // 3. Bank summaries & counts
        var banks = await _mistakeAppService.GetQuestionBanksAsync();
        banks.Items.Count.ShouldBe(2);
        banks.Items.Single(b => b.Id == _testData.QuestionBank1Id).QuestionCount.ShouldBe(3);
        banks.Items.Single(b => b.Id == _testData.QuestionBank2Id).QuestionCount.ShouldBe(1);

        (await _mistakeAppService.GetCountAsync()).ShouldBe(4);
        (await _mistakeAppService.GetCountAsync(_testData.QuestionBank1Id)).ShouldBe(3);
        (await _mistakeAppService.GetCountAsync(_testData.QuestionBank2Id)).ShouldBe(1);

        // 4. Pruned knowledge point tree for Bank1
        var kpTree = await _mistakeAppService.GetKnowledgePointsAsync(_testData.QuestionBank1Id);
        kpTree.Items.Count.ShouldBe(1);
        var kp1Node = kpTree.Items.Single(x => x.Id == _testData.KnowledgePoint1Id);
        kp1Node.QuestionCount.ShouldBe(2);
        kp1Node.Children.Single().Id.ShouldBe(_testData.KnowledgePoint11Id);
        kp1Node.Children.Single().QuestionCount.ShouldBe(2);

        // 5. QuestionAppService.GetIdsAsync supports IsMistake + QuestionBankId + KnowledgePointId
        var ids = await _questionAppService.GetIdsAsync(new GetQuestionsInput
        {
            IsMistake = true,
            QuestionBankId = _testData.QuestionBank1Id,
            KnowledgePointId = _testData.KnowledgePoint1Id
        });
        ids.Items.ShouldBe([_testData.Question11Id, _testData.Question12Id], ignoreOrder: true);
    }
}
