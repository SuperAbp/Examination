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
}
