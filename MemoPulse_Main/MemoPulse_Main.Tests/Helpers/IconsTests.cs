using MemoPulse.Helpers;

namespace MemoPulse_Main.Tests.Helpers;

public class IconsTests
{
    [Theory]
    [InlineData("back")]
    [InlineData("bell")]
    [InlineData("calendar")]
    [InlineData("check")]
    [InlineData("check-circle")]
    [InlineData("chevron")]
    [InlineData("clock")]
    [InlineData("edit")]
    [InlineData("flag")]
    [InlineData("home")]
    [InlineData("list")]
    [InlineData("login")]
    [InlineData("map")]
    [InlineData("nav")]
    [InlineData("pause")]
    [InlineData("pin")]
    [InlineData("plus")]
    [InlineData("radar")]
    [InlineData("repeat")]
    [InlineData("search")]
    [InlineData("shield")]
    [InlineData("sparkles")]
    [InlineData("trash")]
    [InlineData("walk")]
    [InlineData("bag")]
    [InlineData("x")]
    [InlineData("alarm")]
    public void Get_KnownIcon_RendersSvgWithRequestedSize(string iconName)
    {
        var html = Icons.Get(iconName, 20).ToString()!;

        Assert.StartsWith("<svg aria-hidden=\"true\" width=\"20\" height=\"20\" viewBox=\"0 0 24 24\"", html);
        Assert.EndsWith("</svg>", html);
    }

    [Theory]
    [InlineData("unknown-icon")]
    [InlineData("")]
    [InlineData("BELL")]
    public void Get_UnknownOrWrongCaseName_FallsBackToPin(string invalidName)
    {
        var fallback = Icons.Get(invalidName, 16).ToString();
        var pin = Icons.Get("pin", 16).ToString();

        Assert.Equal(pin, fallback);
    }

    [Theory]
    [InlineData("Grocery", "bag")]
    [InlineData("Home", "home")]
    [InlineData("Gym", "walk")]
    [InlineData("Work", "calendar")]
    [InlineData("Other", "pin")]
    [InlineData("Cafe", "pin")]
    public void CategoryIcon_MapsCategoriesCorrectly(string category, string expectedIcon)
    {
        Assert.Equal(expectedIcon, Icons.CategoryIcon(category));
    }
}
