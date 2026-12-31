using FluentValidation;
using Microsoft.Extensions.Localization;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.Localization;

namespace SuperAbp.Exam.Admin.KnowledgePoints;

public class KnowledgePointCreateOrUpdateDtoBaseValidator : AbstractValidator<KnowledgePointCreateOrUpdateDtoBase>
{
    public KnowledgePointCreateOrUpdateDtoBaseValidator(IStringLocalizer<ExamResource> local)
    {
        RuleFor(x => x.Name)
            .NotNull()
            .NotEmpty()
            .WithMessage(local["The {0} field is required.", "{PropertyName}"])
            .MaximumLength(KnowledgePointConsts.MaxNameLength);
    }
}
