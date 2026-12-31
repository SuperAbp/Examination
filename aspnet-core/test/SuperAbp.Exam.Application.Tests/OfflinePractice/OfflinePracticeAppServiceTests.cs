using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using SuperAbp.Exam.Favorites;
using SuperAbp.Exam.Mistakes;
using SuperAbp.Exam.OfflinePractice;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;
using SuperAbp.Exam.QuestionManagement.Questions;
using SuperAbp.Exam.TrainingManagement;
using Volo.Abp.Modularity;
using Xunit;

namespace SuperAbp.Exam.OfflinePractice;

public abstract class OfflinePracticeAppServiceTests<TStartupModule> : ExamApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    private readonly ExamTestData _testData;
    private readonly IQuestionBankAppService _questionBankAppService;
    private readonly IOfflinePracticeAppService _offlinePracticeAppService;
    private readonly ITrainingAppService _trainingAppService;
    private readonly IFavoriteAppService _favoriteAppService;
    private readonly ITrainingRepository _trainingRepository;
    private readonly IMistakeRepository _mistakeRepository;
    private readonly IFavoriteRepository _favoriteRepository;
    private readonly IQuestionRepository _questionRepository;
    private readonly QuestionManager _questionManager;

    protected OfflinePracticeAppServiceTests()
    {
        _testData = GetRequiredService<ExamTestData>();
        _questionBankAppService = GetRequiredService<IQuestionBankAppService>();
        _offlinePracticeAppService = GetRequiredService<IOfflinePracticeAppService>();
        _trainingAppService = GetRequiredService<ITrainingAppService>();
        _favoriteAppService = GetRequiredService<IFavoriteAppService>();
        _trainingRepository = GetRequiredService<ITrainingRepository>();
        _mistakeRepository = GetRequiredService<IMistakeRepository>();
        _favoriteRepository = GetRequiredService<IFavoriteRepository>();
        _questionRepository = GetRequiredService<IQuestionRepository>();
        _questionManager = GetRequiredService<QuestionManager>();
    }

    [Fact]
    public async Task Should_Get_QuestionBank_Offline_Package_And_Support_NotModified()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var q11 = await _questionRepository.GetAsync(_testData.Question11Id);
            await _questionManager.SetKnowledgePointAsync(q11, [_testData.KnowledgePoint11Id]);
        });
        await _favoriteAppService.CreateAsync(_testData.Question11Id);

        var package = await _questionBankAppService.GetOfflinePackageAsync(_testData.QuestionBank1Id);
        package.NotModified.ShouldBeFalse();
        package.QuestionBankId.ShouldBe(_testData.QuestionBank1Id);
        package.QuestionBank.ShouldNotBeNull();
        package.ContentVersion.ShouldBeGreaterThanOrEqualTo(1);
        package.Questions.Count.ShouldBeGreaterThan(0);
        package.Questions.ShouldContain(q =>
            q.Id == _testData.Question11Id
            && q.Options.Count > 0
            && q.KnowledgePointIds.Contains(_testData.KnowledgePoint11Id)
            && q.KnowledgePoints.Contains(_testData.KnowledgePoint11Name));
        package.KnowledgePoints.Count.ShouldBe(2);
        var kp1Node = package.KnowledgePoints.Single(k => k.Id == _testData.KnowledgePoint1Id);
        kp1Node.QuestionCount.ShouldBe(1);
        kp1Node.TrainedCount.ShouldBe(1);
        kp1Node.Children.Single().Id.ShouldBe(_testData.KnowledgePoint11Id);
        package.QuestionTypes.Count.ShouldBeGreaterThan(0);
        package.FavoriteQuestionIds.ShouldContain(_testData.Question11Id);

        var notModifiedPackage = await _questionBankAppService.GetOfflinePackageAsync(
            _testData.QuestionBank1Id,
            package.ContentVersion);
        notModifiedPackage.NotModified.ShouldBeTrue();
        notModifiedPackage.ContentVersion.ShouldBe(package.ContentVersion);
        notModifiedPackage.Questions.ShouldBeEmpty();
    }

    [Fact]
    public async Task Should_Get_User_Offline_Practice_Package()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var q11 = await _questionRepository.GetAsync(_testData.Question11Id);
            var q21 = await _questionRepository.GetAsync(_testData.Question21Id);
            await _questionManager.SetKnowledgePointAsync(q11, [_testData.KnowledgePoint11Id]);
            await _questionManager.SetKnowledgePointAsync(q21, [_testData.KnowledgePointBank2Id]);
        });

        await _favoriteAppService.CreateAsync(_testData.Question11Id);
        await _trainingAppService.SyncAsync(new TrainingSyncInput
        {
            Items =
            [
                new TrainingSyncItemDto
                {
                    QuestionId = _testData.Question12Id,
                    QuestionBankId = _testData.QuestionBank1Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = false,
                    ClientUpdatedAt = DateTime.UtcNow,
                    WrongCountDelta = 2
                },
                new TrainingSyncItemDto
                {
                    QuestionId = _testData.Question21Id,
                    QuestionBankId = _testData.QuestionBank2Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = false,
                    ClientUpdatedAt = DateTime.UtcNow,
                    WrongCountDelta = 1
                }
            ]
        });

        var package = await _offlinePracticeAppService.GetUserPracticePackageAsync();
        package.Favorites.ShouldContain(f =>
            f.QuestionId == _testData.Question11Id
            && f.QuestionBankId == _testData.QuestionBank1Id
            && f.QuestionBankTitle == _testData.QuestionBank1Title
            && f.KnowledgePointIds.Contains(_testData.KnowledgePoint11Id)
            && f.KnowledgePoints.Contains(_testData.KnowledgePoint11Name));
        package.Mistakes.ShouldContain(m =>
            m.QuestionId == _testData.Question12Id
            && m.ErrorCount >= 2
            && m.QuestionBankId == _testData.QuestionBank1Id);
        package.Mistakes.ShouldContain(m =>
            m.QuestionId == _testData.Question21Id
            && m.QuestionBankId == _testData.QuestionBank2Id
            && m.KnowledgePointIds.Contains(_testData.KnowledgePointBank2Id));
        package.Questions.ShouldContain(q => q.Id == _testData.Question11Id && q.Options.Count > 0);
        package.Questions.ShouldContain(q => q.Id == _testData.Question12Id && q.Options.Count > 0);
        package.Trainings.ShouldContain(t => t.QuestionId == _testData.Question12Id);

        package.QuestionBanks.ShouldContain(b => b.Id == _testData.QuestionBank1Id && b.Title == _testData.QuestionBank1Title);
        package.QuestionBanks.ShouldContain(b => b.Id == _testData.QuestionBank2Id && b.Title == _testData.QuestionBank2Title);
        package.KnowledgePoints.ShouldContain(kp =>
            kp.Id == _testData.KnowledgePoint1Id
            && kp.QuestionBankId == _testData.QuestionBank1Id
            && kp.ParentId == null);
        package.KnowledgePoints.ShouldContain(kp =>
            kp.Id == _testData.KnowledgePoint11Id
            && kp.QuestionBankId == _testData.QuestionBank1Id
            && kp.ParentId == _testData.KnowledgePoint1Id);
        package.KnowledgePoints.ShouldContain(kp =>
            kp.Id == _testData.KnowledgePointBank2Id
            && kp.QuestionBankId == _testData.QuestionBank2Id);
    }

    [Fact]
    public async Task Should_Sync_Trainings_With_Lww_Mistake_Accumulation_And_Deleted_Skip()
    {
        Guid deletedQuestionId = Guid.NewGuid();
        DateTime t1 = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);
        DateTime t0 = t1.AddMinutes(-5);
        DateTime t2 = t1.AddMinutes(5);

        // 1. Initial create + deleted question skip + mistake creation
        var res1 = await _trainingAppService.SyncAsync(new TrainingSyncInput
        {
            Items =
            [
                new TrainingSyncItemDto
                {
                    QuestionId = _testData.Question13Id,
                    QuestionBankId = _testData.QuestionBank1Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = false,
                    ClientUpdatedAt = t1,
                    WrongCountDelta = 2
                },
                new TrainingSyncItemDto
                {
                    QuestionId = deletedQuestionId,
                    QuestionBankId = _testData.QuestionBank1Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = true,
                    ClientUpdatedAt = t1,
                    WrongCountDelta = 0
                }
            ]
        });

        res1.SyncedCount.ShouldBe(1);
        res1.SkippedCount.ShouldBe(0);
        res1.DeletedQuestionIds.ShouldContain(deletedQuestionId);
        res1.Trainings.Count.ShouldBe(1);
        res1.Trainings[0].Right.ShouldBeFalse();

        var mistakeAfter1 = await _mistakeRepository.FindAsync(m =>
            m.UserId == _testData.User1Id && m.QuestionId == _testData.Question13Id);
        mistakeAfter1.ShouldNotBeNull();
        mistakeAfter1.ErrorCount.ShouldBe(2);

        // 2. Older timestamp should be skipped (server wins LWW)
        var res2 = await _trainingAppService.SyncAsync(new TrainingSyncInput
        {
            Items =
            [
                new TrainingSyncItemDto
                {
                    QuestionId = _testData.Question13Id,
                    QuestionBankId = _testData.QuestionBank1Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = true,
                    ClientUpdatedAt = t0,
                    WrongCountDelta = 0
                }
            ]
        });

        res2.SyncedCount.ShouldBe(0);
        res2.SkippedCount.ShouldBe(1);
        res2.Trainings[0].Right.ShouldBeFalse();

        // 3. Newer timestamp should overwrite (client wins LWW) + accumulate mistake count
        var res3 = await _trainingAppService.SyncAsync(new TrainingSyncInput
        {
            Items =
            [
                new TrainingSyncItemDto
                {
                    QuestionId = _testData.Question13Id,
                    QuestionBankId = _testData.QuestionBank1Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = true,
                    ClientUpdatedAt = t2,
                    WrongCountDelta = 3
                }
            ]
        });

        res3.SyncedCount.ShouldBe(1);
        res3.SkippedCount.ShouldBe(0);
        res3.Trainings[0].Right.ShouldBeTrue();

        var mistakeAfter3 = await _mistakeRepository.FindAsync(m =>
            m.UserId == _testData.User1Id && m.QuestionId == _testData.Question13Id);
        mistakeAfter3.ShouldNotBeNull();
        mistakeAfter3.ErrorCount.ShouldBe(5);

        // 4. Idempotent repeat should not create duplicate Training rows
        await _trainingAppService.SyncAsync(new TrainingSyncInput
        {
            Items =
            [
                new TrainingSyncItemDto
                {
                    QuestionId = _testData.Question13Id,
                    QuestionBankId = _testData.QuestionBank1Id,
                    TrainingSource = TrainingSource.QuestionBank.Value,
                    Right = true,
                    ClientUpdatedAt = t2,
                    WrongCountDelta = 0
                }
            ]
        });

        var allForQuestion = await _trainingRepository.GetListAsync(t =>
            t.UserId == _testData.User1Id &&
            t.QuestionId == _testData.Question13Id &&
            t.TrainingSource == TrainingSource.QuestionBank);
        allForQuestion.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Should_Sync_Favorites_In_Order_Idempotently_And_Skip_Deleted()
    {
        Guid deletedQuestionId = Guid.NewGuid();
        DateTime t1 = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);

        var result = await _favoriteAppService.SyncAsync(new FavoriteSyncInput
        {
            Items =
            [
                new FavoriteSyncItemDto
                {
                    QuestionId = _testData.Question14Id,
                    IsFavorite = false,
                    ClientUpdatedAt = t1.AddMinutes(2)
                },
                new FavoriteSyncItemDto
                {
                    QuestionId = _testData.Question14Id,
                    IsFavorite = true,
                    ClientUpdatedAt = t1
                },
                new FavoriteSyncItemDto
                {
                    QuestionId = _testData.Question12Id,
                    IsFavorite = true,
                    ClientUpdatedAt = t1
                },
                new FavoriteSyncItemDto
                {
                    QuestionId = deletedQuestionId,
                    IsFavorite = true,
                    ClientUpdatedAt = t1
                }
            ]
        });

        result.DeletedQuestionIds.ShouldContain(deletedQuestionId);
        (await _favoriteRepository.ExistsAsync(_testData.User1Id, _testData.Question14Id)).ShouldBeFalse();
        (await _favoriteRepository.ExistsAsync(_testData.User1Id, _testData.Question12Id)).ShouldBeTrue();

        // Repeat same call idempotently
        var repeat = await _favoriteAppService.SyncAsync(new FavoriteSyncInput
        {
            Items =
            [
                new FavoriteSyncItemDto
                {
                    QuestionId = _testData.Question12Id,
                    IsFavorite = true,
                    ClientUpdatedAt = t1
                }
            ]
        });
        repeat.SyncedCount.ShouldBe(1);
        (await _favoriteRepository.ExistsAsync(_testData.User1Id, _testData.Question12Id)).ShouldBeTrue();
    }
}
