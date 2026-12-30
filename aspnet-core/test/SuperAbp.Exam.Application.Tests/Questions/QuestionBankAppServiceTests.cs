using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SuperAbp.Exam.Admin.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Modularity;
using Xunit;
using AdminQuestionBankCreateDto = SuperAbp.Exam.Admin.QuestionManagement.QuestionBanks.QuestionBankCreateDto;
using PublicGetQuestionBanksInput = SuperAbp.Exam.QuestionManagement.QuestionBanks.GetQuestionBanksInput;
using PublicQuestionBankDetailDto = SuperAbp.Exam.QuestionManagement.QuestionBanks.QuestionBankDetailDto;
using PublicQuestionBankListDto = SuperAbp.Exam.QuestionManagement.QuestionBanks.QuestionBankListDto;

namespace SuperAbp.Exam.Questions;

public abstract class QuestionBankAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IQuestionBankAppService _questionRepoAppService;
    private readonly IQuestionBankAdminAppService _questionBankAdminAppService;
    private readonly IQuestionRepository _questionRepository;
    private readonly QuestionManager _questionManager;

    protected QuestionBankAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _questionRepoAppService = GetRequiredService<IQuestionBankAppService>();
        _questionBankAdminAppService = GetRequiredService<IQuestionBankAdminAppService>();
        _questionRepository = GetRequiredService<IQuestionRepository>();
        _questionManager = GetRequiredService<QuestionManager>();
    }

    [Fact]
    public async Task Should_Get_List()
    {
        PagedResultDto<PublicQuestionBankListDto> result = await _questionRepoAppService.GetListAsync(new PublicGetQuestionBanksInput());
        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Should_Get()
    {
        PublicQuestionBankDetailDto result = await _questionRepoAppService.GetAsync(_testData.QuestionBank1Id);
        result.ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Get_QuestionTypes()
    {
        ListResultDto<int> result = await _questionRepoAppService.GetQuestionTypesAsync(_testData.QuestionBank1Id);
        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Should_Get_KnowledgePoints_Tree_With_Deduplicated_Subtree_QuestionCount_And_TrainedCount()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var q11 = await _questionRepository.GetAsync(_testData.Question11Id);
            var q12 = await _questionRepository.GetAsync(_testData.Question12Id);
            // Question11 is tagged with BOTH parent (KP1) and child (KP11); Question12 only with child (KP11).
            await _questionManager.SetKnowledgePointAsync(q11, [_testData.KnowledgePoint1Id, _testData.KnowledgePoint11Id]);
            await _questionManager.SetKnowledgePointAsync(q12, [_testData.KnowledgePoint11Id]);
        });

        ListResultDto<QuestionBankKnowledgePointNodeDto> result =
            await _questionRepoAppService.GetKnowledgePointsAsync(_testData.QuestionBank1Id);

        result.Items.Count.ShouldBe(2);
        var kp1 = result.Items.Single(x => x.Id == _testData.KnowledgePoint1Id);
        kp1.Name.ShouldBe(_testData.KnowledgePoint1Name);
        kp1.ParentId.ShouldBeNull();
        kp1.QuestionCount.ShouldBe(2); // Deduplicated across KP1 + KP11 (not 3!)
        kp1.TrainedCount.ShouldBe(1);  // Question11 is trained in seed data
        kp1.Children.Count.ShouldBe(1);

        var kp11 = kp1.Children[0];
        kp11.Id.ShouldBe(_testData.KnowledgePoint11Id);
        kp11.ParentId.ShouldBe(_testData.KnowledgePoint1Id);
        kp11.QuestionCount.ShouldBe(2);
        kp11.TrainedCount.ShouldBe(1);

        var kp2 = result.Items.Single(x => x.Id == _testData.KnowledgePoint2Id);
        kp2.QuestionCount.ShouldBe(0);
        kp2.TrainedCount.ShouldBe(0);

        // Bank without any knowledge points returns empty list.
        var emptyBank = await _questionBankAdminAppService.CreateAsync(new AdminQuestionBankCreateDto
        {
            Title = "Empty KP Bank"
        });
        var emptyResult = await _questionRepoAppService.GetKnowledgePointsAsync(emptyBank.Id);
        emptyResult.Items.ShouldBeEmpty();
    }
}