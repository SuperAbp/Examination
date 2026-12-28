using SuperAbp.Exam.OfflinePractice;
using Xunit;

namespace SuperAbp.Exam.EntityFrameworkCore.Applications;

[Collection(ExamTestConsts.CollectionDefinitionName)]
public class EfCoreOfflinePracticeAppServiceTests : OfflinePracticeAppServiceTests<ExamEntityFrameworkCoreTestModule>
{
}
