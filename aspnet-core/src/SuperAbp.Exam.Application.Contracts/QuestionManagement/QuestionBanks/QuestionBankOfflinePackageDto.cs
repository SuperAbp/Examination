using System;
using System.Collections.Generic;
using SuperAbp.Exam.QuestionManagement.Questions;
using SuperAbp.Exam.TrainingManagement;

namespace SuperAbp.Exam.QuestionManagement.QuestionBanks;

public class QuestionBankOfflinePackageDto
{
    public Guid QuestionBankId { get; set; }

    public long ContentVersion { get; set; }

    public bool NotModified { get; set; }

    public QuestionBankDetailDto? QuestionBank { get; set; }

    public IReadOnlyList<int> QuestionTypes { get; set; } = [];

    public IReadOnlyList<QuestionBankKnowledgePointNodeDto> KnowledgePoints { get; set; } = [];

    public IReadOnlyList<QuestionDetailDto> Questions { get; set; } = [];

    public IReadOnlyList<TrainingListDto> Trainings { get; set; } = [];

    public IReadOnlyList<Guid> FavoriteQuestionIds { get; set; } = [];
}
