using FluentValidation;
using Microsoft.Extensions.Localization;
using SuperAbp.Exam.Localization;

namespace SuperAbp.Exam.Admin.KnowledgePoints;

public class KnowledgePointUpdateDtoValidator : AbstractValidator<KnowledgePointUpdateDto>
{
    public KnowledgePointUpdateDtoValidator(IStringLocalizer<ExamResource> local)
    {
        Include(new KnowledgePointCreateOrUpdateDtoBaseValidator(local));
    }
}
