using System;
using FluentValidation;
using Microsoft.Extensions.Localization;
using SuperAbp.Exam.KnowledgePoints;
using SuperAbp.Exam.Localization;

namespace SuperAbp.Exam.Admin.KnowledgePoints;

public class KnowledgePointCreateDtoValidator : AbstractValidator<KnowledgePointCreateDto>
{
    public KnowledgePointCreateDtoValidator(IStringLocalizer<ExamResource> local)
    {
        RuleFor(x => x.QuestionBankId)
            .NotEqual(Guid.Empty)
            .WithMessage(local["The {0} field is required.", "{PropertyName}"]);

        RuleFor(x => x.Name)
            .NotNull()
            .NotEmpty()
            .WithMessage(local["The {0} field is required.", "{PropertyName}"])
            .MaximumLength(KnowledgePointConsts.MaxNameLength);
    }
}
