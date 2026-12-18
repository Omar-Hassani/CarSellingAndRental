using Microsoft.Extensions.Localization;

namespace CarSellingAndRental.Helpers;

/// <summary>
/// Texts used by the JavaScript files. The layout renders them, translated, into <c>window.i18n</c>, and the scripts
/// read them with <c>t("English text")</c>. Add every new JavaScript text here (and its Arabic in SharedResource.ar.resx).
/// </summary>
public static class JsTranslations
{
    public static readonly string[] Keys =
    new[] {
        // Shared
        "Something went wrong. Please try again.",

        // assistant.js
        "The previous conversation got long, so I started a new one.",
        "Network error. Check your connection and try again.",

        // admin-ai.js: description writer
        "Replace the current description with an AI-written one?",
        "Please review: {0}.",
        "Written by AI and checked against the car details: no invented numbers or equipment. Feel free to edit it.",

        // admin-ai.js: price suggestion
        "{0}: not enough similar cars.",
        "{0}% similar",
        "range {0} – {1}",
        "{0} confidence",
        "High", "Medium", "Low",
        "Use",
        "No really similar car in your inventory yet - treat this as a rough guide.",
        "Based on {0} similar cars (adjusted for year & mileage)",
        "Suggested sale price",
        "Suggested daily rate",
        "/day",
        "Applied ✓",

        // admin-ai.js: auto-fill from photo
        "This file is not an image the browser can read.",
        "Choose a photo first.",
        "The photo doesn't seem to show a car.",
        "Make", "Model", "Year", "Body Type", "Fuel", "Seats", "Color",
        "Sedan", "SUV", "Hatchback", "Coupe", "Convertible", "Pickup", "Van",
        "Petrol", "Diesel", "Hybrid", "Electric",
        "White", "Black", "Silver", "Grey", "Blue", "Red", "Green", "Yellow", "Orange", "Brown", "Beige", "Gold", "Purple",
        "Filled from the photo ({0} confidence) - please check before saving:",
        "nothing could be recognised",
        "Undo",
    };

    public static Dictionary<string, string> For(IStringLocalizer localizer) =>
        Keys.Distinct().ToDictionary(k => k, k => localizer[k].Value);
}
