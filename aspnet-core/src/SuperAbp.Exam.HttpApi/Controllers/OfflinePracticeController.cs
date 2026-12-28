using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SuperAbp.Exam.OfflinePractice;

namespace SuperAbp.Exam.Controllers;

/// <summary>
/// 离线练习
/// </summary>
[Route("api/offline")]
public class OfflinePracticeController(IOfflinePracticeAppService offlinePracticeAppService)
    : ExamController, IOfflinePracticeAppService
{
    /// <summary>
    /// 获取当前用户收藏与错题离线包
    /// </summary>
    /// <returns></returns>
    [HttpGet("user-practice-package")]
    public async Task<UserOfflinePracticePackageDto> GetUserPracticePackageAsync()
    {
        return await offlinePracticeAppService.GetUserPracticePackageAsync();
    }
}
