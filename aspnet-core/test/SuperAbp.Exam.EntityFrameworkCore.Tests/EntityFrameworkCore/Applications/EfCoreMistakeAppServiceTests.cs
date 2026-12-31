using SuperAbp.Exam.Mistakes;
using Xunit;

namespace SuperAbp.Exam.EntityFrameworkCore.Applications;

[Collection(ExamTestConsts.CollectionDefinitionName)]
public class EfCoreMistakeAppServiceTests : MistakeAppServiceTests<ExamEntityFrameworkCoreTestModule>
{
}
