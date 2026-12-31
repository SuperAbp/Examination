using SuperAbp.Exam.Favorites;
using Xunit;

namespace SuperAbp.Exam.EntityFrameworkCore.Applications;

[Collection(ExamTestConsts.CollectionDefinitionName)]
public class EfCoreFavoriteAppServiceTests : FavoriteAppServiceTests<ExamEntityFrameworkCoreTestModule>
{
}
