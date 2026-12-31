using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using SuperAbp.Exam.Favorites;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using Volo.Abp.Application.Dtos;

namespace SuperAbp.Exam.Controllers;

/// <summary>
/// 我的收藏
/// </summary>
[Route("api/favorites")]
public class FavoriteController(IFavoriteAppService favoriteAppService) : ExamController, IFavoriteAppService
{
    /// <summary>
    /// 列表
    /// </summary>
    /// <returns>结果</returns>
    [HttpGet]
    public async Task<PagedResultDto<FavoriteListDto>> GetListAsync(GetFavoritesInput input)
    {
        return await favoriteAppService.GetListAsync(input);
    }

    /// <summary>
    /// 数量
    /// </summary>
    /// <returns>结果</returns>
    [HttpGet("count")]
    public async Task<long> GetCountAsync(Guid? questionBankId = null)
    {
        return await favoriteAppService.GetCountAsync(questionBankId);
    }

    /// <summary>
    /// 包含收藏题目的题库列表
    /// </summary>
    [HttpGet("question-banks")]
    public async Task<ListResultDto<PracticeQuestionBankSummaryDto>> GetQuestionBanksAsync()
    {
        return await favoriteAppService.GetQuestionBanksAsync();
    }

    /// <summary>
    /// 指定题库下存在收藏题目的知识点树
    /// </summary>
    [HttpGet("knowledge-points")]
    public async Task<ListResultDto<QuestionBankKnowledgePointNodeDto>> GetKnowledgePointsAsync(Guid questionBankId)
    {
        return await favoriteAppService.GetKnowledgePointsAsync(questionBankId);
    }

    /// <summary>
    /// 详情
    /// </summary>
    /// <param name="questionId">试题Id</param>
    /// <returns></returns>
    [HttpGet("question/{questionId}")]
    public async Task<bool> GetByQuestionIdAsync(Guid questionId)
    {
        return await favoriteAppService.GetByQuestionIdAsync(questionId);
    }

    /// <summary>
    /// 创建
    /// </summary>
    /// <param name="questionId">试题Id</param>
    /// <returns></returns>
    [HttpPost]
    public async Task CreateAsync(Guid questionId)
    {
        await favoriteAppService.CreateAsync(questionId);
    }

    /// <summary>
    /// 删除
    /// </summary>
    /// <param name="questionId">试题Id</param>
    /// <returns></returns>
    [HttpDelete]
    public async Task DeleteAsync(Guid questionId)
    {
        await favoriteAppService.DeleteAsync(questionId);
    }

    /// <summary>
    /// 幂等批量同步收藏
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    [HttpPost("sync")]
    public async Task<FavoriteSyncResultDto> SyncAsync([FromBody] FavoriteSyncInput input)
    {
        return await favoriteAppService.SyncAsync(input);
    }
}