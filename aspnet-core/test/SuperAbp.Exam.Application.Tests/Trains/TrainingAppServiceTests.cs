using SuperAbp.Exam.TrainingManagement;
using System.Linq;
using System.Threading.Tasks;
using System;
using Shouldly;
using Xunit;
using Volo.Abp.Modularity;
using SuperAbp.Exam.ExamManagement.UserExams;

namespace SuperAbp.Exam.Trains;

public abstract class TrainingAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly ITrainingAppService _trainingAppService;
    private readonly ITrainingRepository _trainingRepository;

    protected TrainingAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _trainingAppService = GetRequiredService<ITrainingAppService>();
        _trainingRepository = GetRequiredService<ITrainingRepository>();
    }

    [Fact]
    public async Task Should_Get_List()
    {
        var result = await _trainingAppService.GetListAsync(new GetTrainsInput { QuestionBankId = _testData.QuestionBank1Id });
        result.Items.Count.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Should_Create()
    {
        var input = new TrainingCreateDto
        {
            TrainingSource = TrainingSource.QuestionBank,
            QuestionBankId = _testData.QuestionBank1Id,
            QuestionId = _testData.Question12Id,
            Right = true
        };

        TrainingListDto dto = await _trainingAppService.CreateAsync(input);
        Training result = await _trainingRepository.GetAsync(dto.Id);
        result.ShouldNotBeNull();
        result.QuestionId.ShouldBe(input.QuestionId);
        result.Right.ShouldBe(input.Right);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Should_Set_Is_Right(bool right)
    {
        await _trainingAppService.SetIsRightAsync(_testData.Training1Id, right);
        Training result = await _trainingRepository.GetAsync(_testData.Training1Id);
        result.Right.ShouldBe(right);
    }

    [Fact]
    public async Task Should_Return_Trainings_Ordered_By_LastActivity_Ascending()
    {
        DateTime t1 = new(2026, 7, 1, 10, 0, 0, DateTimeKind.Utc);
        DateTime t2 = t1.AddMinutes(5);
        DateTime t3 = t1.AddMinutes(10);
        DateTime t4 = t1.AddMinutes(15);

        await _trainingAppService.SyncAsync(new TrainingSyncInput
        {
            Items =
            [
                new TrainingSyncItemDto
                {
                    QuestionBankId = _testData.QuestionBank2Id,
                    QuestionId = _testData.Question21Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = true,
                    ClientUpdatedAt = t1
                },
                new TrainingSyncItemDto
                {
                    QuestionBankId = _testData.QuestionBank2Id,
                    QuestionId = _testData.Question22Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = false,
                    ClientUpdatedAt = t2
                },
                new TrainingSyncItemDto
                {
                    QuestionBankId = _testData.QuestionBank2Id,
                    QuestionId = _testData.Question23Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = true,
                    ClientUpdatedAt = t3
                }
            ]
        });

        for (int i = 0; i < 5; i++)
        {
            var list = await _trainingAppService.GetListAsync(new GetTrainsInput
            {
                QuestionBankId = _testData.QuestionBank2Id,
                TrainingSource = TrainingSource.QuestionBank.Value
            });
            list.Items.Select(x => x.QuestionId).ShouldBe([
                _testData.Question21Id,
                _testData.Question22Id,
                _testData.Question23Id
            ]);
        }

        // Updating Question21 at t4 moves it to the end (most recently trained).
        await _trainingAppService.SyncAsync(new TrainingSyncInput
        {
            Items =
            [
                new TrainingSyncItemDto
                {
                    QuestionBankId = _testData.QuestionBank2Id,
                    QuestionId = _testData.Question21Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = false,
                    ClientUpdatedAt = t4
                }
            ]
        });

        var updatedList = await _trainingAppService.GetListAsync(new GetTrainsInput
        {
            QuestionBankId = _testData.QuestionBank2Id,
            TrainingSource = TrainingSource.QuestionBank.Value
        });
        updatedList.Items.Select(x => x.QuestionId).ShouldBe([
            _testData.Question22Id,
            _testData.Question23Id,
            _testData.Question21Id
        ]);
    }
}