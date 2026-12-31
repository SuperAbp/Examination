using System;
using FluentValidation;
using Microsoft.Extensions.Localization;
using SuperAbp.Exam.Localization;

namespace SuperAbp.Exam.Admin.KnowledgePoints;

public class KnowledgePointCreateDtoValidator : AbstractValidator<KnowledgePointCreateDto>
{
    public KnowledgePointCreateDtoValidator(IStringLocalizer<ExamResource> local)
    {
        Include(new KnowledgePointCreateOrUpdateDtoBaseValidator(local));

        RuleFor(x => x.QuestionBankId)
            .NotEqual(Guid.Empty)
            .WithMessage(local["The {0} field is required.", "{PropertyName}"]);
    }
}
