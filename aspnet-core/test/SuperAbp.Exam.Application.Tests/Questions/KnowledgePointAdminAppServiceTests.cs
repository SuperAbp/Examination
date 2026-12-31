using Shouldly;
using System.Linq;
using System.Threading.Tasks;
using System;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Modularity;
using Xunit;
using Volo.Abp.Domain.Entities;
using SuperAbp.Exam.Admin.KnowledgePoints;
using SuperAbp.Exam.KnowledgePoints;

namespace SuperAbp.Exam.Questions;

public abstract class KnowledgePointAdminAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IKnowledgePointAdminAppService _knowledgePointAppService;
    private readonly IKnowledgePointRepository _knowledgePointRepository;

    protected KnowledgePointAdminAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _knowledgePointAppService = GetRequiredService<IKnowledgePointAdminAppService>();
        _knowledgePointRepository = GetRequiredService<IKnowledgePointRepository>();
    }

    [Fact]
    public async Task Should_Get_All_Filtered_By_QuestionBankId()
    {
        ListResultDto<KnowledgePointNodeDto> bank1Result = await _knowledgePointAppService.GetAllAsync(new GetKnowledgePointsInput
        {
            QuestionBankId = _testData.QuestionBank1Id
        });
        bank1Result.Items.Count.ShouldBe(2);
        bank1Result.Items.ShouldAllBe(x => x.QuestionBankId == _testData.QuestionBank1Id);
        bank1Result.Items.ShouldContain(x => x.Id == _testData.KnowledgePoint1Id);
        bank1Result.Items.ShouldContain(x => x.Id == _testData.KnowledgePoint2Id);
        bank1Result.Items.ShouldNotContain(x => x.Id == _testData.KnowledgePointBank2Id);

        var kp1Node = bank1Result.Items.Single(x => x.Id == _testData.KnowledgePoint1Id);
        kp1Node.Children.Count.ShouldBe(1);
        kp1Node.Children[0].Id.ShouldBe(_testData.KnowledgePoint11Id);

        ListResultDto<KnowledgePointNodeDto> bank2Result = await _knowledgePointAppService.GetAllAsync(new GetKnowledgePointsInput
        {
            QuestionBankId = _testData.QuestionBank2Id
        });
        bank2Result.Items.Count.ShouldBe(1);
        bank2Result.Items[0].Id.ShouldBe(_testData.KnowledgePointBank2Id);
        bank2Result.Items[0].QuestionBankId.ShouldBe(_testData.QuestionBank2Id);
    }

    [Fact]
    public async Task Should_Get()
    {
        GetKnowledgePointForEditorOutput result = await _knowledgePointAppService.GetEditorAsync(_testData.KnowledgePoint1Id);
        result.ShouldNotBeNull();
        result.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        result.Name.ShouldBe(_testData.KnowledgePoint1Name);
    }

    [Fact]
    public async Task Should_Create()
    {
        KnowledgePointCreateDto input = new()
        {
            QuestionBankId = _testData.QuestionBank1Id,
            Name = "New Name"
        };
        Guid id = await _knowledgePointAppService.CreateAsync(input);
        GetKnowledgePointForEditorOutput editor = await _knowledgePointAppService.GetEditorAsync(id);
        editor.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        editor.Name.ShouldBe(input.Name);
        editor.ParentId.ShouldBeNull();
    }

    [Fact]
    public async Task Should_Create_Child()
    {
        KnowledgePointCreateDto input = new()
        {
            QuestionBankId = _testData.QuestionBank1Id,
            Name = "New Child Name",
            ParentId = _testData.KnowledgePoint1Id
        };
        Guid id = await _knowledgePointAppService.CreateAsync(input);
        GetKnowledgePointForEditorOutput editor = await _knowledgePointAppService.GetEditorAsync(id);
        editor.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        editor.Name.ShouldBe(input.Name);
        editor.ParentId.ShouldBe(_testData.KnowledgePoint1Id);
    }

    [Fact]
    public async Task Should_Throw_When_Creating_With_NonExistent_QuestionBank()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() => _knowledgePointAppService.CreateAsync(new KnowledgePointCreateDto
        {
            QuestionBankId = Guid.NewGuid(),
            Name = "Orphan KP"
        }));
    }

    [Fact]
    public async Task Should_Throw_When_Creating_With_Parent_In_Different_QuestionBank()
    {
        var exception = await Should.ThrowAsync<BusinessException>(() => _knowledgePointAppService.CreateAsync(new KnowledgePointCreateDto
        {
            QuestionBankId = _testData.QuestionBank2Id,
            ParentId = _testData.KnowledgePoint1Id,
            Name = "Cross Bank Child"
        }));

        exception.Code.ShouldBe(ExamDomainErrorCodes.KnowledgePoints.ParentNotInSameQuestionBank);
    }

    [Fact]
    public async Task Should_Throw_When_Creating_Duplicate_Name_Under_Same_Bank_And_Parent_But_Allow_In_Other_Bank()
    {
        var exception = await Should.ThrowAsync<BusinessException>(() => _knowledgePointAppService.CreateAsync(new KnowledgePointCreateDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            ParentId = null,
            Name = _testData.KnowledgePoint1Name
        }));
        exception.Code.ShouldBe(ExamDomainErrorCodes.KnowledgePoints.NameAlreadyExists);

        // Same name in a different question bank is allowed.
        Guid idInBank2 = await _knowledgePointAppService.CreateAsync(new KnowledgePointCreateDto
        {
            QuestionBankId = _testData.QuestionBank2Id,
            ParentId = null,
            Name = _testData.KnowledgePoint1Name
        });
        var editor = await _knowledgePointAppService.GetEditorAsync(idInBank2);
        editor.QuestionBankId.ShouldBe(_testData.QuestionBank2Id);
        editor.Name.ShouldBe(_testData.KnowledgePoint1Name);
    }

    [Fact]
    public async Task Should_Update()
    {
        KnowledgePointUpdateDto input = new()
        {
            Name = "New Category"
        };
        await _knowledgePointAppService.UpdateAsync(_testData.KnowledgePoint1Id, input);
        GetKnowledgePointForEditorOutput editor = await _knowledgePointAppService.GetEditorAsync(_testData.KnowledgePoint1Id);
        editor.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        editor.Name.ShouldBe(input.Name);
    }

    [Fact]
    public async Task Should_Update_Child()
    {
        KnowledgePointUpdateDto input = new()
        {
            Name = "New Category",
            ParentId = _testData.KnowledgePoint1Id
        };
        await _knowledgePointAppService.UpdateAsync(_testData.KnowledgePoint2Id, input);
        GetKnowledgePointForEditorOutput editor = await _knowledgePointAppService.GetEditorAsync(_testData.KnowledgePoint2Id);
        editor.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        editor.Name.ShouldBe(input.Name);
        editor.ParentId.ShouldBe(_testData.KnowledgePoint1Id);
    }

    [Fact]
    public async Task Should_Throw_When_Updating_Parent_To_Different_QuestionBank()
    {
        var exception = await Should.ThrowAsync<BusinessException>(() => _knowledgePointAppService.UpdateAsync(
            _testData.KnowledgePoint2Id,
            new KnowledgePointUpdateDto
            {
                Name = _testData.KnowledgePoint2Name,
                ParentId = _testData.KnowledgePointBank2Id
            }));

        exception.Code.ShouldBe(ExamDomainErrorCodes.KnowledgePoints.ParentNotInSameQuestionBank);
    }

    [Fact]
    public async Task Should_Throw_When_Updating_Parent_To_Self_Or_Descendant()
    {
        var selfException = await Should.ThrowAsync<BusinessException>(() => _knowledgePointAppService.UpdateAsync(
            _testData.KnowledgePoint1Id,
            new KnowledgePointUpdateDto
            {
                Name = _testData.KnowledgePoint1Name,
                ParentId = _testData.KnowledgePoint1Id
            }));
        selfException.Code.ShouldBe(ExamDomainErrorCodes.KnowledgePoints.CircularReference);

        Guid grandChildId = await _knowledgePointAppService.CreateAsync(new KnowledgePointCreateDto
        {
            QuestionBankId = _testData.QuestionBank1Id,
            ParentId = _testData.KnowledgePoint11Id,
            Name = "GrandChild"
        });

        var descendantException = await Should.ThrowAsync<BusinessException>(() => _knowledgePointAppService.UpdateAsync(
            _testData.KnowledgePoint1Id,
            new KnowledgePointUpdateDto
            {
                Name = _testData.KnowledgePoint1Name,
                ParentId = grandChildId
            }));
        descendantException.Code.ShouldBe(ExamDomainErrorCodes.KnowledgePoints.CircularReference);
    }

    [Fact]
    public async Task Should_Throw_When_Updating_To_Duplicate_Name_Under_Same_Bank_And_Parent()
    {
        var exception = await Should.ThrowAsync<BusinessException>(() => _knowledgePointAppService.UpdateAsync(
            _testData.KnowledgePoint2Id,
            new KnowledgePointUpdateDto
            {
                Name = _testData.KnowledgePoint1Name,
                ParentId = null
            }));

        exception.Code.ShouldBe(ExamDomainErrorCodes.KnowledgePoints.NameAlreadyExists);
    }

    [Fact]
    public async Task Should_Delete_Leaf_KnowledgePoint()
    {
        await _knowledgePointAppService.DeleteAsync(_testData.KnowledgePoint2Id);
        await Should.ThrowAsync<EntityNotFoundException>(
            async () =>
                await _knowledgePointAppService.GetEditorAsync(_testData.KnowledgePoint2Id));
    }

    [Fact]
    public async Task Should_Throw_When_Deleting_KnowledgePoint_With_Children()
    {
        var exception = await Should.ThrowAsync<BusinessException>(() =>
            _knowledgePointAppService.DeleteAsync(_testData.KnowledgePoint1Id));

        exception.Code.ShouldBe(ExamDomainErrorCodes.KnowledgePoints.HasChildrenCannotDelete);
    }
}