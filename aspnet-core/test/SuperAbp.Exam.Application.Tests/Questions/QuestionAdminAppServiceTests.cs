using Shouldly;
using System.Linq;
using SuperAbp.Exam.Admin.QuestionManagement.Questions;
using SuperAbp.Exam.QuestionManagement.Questions;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Modularity;
using Xunit;
using GetQuestionsInput = SuperAbp.Exam.Admin.QuestionManagement.Questions.GetQuestionsInput;
using IQuestionAdminAppService = SuperAbp.Exam.Admin.QuestionManagement.Questions.IQuestionAdminAppService;
using QuestionListDto = SuperAbp.Exam.Admin.QuestionManagement.Questions.QuestionListDto;

namespace SuperAbp.Exam.Questions;

public abstract class QuestionAdminAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IQuestionAdminAppService _questionAppService;
    private readonly IQuestionRepository _questionRepository;

    protected QuestionAdminAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _questionAppService = GetRequiredService<IQuestionAdminAppService>();
        _questionRepository = GetRequiredService<IQuestionRepository>();
    }

    [Fact]
    public async Task Should_Get_List()
    {
        PagedResultDto<QuestionListDto> result = await _questionAppService.GetListAsync(new GetQuestionsInput());
        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Should_Get_For_Editor()
    {
        GetQuestionForEditorOutput result = await _questionAppService.GetEditorAsync(_testData.Question11Id);
        result.ShouldNotBeNull();
    }

    [Fact]
    public async Task Should_Create()
    {
        QuestionCreateDto input = new()
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.MultiSelect.Value,
            Content = "New_Content",
            Analysis = "New_Analysis",
            Options = [new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content1" }, new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content2", Right = true }, new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content3", Right = true }]
        };
        QuestionListDto dto = await _questionAppService.CreateAsync(input);
        Question question = await _questionRepository.GetAsync(dto.Id);
        question.ShouldNotBeNull();
        question.Content.ShouldBe(input.Content);
        question.QuestionType.ShouldBe(QuestionType.FromValue(input.QuestionType));
        question.QuestionBankId.ShouldBe(input.QuestionBankId);
        question.Analysis.ShouldBe(input.Analysis);
    }

    [Fact]
    public async Task Should_Create_Throw_Correct_Count_Error()
    {
        QuestionCreateDto input = new()
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.MultiSelect.Value,
            Content = "New_Content",
            Analysis = "New_Analysis"
        };
        var exception = await Should.ThrowAsync<BusinessException>(
             async () => await _questionAppService.CreateAsync(input));
        exception.Code.ShouldBe(ExamDomainErrorCodes.Questions.CorrectCountError);
    }

    [Fact]
    public async Task Should_Create_Throw_Exists_Content()
    {
        QuestionCreateDto input = new()
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.MultiSelect.Value,
            Content = _testData.Question11Content,
            Analysis = "New_Analysis",
            Options = [new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content1" }, new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content2", Right = true }, new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content3", Right = true }]
        };
        await Should.ThrowAsync<QuestionContentAlreadyExistException>(
            async () => await _questionAppService.CreateAsync(input));
    }

    [Fact]
    public async Task Should_Update()
    {
        QuestionUpdateDto input = new()
        {
            QuestionBankId = _testData.QuestionBank2Id,
            Content = "Update_Content",
            Analysis = "Update_Analysis",
            Options = [new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content1" }, new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content2", Right = true }]
        };
        await _questionAppService.UpdateAsync(_testData.Question11Id, input);
        Question question = await _questionRepository.GetAsync(_testData.Question11Id);
        question.ShouldNotBeNull();
        question.QuestionBankId.ShouldBe(input.QuestionBankId);
        question.Content.ShouldBe(input.Content);
        question.Analysis.ShouldBe(input.Analysis);
    }

    [Fact]
    public async Task Should_Update_Throw_Exists_Content()
    {
        QuestionUpdateDto input = new()
        {
            QuestionBankId = _testData.QuestionBank1Id,
            Content = _testData.Question12Content,
            Analysis = "Update_Analysis",
            Options = [new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content1" }, new QuestionCreateOrUpdateAnswerDto() { Content = "New_Content2", Right = true }]
        };
        await Should.ThrowAsync<QuestionContentAlreadyExistException>(
            async () => await _questionAppService.UpdateAsync(_testData.Question11Id, input));
    }

    [Fact]
    public async Task Should_Delete()
    {
        await _questionAppService.DeleteAsync(_testData.Question11Id);
        await Should.ThrowAsync<EntityNotFoundException>(
            async () =>
                await _questionAppService.GetEditorAsync(_testData.Question11Id));
    }

    [Fact]
    public async Task Should_Create_FillInTheBlanks_With_NonFixedOrder_And_RequiredAnswerCount()
    {
        QuestionCreateDto input = new()
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.FillInTheBlanks.Value,
            Content = "Fill_In_Blank_NonFixed_Content",
            Analysis = "Fill_Analysis",
            FixedOrder = false,
            RequiredAnswerCount = 2,
            Options =
            [
                new QuestionCreateOrUpdateAnswerDto { Content = "Blank1", Right = true, Sort = 0 },
                new QuestionCreateOrUpdateAnswerDto { Content = "Blank2", Right = true, Sort = 1 },
                new QuestionCreateOrUpdateAnswerDto { Content = "Blank3", Right = true, Sort = 2 }
            ]
        };

        QuestionListDto created = await _questionAppService.CreateAsync(input);
        GetQuestionForEditorOutput editor = await _questionAppService.GetEditorAsync(created.Id);

        editor.FixedOrder.ShouldBeFalse();
        editor.RequiredAnswerCount.ShouldBe(2);
        editor.Answers.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Should_Import_SingleSelect_Questions()
    {
        await _questionAppService.ImportAsync(new QuestionImportDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.SingleSelect.Value,
            Content = "1. Imported_Single_Question_1\nA. Option A\nB. Option B\n答案：A\n解析：Imported analysis"
        });

        var list = await _questionAppService.GetListAsync(new GetQuestionsInput
        {
            Content = "Imported_Single_Question_1",
            QuestionBankIds = [_testData.QuestionBank1Id]
        });

        list.Items.Count.ShouldBe(1);
        var editor = await _questionAppService.GetEditorAsync(list.Items[0].Id);
        editor.Analysis.ShouldBe("Imported analysis");
        editor.Answers.Count.ShouldBe(2);
        editor.Answers.Count(a => a.Right).ShouldBe(1);
    }

    [Fact]
    public async Task Should_Import_Throw_When_Choice_Question_Missing_Correct_Answer()
    {
        var exception = await Should.ThrowAsync<BusinessException>(() => _questionAppService.ImportAsync(new QuestionImportDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.SingleSelect.Value,
            Content = "1. Malformed_Question_No_Answer\nA. Option A\nB. Option B"
        }));

        exception.Code.ShouldBe(ExamDomainErrorCodes.Questions.CorrectCountError);
    }

    [Fact]
    public async Task Should_Throw_When_Creating_Question_With_KnowledgePoint_From_Different_Bank()
    {
        var exception = await Should.ThrowAsync<BusinessException>(() => _questionAppService.CreateAsync(new QuestionCreateDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.SingleSelect.Value,
            Content = "Cross_Bank_KP_Create_Question",
            KnowledgePointIds = [_testData.KnowledgePointBank2Id],
            Options =
            [
                new QuestionCreateOrUpdateAnswerDto { Content = "Opt A", Right = true },
                new QuestionCreateOrUpdateAnswerDto { Content = "Opt B", Right = false }
            ]
        }));

        exception.Code.ShouldBe(ExamDomainErrorCodes.Questions.KnowledgePointNotInQuestionBank);
    }

    [Fact]
    public async Task Should_Validate_And_Clear_KnowledgePoints_When_Moving_Question_Between_Banks()
    {
        var created = await _questionAppService.CreateAsync(new QuestionCreateDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionType = QuestionType.SingleSelect.Value,
            Content = "Move_Bank_KP_Question",
            KnowledgePointIds = [_testData.KnowledgePoint1Id],
            Options =
            [
                new QuestionCreateOrUpdateAnswerDto { Content = "Opt A", Right = true },
                new QuestionCreateOrUpdateAnswerDto { Content = "Opt B", Right = false }
            ]
        });

        var editor = await _questionAppService.GetEditorAsync(created.Id);
        editor.KnowledgePointIds.ShouldBe([_testData.KnowledgePoint1Id]);

        var options = editor.Answers.ConvertAll(a => new QuestionCreateOrUpdateAnswerDto
        {
            Id = a.Id,
            Content = a.Content,
            Right = a.Right,
            Sort = a.Sort,
            Analysis = a.Analysis
        }).ToArray();

        // Moving to Bank 2 while keeping Bank 1's knowledge point must fail.
        var crossBankException = await Should.ThrowAsync<BusinessException>(() => _questionAppService.UpdateAsync(created.Id, new QuestionUpdateDto
        {
            QuestionBankId = _testData.QuestionBank2Id,
            Content = editor.Content,
            KnowledgePointIds = [_testData.KnowledgePoint1Id],
            Options = options
        }));
        crossBankException.Code.ShouldBe(ExamDomainErrorCodes.Questions.KnowledgePointNotInQuestionBank);

        var afterFailedMove = await _questionAppService.GetEditorAsync(created.Id);
        afterFailedMove.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        afterFailedMove.KnowledgePointIds.ShouldBe([_testData.KnowledgePoint1Id]);

        // Moving to Bank 2 without specifying knowledge points must clear Bank 1's stale association.
        await _questionAppService.UpdateAsync(created.Id, new QuestionUpdateDto
        {
            QuestionBankId = _testData.QuestionBank2Id,
            Content = editor.Content,
            KnowledgePointIds = null,
            Options = options
        });
        var movedEditor = await _questionAppService.GetEditorAsync(created.Id);
        movedEditor.QuestionBankId.ShouldBe(_testData.QuestionBank2Id);
        (movedEditor.KnowledgePointIds ?? []).ShouldBeEmpty();

        // Moving/updating with Bank 2's own knowledge point succeeds.
        await _questionAppService.UpdateAsync(created.Id, new QuestionUpdateDto
        {
            QuestionBankId = _testData.QuestionBank2Id,
            Content = editor.Content,
            KnowledgePointIds = [_testData.KnowledgePointBank2Id],
            Options = options
        });
        var updatedEditor = await _questionAppService.GetEditorAsync(created.Id);
        updatedEditor.KnowledgePointIds.ShouldBe([_testData.KnowledgePointBank2Id]);
    }
}