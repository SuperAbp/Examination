using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace SuperAbp.Exam.OfflinePractice;

public interface IOfflinePracticeAppService : IApplicationService
{
    Task<UserOfflinePracticePackageDto> GetUserPracticePackageAsync();
}
