using E_LaptopShop.Application.Features.Categories.Commands.UpdateCategory;
using FluentValidation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace E_LaptopShop.Application.Features.Categories.Validations
{
    public class UpdateCategoryCommandValidator : AbstractValidator<UpdateCategoryCommand>
    {
        public UpdateCategoryCommandValidator()
        {
            RuleFor(x => x.RequestDto.Name)
                .NotEmpty().WithMessage("Name is required")
                .MaximumLength(100).WithMessage("Name must not exceed 100 characters");
            RuleFor(x => x.RequestDto.Description)
                .MaximumLength(255).WithMessage("Description must not exceed 255 characters");
            // ParentId: null = giữ nguyên, 0 = chuyển về gốc
            RuleFor(x => x.RequestDto.ParentId)
                .GreaterThanOrEqualTo(0).When(x => x.RequestDto.ParentId.HasValue).WithMessage("ParentId must be 0 (root) or a positive id");
            RuleFor(x => x.RequestDto.GroupId)
                .GreaterThan(0).When(x => x.RequestDto.GroupId.HasValue).WithMessage("GroupId must be a positive id");
            RuleFor(x => x.RequestDto.DisplayOrder)
                .GreaterThanOrEqualTo(0).When(x => x.RequestDto.DisplayOrder.HasValue).WithMessage("DisplayOrder must not be negative");
        }
    }
}
