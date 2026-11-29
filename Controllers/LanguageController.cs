using CarSellingAndRental.Helpers;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace CarSellingAndRental.Controllers;

/// <summary>Switches the site language (English / Arabic) and remembers the choice in a cookie for a year.</summary>
public class LanguageController : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Set(string culture, string? returnUrl)
    {
        if (culture is not (Languages.English or Languages.Arabic)) culture = Languages.English;

        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax });

        // Only redirect inside the site (no open redirects).
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }
}
