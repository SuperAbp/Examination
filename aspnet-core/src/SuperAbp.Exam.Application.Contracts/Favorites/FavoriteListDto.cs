using System;
using System.Collections.Generic;

namespace SuperAbp.Exam.Favorites;

public class FavoriteListDto
{
    public Guid Id { get; set; }

    public Guid QuestionId { get; set; }

    public Guid QuestionBankId { get; set; }

    public string QuestionBankTitle { get; set; } = string.Empty;

    public required string QuestionContent { get; set; }

    public required int QuestionType { get; set; }

    public IReadOnlyList<Guid> KnowledgePointIds { get; set; } = [];

    public IReadOnlyList<string> KnowledgePoints { get; set; } = [];

    public DateTime CreationTime { get; set; }
}