using FluentValidation;

namespace Api.Validation;

// Додаткове завдання 2: фільтр кінцевої точки. Виконується ПЕРЕД обробником маршруту:
// знаходить аргумент типу T, перевіряє його валідатором з DI і за помилок одразу повертає
// 400 ValidationProblem (словник «поле → повідомлення»), не викликаючи обробник.
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        T? argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is null)
        {
            return await next(context);
        }

        var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
        if (result.IsValid)
        {
            return await next(context);
        }

        Dictionary<string, string[]> errors = result.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray());
        return TypedResults.ValidationProblem(errors);
    }
}

public static class ValidationFilterExtensions
{
    // .WithValidation<SaveProductRequest>() — коротший запис для AddEndpointFilter<ValidationFilter<T>>()
    public static RouteHandlerBuilder WithValidation<T>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidationFilter<T>>();
}
