using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Shouldly;
using SuperAbp.Exam.Admin.PaperManagement.Papers;
using SuperAbp.Exam.PaperManagement.Papers;
using SuperAbp.Exam.Permissions;
using SuperAbp.Exam.QuestionManagement.Questions;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Modularity;
using Xunit;
using static SuperAbp.Exam.Admin.PaperManagement.Papers.PaperCreateOrUpdateDtoBase;
using static SuperAbp.Exam.Admin.PaperManagement.Papers.PaperCreateOrUpdateDtoBase.PaperSectionDto;

namespace SuperAbp.Exam.Papers;

public abstract class PaperAdminAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IPaperAdminAppService _paperAppService;
    private readonly IPaperRepository _paperRepository;

    protected PaperAdminAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _paperAppService = GetRequiredService<IPaperAdminAppService>();
        _paperRepository = GetRequiredService<IPaperRepository>();
    }

    [Fact]
    public async Task Should_Get_List()
    {
        PagedResultDto<PaperListDto> result = await _paperAppService.GetListAsync(new GetPapersInput());
        result.TotalCount.ShouldBeGreaterThanOrEqualTo(2);
        result.Items.ShouldContain(p => p.Id == _testData.Paper1Id);
    }

    [Fact]
    public async Task Should_Filter_List_By_PaperType()
    {
        var randomPaper = await _paperAppService.CreateAsync(new PaperCreateDto
        {
            Name = "Filter Random Paper",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Section 1",
                    ScoreEach = 2m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            Count = 1,
                            Score = 2m
                        }
                    ]
                }
            ]
        });

        var fixedResult = await _paperAppService.GetListAsync(new GetPapersInput
        {
            PaperType = PaperType.Fixed.Value
        });
        fixedResult.Items.ShouldContain(p => p.Id == _testData.Paper1Id);
        fixedResult.Items.ShouldAllBe(p => p.PaperType == PaperType.Fixed.Value);

        var randomResult = await _paperAppService.GetListAsync(new GetPapersInput
        {
            PaperType = PaperType.Random.Value
        });
        randomResult.Items.ShouldContain(p => p.Id == randomPaper.Id);
        randomResult.Items.ShouldAllBe(p => p.PaperType == PaperType.Random.Value);

        var invalidResult = await _paperAppService.GetListAsync(new GetPapersInput
        {
            PaperType = 999
        });
        invalidResult.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Should_Create_Fixed_Paper_And_Calculate_Total_Score_And_Echo_In_Editor()
    {
        var input = new PaperCreateDto
        {
            Name = "Fixed Paper Unit Test",
            Description = "Fixed paper description",
            PaperType = PaperType.Fixed.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Section 1",
                    ScoreEach = 5m,
                    Order = 0,
                    PaperQuestions =
                    [
                        new PaperQuestionDto { QuestionId = _testData.Question11Id, Score = 5m, Order = 0 },
                        new PaperQuestionDto { QuestionId = _testData.Question12Id, Score = 7.5m, Order = 1 }
                    ]
                },
                new PaperSectionDto
                {
                    Title = "Section 2",
                    ScoreEach = 2m,
                    Order = 1,
                    PaperQuestions =
                    [
                        new PaperQuestionDto { QuestionId = _testData.Question13Id, Score = 2m, Order = 0 }
                    ]
                }
            ]
        };

        PaperListDto created = await _paperAppService.CreateAsync(input);
        created.Name.ShouldBe(input.Name);
        created.Score.ShouldBe(14.5m);
        created.ManualReview.ShouldBeFalse();

        GetPaperForEditorOutput editor = await _paperAppService.GetEditorAsync(created.Id);
        editor.Name.ShouldBe(input.Name);
        editor.Description.ShouldBe(input.Description);
        editor.PaperType.ShouldBe(PaperType.Fixed.Value);
        editor.Sections.Length.ShouldBe(2);
        editor.Sections[0].Title.ShouldBe("Section 1");
        editor.Sections[0].ScoreEach.ShouldBe(5m);
        editor.Sections[0].PaperQuestions.Length.ShouldBe(2);
        editor.Sections[0].PaperQuestions[0].QuestionId.ShouldBe(_testData.Question11Id);
        editor.Sections[0].PaperQuestions[0].Score.ShouldBe(5m);
        editor.Sections[0].PaperQuestions[1].QuestionId.ShouldBe(_testData.Question12Id);
        editor.Sections[0].PaperQuestions[1].Score.ShouldBe(7.5m);
        editor.Sections[1].Title.ShouldBe("Section 2");
        editor.Sections[1].PaperQuestions.Length.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Create_Random_Paper_And_Calculate_Total_Score_With_KnowledgePoint_And_Echo_In_Editor()
    {
        var input = new PaperCreateDto
        {
            Name = "Random Paper Unit Test",
            Description = "Random paper description",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Random Section 1",
                    ScoreEach = 4m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            KnowledgePointId = _testData.KnowledgePoint1Id,
                            Count = 2,
                            Score = 4m
                        },
                        new PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank2Id,
                            QuestionType = QuestionType.Judge.Value,
                            KnowledgePointId = null,
                            Count = 3,
                            Score = 4m
                        }
                    ]
                }
            ]
        };

        PaperListDto created = await _paperAppService.CreateAsync(input);
        created.Name.ShouldBe(input.Name);
        created.PaperType.ShouldBe(PaperType.Random.Value);
        created.Score.ShouldBe(20m);
        created.ManualReview.ShouldBeFalse();

        GetPaperForEditorOutput editor = await _paperAppService.GetEditorAsync(created.Id);
        editor.Name.ShouldBe(input.Name);
        editor.Description.ShouldBe(input.Description);
        editor.PaperType.ShouldBe(PaperType.Random.Value);
        editor.Sections.Length.ShouldBe(1);
        editor.Sections[0].ScoreEach.ShouldBe(4m);
        editor.Sections[0].PaperQuestionRules.Length.ShouldBe(2);
        var kpRule = editor.Sections[0].PaperQuestionRules.Single(r => r.QuestionBankId == _testData.QuestionBank1Id);
        kpRule.QuestionType.ShouldBe(QuestionType.SingleSelect.Value);
        kpRule.KnowledgePointId.ShouldBe(_testData.KnowledgePoint1Id);
        kpRule.Count.ShouldBe(2);
        kpRule.Score.ShouldBe(4m);
    }

    [Fact]
    public async Task Should_Set_ManualReview_When_Creating_Paper_With_FillInTheBlanks()
    {
        var fixedWithBlank = await _paperAppService.CreateAsync(new PaperCreateDto
        {
            Name = "Fixed Paper With Blank",
            PaperType = PaperType.Fixed.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Blank Section",
                    ScoreEach = 5m,
                    Order = 0,
                    PaperQuestions =
                    [
                        new PaperQuestionDto { QuestionId = _testData.Question14Id, Score = 5m, Order = 0 }
                    ]
                }
            ]
        });
        fixedWithBlank.ManualReview.ShouldBeTrue();

        var randomWithBlank = await _paperAppService.CreateAsync(new PaperCreateDto
        {
            Name = "Random Paper With Blank",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Random Blank Section",
                    ScoreEach = 5m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.FillInTheBlanks.Value,
                            Count = 1,
                            Score = 5m
                        }
                    ]
                }
            ]
        });
        randomWithBlank.ManualReview.ShouldBeTrue();
    }

    [Fact]
    public async Task Should_Update_Random_Paper_Rules_And_Recalculate_Total_Score()
    {
        var created = await _paperAppService.CreateAsync(new PaperCreateDto
        {
            Name = "Random Paper To Update",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Initial Section",
                    ScoreEach = 2m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            Count = 2,
                            Score = 2m
                        }
                    ]
                }
            ]
        });

        var editor = await _paperAppService.GetEditorAsync(created.Id);
        var sectionId = editor.Sections[0].Id;
        var ruleId = editor.Sections[0].PaperQuestionRules[0].Id;

        var updated = await _paperAppService.UpdateAsync(created.Id, new PaperUpdateDto
        {
            Name = "Random Paper Updated",
            Description = "Updated desc",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Id = sectionId,
                    Title = "Updated Section",
                    ScoreEach = 3m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperQuestionRuleDto
                        {
                            Id = ruleId,
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            KnowledgePointId = _testData.KnowledgePoint1Id,
                            Count = 4,
                            Score = 3m
                        }
                    ]
                }
            ]
        });

        updated.Name.ShouldBe("Random Paper Updated");
        updated.Score.ShouldBe(12m);
    }

    [Fact]
    public async Task Should_Delete_Paper()
    {
        var created = await _paperAppService.CreateAsync(new PaperCreateDto
        {
            Name = "Paper To Delete",
            PaperType = PaperType.Fixed.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Section 1",
                    ScoreEach = 1m,
                    Order = 0,
                    PaperQuestions =
                    [
                        new PaperQuestionDto { QuestionId = _testData.Question11Id, Score = 1m, Order = 0 }
                    ]
                }
            ]
        });

        await _paperAppService.DeleteAsync(created.Id);

        await Should.ThrowAsync<EntityNotFoundException>(
            async () => await _paperRepository.GetAsync(created.Id));
    }

    [Fact]
    public void Should_Declare_FineGrained_Authorize_Policies_On_PaperAdminAppService()
    {
        var serviceType = typeof(PaperAdminAppService);

        serviceType.GetCustomAttribute<AuthorizeAttribute>()?.Policy
            .ShouldBe(ExamPermissions.Papers.Default);

        serviceType.GetMethod(nameof(PaperAdminAppService.CreateAsync))?
            .GetCustomAttribute<AuthorizeAttribute>()?.Policy
            .ShouldBe(ExamPermissions.Papers.Create);

        serviceType.GetMethod(nameof(PaperAdminAppService.UpdateAsync))?
            .GetCustomAttribute<AuthorizeAttribute>()?.Policy
            .ShouldBe(ExamPermissions.Papers.Update);

        serviceType.GetMethod(nameof(PaperAdminAppService.DeleteAsync))?
            .GetCustomAttribute<AuthorizeAttribute>()?.Policy
            .ShouldBe(ExamPermissions.Papers.Delete);
    }

    [Fact]
    public async Task Should_Throw_When_Creating_Random_Paper_With_Cross_Bank_KnowledgePoint_Rule()
    {
        var exception = await Should.ThrowAsync<BusinessException>(() => _paperAppService.CreateAsync(new PaperCreateDto
        {
            Name = "Cross Bank KP Rule Paper Create",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Section 1",
                    ScoreEach = 2m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            KnowledgePointId = _testData.KnowledgePointBank2Id,
                            Count = 1,
                            Score = 2m
                        }
                    ]
                }
            ]
        }));

        exception.Code.ShouldBe(ExamDomainErrorCodes.Papers.KnowledgePointNotInQuestionBank);
    }

    [Fact]
    public async Task Should_Throw_When_Updating_Random_Paper_With_Cross_Bank_KnowledgePoint_Rule()
    {
        var created = await _paperAppService.CreateAsync(new PaperCreateDto
        {
            Name = "Cross Bank KP Rule Paper Update",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Title = "Section 1",
                    ScoreEach = 2m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperQuestionRuleDto
                        {
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            KnowledgePointId = _testData.KnowledgePoint1Id,
                            Count = 1,
                            Score = 2m
                        }
                    ]
                }
            ]
        });

        var editor = await _paperAppService.GetEditorAsync(created.Id);
        var sectionId = editor.Sections[0].Id;
        var ruleId = editor.Sections[0].PaperQuestionRules[0].Id;

        var exception = await Should.ThrowAsync<BusinessException>(() => _paperAppService.UpdateAsync(created.Id, new PaperUpdateDto
        {
            Name = "Cross Bank KP Rule Paper Update",
            PaperType = PaperType.Random.Value,
            Sections =
            [
                new PaperSectionDto
                {
                    Id = sectionId,
                    Title = "Section 1",
                    ScoreEach = 2m,
                    Order = 0,
                    PaperQuestionRules =
                    [
                        new PaperQuestionRuleDto
                        {
                            Id = ruleId,
                            QuestionBankId = _testData.QuestionBank1Id,
                            QuestionType = QuestionType.SingleSelect.Value,
                            KnowledgePointId = _testData.KnowledgePointBank2Id,
                            Count = 1,
                            Score = 2m
                        }
                    ]
                }
            ]
        }));

        exception.Code.ShouldBe(ExamDomainErrorCodes.Papers.KnowledgePointNotInQuestionBank);
    }
}
