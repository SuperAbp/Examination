using System.Collections.Generic;
using Shouldly;
using Volo.Abp.Modularity;
using Xunit;
using SuperAbp.Exam.Admin.Options;
using SuperAbp.Exam.Options;
using SuperAbp.Exam.PaperManagement.Papers;
using System.Threading.Tasks;

namespace SuperAbp.Exam;

public abstract class OptionAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly IOptionAppService _optionAppService;
    private readonly IOptionAdminAppService _optionAdminAppService;

    protected OptionAppServiceTests()
    {
        _optionAppService = GetRequiredService<IOptionAppService>();
        _optionAdminAppService = GetRequiredService<IOptionAdminAppService>();
    }

    [Fact]
    public async Task Should_Get_List()
    {
        Dictionary<int, string> result = await _optionAppService.GetQuestionTypes();
        result.Count.ShouldBeGreaterThan(0);

        Dictionary<int, string> adminResult = await _optionAdminAppService.GetQuestionTypes();
        adminResult.Count.ShouldBeGreaterThan(0);

        Dictionary<int, string> paperTypes = await _optionAdminAppService.GetPaperTypes();
        paperTypes.ShouldContainKey(PaperType.Fixed.Value);
        paperTypes.ShouldContainKey(PaperType.Random.Value);
    }
}