using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace SuperAbp.Exam.Options;

public interface IOptionAppService : IApplicationService
{
    Task<Dictionary<int, string>> GetExaminationStatus();

    Task<Dictionary<int, string>> GetQuestionTypes();

    Task<Dictionary<int, string>> GetAnswerModes();

    Task<Dictionary<int, string>> GetReviewModes();

    Task<Dictionary<int, string>> GetUserExamStatus();
}
