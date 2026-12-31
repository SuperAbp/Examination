using System;
using Microsoft.AspNetCore.Mvc;
using SuperAbp.Exam.Mistakes;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;

namespace SuperAbp.Exam.Controllers;

/// <summary>
/// 我的错题
/// </summary>
[Route("api/mistakes")]
public class MistakeController(IMistakeAppService mistakesReviewAppService) : ExamController, IMistakeAppService
{
    /// <summary>
    /// 列表
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    [HttpGet]
    public async Task<PagedResultDto<MistakeListDto>> GetListAsync(GetMistakesInput input)
    {
        return await mistakesReviewAppService.GetListAsync(input);
    }

    /// <summary>
    /// 数量
    /// </summary>
    [HttpGet("count")]
    public async Task<long> GetCountAsync(Guid? questionBankId = null)
    {
        return await mistakesReviewAppService.GetCountAsync(questionBankId);
    }

    /// <summary>
    /// 包含错题的题库列表
    /// </summary>
    [HttpGet("question-banks")]
    public async Task<ListResultDto<PracticeQuestionBankSummaryDto>> GetQuestionBanksAsync()
    {
        return await mistakesReviewAppService.GetQuestionBanksAsync();
    }

    /// <summary>
    /// 指定题库下存在错题的知识点树
    /// </summary>
    [HttpGet("knowledge-points")]
    public async Task<ListResultDto<QuestionBankKnowledgePointNodeDto>> GetKnowledgePointsAsync(Guid questionBankId)
    {
        return await mistakesReviewAppService.GetKnowledgePointsAsync(questionBankId);
    }
}