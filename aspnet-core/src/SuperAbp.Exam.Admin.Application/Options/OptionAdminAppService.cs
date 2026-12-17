using System.Collections.Generic;
using System.Threading.Tasks;
using SuperAbp.Exam.ExamManagement.Exams;
using SuperAbp.Exam.ExamManagement.UserExams;
using SuperAbp.Exam.Options;
using SuperAbp.Exam.PaperManagement.Papers;
using SuperAbp.Exam.QuestionManagement.Questions;

namespace SuperAbp.Exam.Admin.Options;

public class OptionAdminAppService : ExamAppServiceBase, IOptionAdminAppService
{
    public virtual Task<Dictionary<int, string>> GetQuestionTypes()
    {
        return SmartEnumOptionHelper.ToDictionaryTask<QuestionType>();
    }

    public virtual Task<Dictionary<int, string>> GetPaperTypes()
    {
        return SmartEnumOptionHelper.ToDictionaryTask<PaperType>();
    }

    public virtual Task<Dictionary<int, string>> GetAnswerModes()
    {
        return SmartEnumOptionHelper.ToDictionaryTask<AnswerMode>();
    }

    public virtual Task<Dictionary<int, string>> GetReviewModes()
    {
        return SmartEnumOptionHelper.ToDictionaryTask<ReviewMode>();
    }

    public virtual Task<Dictionary<int, string>> GetExaminationStatus()
    {
        return SmartEnumOptionHelper.ToDictionaryTask<ExaminationStatus>();
    }

    public virtual Task<Dictionary<int, string>> GetUserExamStatus()
    {
        return SmartEnumOptionHelper.ToDictionaryTask<UserExamStatus>();
    }
}
