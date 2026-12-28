using System;
using System.Collections.Generic;

namespace SuperAbp.Exam.Favorites;

public class FavoriteSyncInput
{
    public List<FavoriteSyncItemDto> Items { get; set; } = [];
}

public class FavoriteSyncItemDto
{
    public Guid QuestionId { get; set; }

    public bool IsFavorite { get; set; }

    public DateTime ClientUpdatedAt { get; set; }
}

public class FavoriteSyncResultDto
{
    public int SyncedCount { get; set; }

    public List<Guid> DeletedQuestionIds { get; set; } = [];
}
