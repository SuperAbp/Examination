using System;
using System.Collections.Generic;
using SuperAbp.Exam.Favorites;
using SuperAbp.Exam.Mistakes;
using SuperAbp.Exam.QuestionManagement.Questions;
using SuperAbp.Exam.TrainingManagement;

namespace SuperAbp.Exam.OfflinePractice;

public class UserOfflinePracticePackageDto
{
    public IReadOnlyList<FavoriteListDto> Favorites { get; set; } = [];

    public IReadOnlyList<MistakeListDto> Mistakes { get; set; } = [];

    public IReadOnlyList<QuestionDetailDto> Questions { get; set; } = [];

    public IReadOnlyList<TrainingListDto> Trainings { get; set; } = [];

    public IReadOnlyList<OfflineQuestionBankSummaryDto> QuestionBanks { get; set; } = [];

    public IReadOnlyList<OfflineKnowledgePointDto> KnowledgePoints { get; set; } = [];
}

public class OfflineQuestionBankSummaryDto
{
    public Guid Id { get; set; }

    public required string Title { get; set; }

    public string? Remark { get; set; }

    public long ContentVersion { get; set; }
}

public class OfflineKnowledgePointDto
{
    public Guid Id { get; set; }

    public Guid QuestionBankId { get; set; }

    public Guid? ParentId { get; set; }

    public required string Name { get; set; }

    public int Order { get; set; }
}
