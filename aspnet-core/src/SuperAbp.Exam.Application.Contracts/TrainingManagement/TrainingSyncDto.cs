using System;
using System.Collections.Generic;

namespace SuperAbp.Exam.TrainingManagement;

public class TrainingSyncInput
{
    public List<TrainingSyncItemDto> Items { get; set; } = [];
}

public class TrainingSyncItemDto
{
    public Guid QuestionId { get; set; }

    public Guid QuestionBankId { get; set; }

    public int TrainingSource { get; set; }

    public bool Right { get; set; }

    public DateTime ClientUpdatedAt { get; set; }

    public int WrongCountDelta { get; set; }
}

public class TrainingSyncResultDto
{
    public int SyncedCount { get; set; }

    public int SkippedCount { get; set; }

    public List<Guid> DeletedQuestionIds { get; set; } = [];

    public List<TrainingListDto> Trainings { get; set; } = [];
}
