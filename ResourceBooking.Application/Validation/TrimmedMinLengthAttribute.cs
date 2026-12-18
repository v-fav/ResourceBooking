using System.ComponentModel.DataAnnotations;

namespace ResourceBooking.Application.Validation;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class TrimmedMinLengthAttribute(int length) : ValidationAttribute("The {0} field is too short after trimming.")
{
    public override bool IsValid(object? value) => value is not string text || text.Trim().Length >= length;
}
