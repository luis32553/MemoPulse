using Microsoft.AspNetCore.Mvc.Razor;

public class MobileViewLocationExpander : IViewLocationExpander
{
    public void PopulateValues(ViewLocationExpanderContext context)
    {
        var userAgent = context.ActionContext.HttpContext.Request.Headers["User-Agent"].ToString();
        var isMobile = userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase);
        context.Values["device"] = isMobile ? "mobile" : "desktop";
    }

    public IEnumerable<string> ExpandViewLocations(
        ViewLocationExpanderContext context, IEnumerable<string> viewLocations)
    {
        foreach (var location in viewLocations)
        {
            if (context.Values["device"] == "mobile")
            {
                yield return location.Replace(".cshtml", ".Mobile.cshtml");
            }
            yield return location;
        }
    }
}