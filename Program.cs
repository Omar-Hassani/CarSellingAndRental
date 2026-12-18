using CarSellingAndRental;
using CarSellingAndRental.Data;
using CarSellingAndRental.Helpers;
using CarSellingAndRental.Services.AdminAi;
using CarSellingAndRental.Services.Assistant;
using CarSellingAndRental.Services.SmartSearch;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = false;
        options.Password.RequiredLength = 6;
        options.User.RequireUniqueEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<LocalizedIdentityErrorDescriber>()
    .AddDefaultTokenProviders();

// Re-check the sign-in cookie every minute, so a role change or a deleted account
// (done from Admin > Users) takes effect quickly instead of after the default 30 minutes.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

// English / Arabic. The English text is the translation key; Arabic lives in Resources/SharedResource.ar.resx.
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews(options => options.ModelMetadataDetailsProviders.Add(new DefaultValidationMessages()))
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));
builder.Services.AddOptions<Microsoft.AspNetCore.Mvc.MvcOptions>()
    .Configure<Microsoft.Extensions.Localization.IStringLocalizerFactory>((options, factory) =>
    {
        ValidationLocalization.Localize(options, factory.Create(typeof(SharedResource)));
        options.ModelMetadataDetailsProviders.Add(new LocalizedPropertyNames(factory.Create(typeof(SharedResource))));
    });
// Write Arabic letters as they are in the HTML (not as &#x...; entities): the Arabic pages are much smaller.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(options =>
    options.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(
        System.Text.Unicode.UnicodeRanges.BasicLatin, System.Text.Unicode.UnicodeRanges.Latin1Supplement,
        System.Text.Unicode.UnicodeRanges.GeneralPunctuation, System.Text.Unicode.UnicodeRanges.Arabic,
        System.Text.Unicode.UnicodeRanges.ArabicPresentationFormsA, System.Text.Unicode.UnicodeRanges.ArabicPresentationFormsB));
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture(Languages.English);
    options.SupportedCultures = Languages.Supported;
    options.SupportedUICultures = Languages.Supported;
    // The language button sets a cookie; without it the browser's language decides (Accept-Language).
    options.RequestCultureProviders = new List<IRequestCultureProvider> { new CookieRequestCultureProvider(), new AcceptLanguageHeaderRequestCultureProvider() };
});

// AI assistant, smart search and admin AI tools use the free local model through Ollama
// ("Ollama:Model" / "Ollama:VisionModel"). The Claude engine is not available in this .NET 7 version:
// the Anthropic library needs System.Text.Json 10, which breaks ASP.NET Core 7.
builder.Services.AddMemoryCache();
builder.Services.AddScoped<CarAssistantTools>();
{
    void ConfigureOllama(HttpClient http, TimeSpan timeout)
    {
        http.BaseAddress = new Uri(builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434/");
        http.Timeout = timeout;
    }
    builder.Services.AddHttpClient<IAssistantEngine, OllamaAssistantEngine>(http => ConfigureOllama(http, TimeSpan.FromMinutes(3)));
    builder.Services.AddHttpClient<ISmartSearchParser, OllamaSmartSearchParser>(http => ConfigureOllama(http, TimeSpan.FromSeconds(60)));
    builder.Services.AddHttpClient<ICarDescriptionWriter, OllamaDescriptionWriter>(http => ConfigureOllama(http, TimeSpan.FromMinutes(3)));
    // The vision model is separate ("Ollama:VisionModel") and slower: loading it and reading an image can take a minute.
    builder.Services.AddHttpClient<IPhotoAnalyzer, OllamaPhotoAnalyzer>(http => ConfigureOllama(http, TimeSpan.FromMinutes(4)));
}

// Admin AI tools: the price suggestion is a KNN algorithm over the inventory (no language model needed).
builder.Services.AddScoped<PriceEstimator>();

// Online deposits for purchase requests. The demo gateway moves no real money (see DemoPaymentGateway for its test cards);
// to take real payments, register another IPaymentGateway here.
builder.Services.AddSingleton<CarSellingAndRental.Services.Payments.IPaymentGateway, CarSellingAndRental.Services.Payments.DemoPaymentGateway>();
builder.Services.AddScoped<CarSellingAndRental.Services.Notifications.NotificationService>();
builder.Services.AddScoped<CarSellingAndRental.Services.Purchases.PurchaseWorkflow>();
builder.Services.AddScoped<CarSellingAndRental.Services.Payments.DepositService>();
builder.Services.AddScoped<CarSellingAndRental.Services.Rentals.RentalWorkflow>();

var app = builder.Build();

await DbSeeder.SeedAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    // Only outside development: with the "http" launch profile there is no HTTPS port and the redirect only logs a warning.
    app.UseHttpsRedirection();
}

app.UseRequestLocalization();
app.UseStatusCodePagesWithReExecute("/Home/StatusCode/{0}");
// Serves wwwroot (CSS, JS, images, fonts and files uploaded at runtime).
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
