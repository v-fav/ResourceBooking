using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.Validation;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class NoControlCharactersAttribute : ValidationAttribute
{
    public bool AllowLineBreaks { get; set; }

    public NoControlCharactersAttribute() : base("The {0} field contains unsupported control characters.") { }

    public override bool IsValid(object? value) =>
        value is not string text || text.All(c => !char.IsControl(c) || (AllowLineBreaks && c is '\r' or '\n'));
}
