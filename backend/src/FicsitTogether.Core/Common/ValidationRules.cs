using FluentValidation;

namespace FicsitTogether.Core.Common;

internal static class ValidationRules
{
    /// <summary>For ids in a request body, which are empty when the field is missing.</summary>
    public static IRuleBuilderOptions<T, Guid> RequiredId<T>(this IRuleBuilder<T, Guid> rule) =>
        rule.NotEmpty().WithMessage("Invalid UUID format");

    /// <summary>Only checks the length, so a name of just spaces is allowed.</summary>
    public static IRuleBuilderOptions<T, string?> RequiredText<T>(this IRuleBuilderInitial<T, string?> rule, string name, int maxLength) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(text => !string.IsNullOrEmpty(text)).WithMessage($"{name} is required")
            .MaximumLength(maxLength).WithMessage($"{name} must be at most {maxLength} characters");
}
