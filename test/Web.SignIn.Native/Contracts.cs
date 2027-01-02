using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Validation;

namespace Meadowlark.Foundation.Web.SignIn.Native;

// The app's contract: what its endpoints take and return.

internal sealed record Order(
    [property: Required] string Customer, IReadOnlyList<OrderLine> Lines, OrderLine? Gift, IReadOnlyDictionary<string, OrderLine>? Extras = null);

internal sealed record OrderLine([property: StringLength(5)] string Item, [property: Range(1, 9)] int Count);

internal sealed record Paging
{
    [Range(1, 9)]
    public int Size { get; init; }
}

internal sealed record Stay(int From, int To) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        To < From ? [new ValidationResult("beforeFrom", [nameof(To)])] : [];
}

internal enum Color
{
    Red,
    Blue,
}

internal sealed record Paint(Color Color);

internal sealed record Household(string House);

// Binds itself, so no JSON context keeps its rule.
internal sealed record Offset
{
    [Range(1, 9)]
    public int Value { get; init; }

    public static ValueTask<Offset?> BindAsync(HttpContext context) => ValueTask.FromResult<Offset?>(new Offset { Value = 99 });
}

[SkipValidation]
internal sealed record Tenant(string Name)
{
    public static ValueTask<Tenant?> BindAsync(HttpContext context) => ValueTask.FromResult<Tenant?>(new Tenant("north"));
}
