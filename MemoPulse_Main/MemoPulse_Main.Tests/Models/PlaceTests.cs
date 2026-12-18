using System.ComponentModel.DataAnnotations;
using MemoPulse.Models;

namespace MemoPulse_Main.Tests.Models;

public class PlaceTests
{
    [Fact]
    public void Place_HasExpectedDefaults()
    {
        var place = new Place();
        Assert.Equal("", place.Name);
        Assert.Equal("", place.Address);
        Assert.Equal(150, place.RadiusM);
        Assert.Equal("Other", place.Category);
        Assert.Empty(place.Reminders);
    }

    [Theory]
    [InlineData("Market", 50, "Grocery", true)]
    [InlineData("Market", 5000, "Other", true)]
    [InlineData("", 150, "Other", false)]
    [InlineData("Market", 49, "Other", false)]
    [InlineData("Market", 5001, "Other", false)]
    public void Place_Validation_EnforcesNameAndRadiusRange(string name, int radius, string category, bool expectedValid)
    {
        var place = new Place { Name = name, RadiusM = radius, Category = category };
        var results = new List<ValidationResult>();
        var actual = Validator.TryValidateObject(place, new ValidationContext(place), results, validateAllProperties: true);

        Assert.Equal(expectedValid, actual);
    }

    [Fact]
    public void Place_Validation_EnforcesStringLengthLimits()
    {
        var place = new Place
        {
            Name = new string('n', 121),
            Address = new string('a', 251),
            Category = new string('c', 31),
            RadiusM = 150
        };
        var results = new List<ValidationResult>();
        var ok = Validator.TryValidateObject(place, new ValidationContext(place), results, validateAllProperties: true);

        Assert.False(ok);
        Assert.Equal(3, results.Count);
    }
}
