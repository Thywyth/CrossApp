using CrossApp.Contracts;
using FluentValidation;

namespace Api.Validation;

// Додаткове завдання 2: правила валідації вхідного DTO на FluentValidation.
// Обов'язкові рядки, межі довжини, невід'ємна кількість; кожне правило прив'язане до свого поля.
public sealed class SaveProductRequestValidator : AbstractValidator<SaveProductRequest>
{
    public SaveProductRequestValidator()
    {
        // WithMessage стосується лише правила, що стоїть безпосередньо перед ним, тому повідомлення — після кожного
        RuleFor(r => r.Sku)
            .NotEmpty().WithMessage("Артикул обов'язковий.")
            .MaximumLength(32).WithMessage("Артикул — до 32 символів.");   // як стовпець Sku у БД (тиждень 11)

        RuleFor(r => r.Name)
            .NotEmpty().WithMessage("Назва обов'язкова, до 200 символів.")
            .MaximumLength(200).WithMessage("Назва обов'язкова, до 200 символів.");

        RuleFor(r => r.Unit)
            .NotEmpty().WithMessage("Одиниця виміру обов'язкова, до 20 символів.")
            .MaximumLength(20).WithMessage("Одиниця виміру обов'язкова, до 20 символів.");

        RuleFor(r => r.Quantity)
            .GreaterThanOrEqualTo(0).WithMessage("Кількість не може бути від'ємною.");
    }
}

public sealed class StockChangeRequestValidator : AbstractValidator<StockChangeRequest>
{
    public StockChangeRequestValidator()
    {
        RuleFor(r => r.Quantity)
            .GreaterThan(0).WithMessage("Кількість має бути більшою за нуль.");
    }
}
