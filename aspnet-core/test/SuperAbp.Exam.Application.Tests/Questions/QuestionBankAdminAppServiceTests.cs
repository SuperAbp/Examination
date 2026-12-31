using Shouldly;
using System.Threading.Tasks;
using SuperAbp.Exam.Admin.KnowledgePoints;
using SuperAbp.Exam.Admin.PaperManagement.Papers;
using SuperAbp.Exam.Admin.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.PaperManagement.Papers;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Modularity;
using Xunit;
using GetQuestionBanksInput = SuperAbp.Exam.Admin.QuestionManagement.QuestionBanks.GetQuestionBanksInput;
using QuestionBankDetailDto = SuperAbp.Exam.Admin.QuestionManagement.QuestionBanks.QuestionBankDetailDto;
using QuestionBankListDto = SuperAbp.Exam.Admin.QuestionManagement.QuestionBanks.QuestionBankListDto;

namespace SuperAbp.Exam.Questions;

public abstract class QuestionBankAdminAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IQuestionBankAdminAppService _questionBankAppService;
    private readonly IQuestionBankRepository _questionBankRepository;
    private readonly IKnowledgePointAdminAppService _knowledgePointAppService;
    private readonly IPaperAdminAppService _paperAppService;

    protected QuestionBankAdminAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _questionBankAppService = GetRequiredService<IQuestionBankAdminAppService>();
        _questionBankRepository = GetRequiredService<IQuestionBankRepository>();
        _knowledgePointAppService = GetRequiredService<IKnowledgePointAdminAppService>();
        _paperAppService = GetRequiredService<IPaperAdminAppService>();
    }

    [Fact]
    public async Task Should_Get_List()
    {
        PagedResultDto<QuestionBankListDto> result = await _questionBankAppService.GetListAsync(new GetQuestionBanksInput());
        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Should_Get_For_Editor()
    {
        GetQuestionBankForEditorOutput result = await _questionBankAppService.GetEditorAsync(_testData.QuestionBank1Id);
        result.ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Get()
    {
        QuestionBankDetailDto result = await _questionBankAppService.GetAsync(_testData.QuestionBank1Id);
        result.ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Create()
    {
        QuestionBankCreateDto input = new()
        {
            Title = "New_Title",
            Remark = "New_Remark"
        };
        QuestionBankListDto dto = await _questionBankAppService.CreateAsync(input);

        QuestionBank questionRepo = await _questionBankRepository.GetAsync(dto.Id);
        questionRepo.ShouldNotBeNull();
        questionRepo.Title.ShouldBe(input.Title);
        questionRepo.Remark.ShouldBe(input.Remark);
    }

    [Fact]
    public async Task Should_Create_Throw_Exist_Title()
    {
        QuestionBankCreateDto dto = new()
        {
            Title = _testData.QuestionBank1Title,
            Remark = "New_Remark"
        };
        await Should.ThrowAsync<QuestionBankTitleAlreadyExistException>(
            async () => await _questionBankAppService.CreateAsync(dto));
    }

    [Fact]
    public async Task Should_Update()
    {
        QuestionBankUpdateDto input = new()
        {
            Title = "Update_Title",
            Remark = "Update_Remark"
        };
        await _questionBankAppService.UpdateAsync(_testData.QuestionBank1Id, input);
        QuestionBank questionRepo = await _questionBankRepository.GetAsync(_testData.QuestionBank1Id);
        questionRepo.ShouldNotBeNull();
        questionRepo.Title.ShouldBe(input.Title);
        questionRepo.Remark.ShouldBe(input.Remark);
    }

    [Fact]
    public async Task Should_Update_Throw_Exist_Title()
    {
        QuestionBankUpdateDto dto = new()
        {
            Title = _testData.QuestionBank2Title,
            Remark = "Update_Remark"
        };
        await Should.ThrowAsync<QuestionBankTitleAlreadyExistException>(
            async () => await _questionBankAppService.UpdateAsync(_testData.QuestionBank1Id, dto));
    }

    [Fact]
    public async Task Should_Delete()
    {
        await _questionBankAppService.DeleteAsync(_testData.QuestionBank1Id);
        await Should.ThrowAsync<EntityNotFoundException>(
            async () =>
                await _questionBankAppService.GetEditorAsync(_testData.QuestionBank1Id));
    }

    [Fact]
    public async Task Should_Delete_Cascade_KnowledgePoints_And_Clean_PaperQuestionRules()
    {
        var paper = await _paperAppService.CreateAsync(new PaperCreateDto
        {
            Name = "Bank Delete Cascade Paper",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperCreateOrUpdateDtoBase.PaperSectionDto
                {
                    Title = "Section 1",
                    ScoreEach = 2m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperCreateOrUpdateDtoBase.PaperSectionDto.PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            KnowledgePointId = _testData.KnowledgePoint1Id,
                            Count = 1,
                            Score = 2m
                        },
                        new PaperCreateOrUpdateDtoBase.PaperSectionDto.PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank2Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            KnowledgePointId = _testData.KnowledgePointBank2Id,
                            Count = 1,
                            Score = 2m
                        }
                    ]
                }
            ]
        });

        await _questionBankAppService.DeleteAsync(_testData.QuestionBank1Id);

        var bank1Kps = await _knowledgePointAppService.GetAllAsync(new GetKnowledgePointsInput
        {
            QuestionBankId = _testData.QuestionBank1Id
        });
        bank1Kps.Items.ShouldBeEmpty();

        var bank2Kps = await _knowledgePointAppService.GetAllAsync(new GetKnowledgePointsInput
        {
            QuestionBankId = _testData.QuestionBank2Id
        });
        bank2Kps.Items.ShouldContain(x => x.Id == _testData.KnowledgePointBank2Id);

        var paperEditor = await _paperAppService.GetEditorAsync(paper.Id);
        paperEditor.Sections[0].PaperQuestionRules.Length.ShouldBe(1);
        paperEditor.Sections[0].PaperQuestionRules[0].QuestionBankId.ShouldBe(_testData.QuestionBank2Id);
        paperEditor.Sections[0].PaperQuestionRules[0].KnowledgePointId.ShouldBe(_testData.KnowledgePointBank2Id);
    }
}