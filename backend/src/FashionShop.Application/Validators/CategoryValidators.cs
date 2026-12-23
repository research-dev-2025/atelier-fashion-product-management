using FashionShop.Application.DTOs;
using FluentValidation;

namespace FashionShop.Application.Validators;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
    public CreateCategoryRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Category name is required.")
            .MaximumLength(150);

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => x.Description is not null);

        RuleFor(x => x.AttributeSchema)
            .Must(list => list is null || list.Count <= 30)
            .WithMessage("A category can define at most 30 recommended attributes.");

        RuleForEach(x => x.AttributeSchema)
            .NotEmpty().WithMessage("Attribute key cannot be empty.")
            .MaximumLength(64).WithMessage("Attribute key cannot exceed 64 characters.")
            .Matches("^[a-zA-Z0-9_\\- ]+$").WithMessage("Attribute key contains invalid characters.")
            .When(x => x.AttributeSchema is not null);
    }
}
