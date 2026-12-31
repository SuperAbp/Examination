using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SuperAbp.Exam.Favorites;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp.Modularity;
using Xunit;

namespace SuperAbp.Exam.Favorites;

public abstract class FavoriteAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IFavoriteAppService _favoriteAppService;
    private readonly IQuestionRepository _questionRepository;
    private readonly QuestionManager _questionManager;

    protected FavoriteAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _favoriteAppService = GetRequiredService<IFavoriteAppService>();
        _questionRepository = GetRequiredService<IQuestionRepository>();
        _questionManager = GetRequiredService<QuestionManager>();
    }

    [Fact]
    public async Task Should_Filter_Favorites_By_Bank_And_KnowledgePoint_Subtree_With_Details()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var q11 = await _questionRepository.GetAsync(_testData.Question11Id);
            var q12 = await _questionRepository.GetAsync(_testData.Question12Id);
            var q21 = await _questionRepository.GetAsync(_testData.Question21Id);
            // Q11 tagged with both parent KP1 and child KP11; Q12 only child KP11; Q13 untagged; Q21 in Bank2
            await _questionManager.SetKnowledgePointAsync(q11, [_testData.KnowledgePoint1Id, _testData.KnowledgePoint11Id]);
            await _questionManager.SetKnowledgePointAsync(q12, [_testData.KnowledgePoint11Id]);
            await _questionManager.SetKnowledgePointAsync(q21, [_testData.KnowledgePointBank2Id]);
        });

        await _favoriteAppService.CreateAsync(_testData.Question11Id);
        await _favoriteAppService.CreateAsync(_testData.Question12Id);
        await _favoriteAppService.CreateAsync(_testData.Question13Id);
        await _favoriteAppService.CreateAsync(_testData.Question21Id);

        // 1. All favorites include bank info and knowledge points
        var all = await _favoriteAppService.GetListAsync(new GetFavoritesInput { MaxResultCount = 20 });
        all.TotalCount.ShouldBe(4);
        var q11Dto = all.Items.Single(x => x.QuestionId == _testData.Question11Id);
        q11Dto.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        q11Dto.QuestionBankTitle.ShouldBe(_testData.QuestionBank1Title);
        q11Dto.KnowledgePointIds.ShouldContain(_testData.KnowledgePoint1Id);
        q11Dto.KnowledgePointIds.ShouldContain(_testData.KnowledgePoint11Id);
        q11Dto.KnowledgePoints.ShouldContain(_testData.KnowledgePoint1Name);
        q11Dto.KnowledgePoints.ShouldContain(_testData.KnowledgePoint11Name);

        // 2. Filter by QuestionBank1 only (includes untagged Q13)
        var bank1List = await _favoriteAppService.GetListAsync(new GetFavoritesInput
        {
            QuestionBankId = _testData.QuestionBank1Id,
            MaxResultCount = 20
        });
        bank1List.TotalCount.ShouldBe(3);
        bank1List.Items.Select(x => x.QuestionId).ShouldBe(
            [_testData.Question11Id, _testData.Question12Id, _testData.Question13Id],
            ignoreOrder: true);

        // 3. Filter by parent KP1 includes Q11 & Q12 deduplicated, excludes untagged Q13 & Bank2 Q21
        var kp1List = await _favoriteAppService.GetListAsync(new GetFavoritesInput
        {
            QuestionBankId = _testData.QuestionBank1Id,
            KnowledgePointId = _testData.KnowledgePoint1Id,
            MaxResultCount = 20
        });
        kp1List.TotalCount.ShouldBe(2);
        kp1List.Items.Select(x => x.QuestionId).ShouldBe(
            [_testData.Question11Id, _testData.Question12Id],
            ignoreOrder: true);

        // 4. Bank summaries only include banks with favorites + counts
        var banks = await _favoriteAppService.GetQuestionBanksAsync();
        banks.Items.Count.ShouldBe(2);
        banks.Items.Single(b => b.Id == _testData.QuestionBank1Id).QuestionCount.ShouldBe(3);
        banks.Items.Single(b => b.Id == _testData.QuestionBank2Id).QuestionCount.ShouldBe(1);

        // 5. Count supports optional QuestionBankId
        (await _favoriteAppService.GetCountAsync()).ShouldBe(4);
        (await _favoriteAppService.GetCountAsync(_testData.QuestionBank1Id)).ShouldBe(3);
        (await _favoriteAppService.GetCountAsync(_testData.QuestionBank2Id)).ShouldBe(1);

        // 6. Pruned knowledge point tree for Bank1 excludes empty KP2 and deduplicates KP1 + KP11
        var kpTree = await _favoriteAppService.GetKnowledgePointsAsync(_testData.QuestionBank1Id);
        kpTree.Items.Count.ShouldBe(1); // KP2 pruned because it has 0 favorites
        var kp1Node = kpTree.Items.Single(x => x.Id == _testData.KnowledgePoint1Id);
        kp1Node.QuestionCount.ShouldBe(2);
        kp1Node.Children.Count.ShouldBe(1);
        kp1Node.Children[0].Id.ShouldBe(_testData.KnowledgePoint11Id);
        kp1Node.Children[0].QuestionCount.ShouldBe(2);
    }
}
