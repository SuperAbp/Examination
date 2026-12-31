using System;
using System.Threading.Tasks;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace SuperAbp.Exam.Mistakes;

/// <summary>
/// 我的错题
/// </summary>
public interface IMistakeAppService : IApplicationService
{
    /// <summary>
    /// 列表
    /// </summary>
    Task<PagedResultDto<MistakeListDto>> GetListAsync(GetMistakesInput input);

    /// <summary>
    /// 数量
    /// </summary>
    Task<long> GetCountAsync(Guid? questionBankId = null);

    /// <summary>
    /// 包含错题的题库列表
    /// </summary>
    Task<ListResultDto<PracticeQuestionBankSummaryDto>> GetQuestionBanksAsync();

    /// <summary>
    /// 指定题库下存在错题的知识点树（已裁剪空分支）
    /// </summary>
    Task<ListResultDto<QuestionBankKnowledgePointNodeDto>> GetKnowledgePointsAsync(Guid questionBankId);
}
