using System.ComponentModel.DataAnnotations;
using ResourceBooking.Application.DTOs;
using ResourceBooking.Application.Validation;

namespace ResourceBooking.Tests.Unit;

public sealed class Stage7ValidationTests
{
    [Theory]
    [InlineData("Зала №1", true)]
    [InlineData("Bad\nName", false)]
    [InlineData("Bad\tName", false)]
    [InlineData("Bad\u0000Name", false)]
    public void SingleLineRules(string value, bool valid) =>
        Assert.Equal(valid, new NoControlCharactersAttribute().IsValid(value));

    [Fact]
    public void Description_AllowsOnlyLineBreaksAmongControlCharacters()
    {
        var attribute = new NoControlCharactersAttribute { AllowLineBreaks = true };
        Assert.True(attribute.IsValid("First\r\nSecond"));
        Assert.False(attribute.IsValid("First\tSecond"));
        Assert.True(attribute.IsValid(null));
    }

    [Fact]
    public void DTO_RejectsNamesTooShortAfterTrimming()
    {
        var request = new CreateResourceRequest { Name = "  A  ", Type = "Room", OwnerId = 1 };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), errors, true));
        Assert.Contains(errors, e => e.MemberNames.Contains("Name"));
    }
}
