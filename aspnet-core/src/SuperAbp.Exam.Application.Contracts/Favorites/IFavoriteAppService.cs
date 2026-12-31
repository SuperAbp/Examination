using System;
using System.Threading.Tasks;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace SuperAbp.Exam.Favorites;

/// <summary>
/// 我的收藏
/// </summary>
public interface IFavoriteAppService : IApplicationService
{
    /// <summary>
    /// 列表
    /// </summary>
    /// <returns>结果</returns>
    Task<PagedResultDto<FavoriteListDto>> GetListAsync(GetFavoritesInput input);

    /// <summary>
    /// 数量
    /// </summary>
    /// <param name="questionBankId">题库Id</param>
    /// <returns>结果</returns>
    Task<long> GetCountAsync(Guid? questionBankId = null);

    /// <summary>
    /// 包含收藏题目的题库列表
    /// </summary>
    Task<ListResultDto<PracticeQuestionBankSummaryDto>> GetQuestionBanksAsync();

    /// <summary>
    /// 指定题库下存在收藏题目的知识点树（已裁剪空分支）
    /// </summary>
    Task<ListResultDto<QuestionBankKnowledgePointNodeDto>> GetKnowledgePointsAsync(Guid questionBankId);

    /// <summary>
    /// 详情
    /// </summary>
    /// <param name="questionId">试题Id</param>
    /// <returns></returns>
    Task<bool> GetByQuestionIdAsync(Guid questionId);

    /// <summary>
    /// 创建
    /// </summary>
    /// <param name="questionId">试题Id</param>
    /// <returns></returns>
    Task CreateAsync(Guid questionId);

    /// <summary>
    /// 删除
    /// </summary>
    /// <param name="questionId">试题Id</param>
    /// <returns></returns>
    Task DeleteAsync(Guid questionId);

    /// <summary>
    /// 幂等批量同步收藏
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    Task<FavoriteSyncResultDto> SyncAsync(FavoriteSyncInput input);
}