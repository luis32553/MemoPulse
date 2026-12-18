using System.ComponentModel.DataAnnotations;
using MemoPulse.Models;

namespace MemoPulse_Main.Tests.Models;

public class OtherTests
{
    [Fact]
    public void Entities_HaveExpectedDefaults()
    {
        var alert = new FiredAlert();
        Assert.Equal(AlertState.New, alert.State);
        Assert.Null(alert.SnoozedUntil);

        var suggestion = new Suggestion();
        Assert.Equal("Routine pattern", suggestion.PatternType);
        Assert.Equal(TriggerType.Time, suggestion.TriggerType);
        Assert.Equal(Direction.Arrive, suggestion.Direction);
        Assert.Equal(Priority.Normal, suggestion.Priority);
        Assert.False(suggestion.AutoCreatable);
        Assert.False(suggestion.Dismissed);
        Assert.False(suggestion.Accepted);

        var setting = new AppSetting();
        Assert.True(setting.AutoCreate);
    }

    [Fact]
    public void Suggestion_DataAnnotations_RejectMissingOrOversizedKeyAndTitle()
    {
        var invalid = new Suggestion { Key = "", Title = new string('a', 121) };
        var results = new List<ValidationResult>();
        var ok = Validator.TryValidateObject(invalid, new ValidationContext(invalid), results, validateAllProperties: true);

        Assert.False(ok);
        Assert.Equal(2, results.Count);
    }

    [Fact]
    public void UserProfile_DataAnnotations_RequireNonEmptyNameWithin80Chars()
    {
        var empty = new UserProfile { Name = "" };
        Assert.False(Validator.TryValidateObject(empty, new ValidationContext(empty), new List<ValidationResult>(), true));

        var tooLong = new UserProfile { Name = new string('x', 81) };
        Assert.False(Validator.TryValidateObject(tooLong, new ValidationContext(tooLong), new List<ValidationResult>(), true));

        var valid = new UserProfile { Name = "Casey" };
        Assert.True(Validator.TryValidateObject(valid, new ValidationContext(valid), new List<ValidationResult>(), true));
    }
}
