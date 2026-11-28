using Anthropic;
using CarSellingAndRental.Data;
using CarSellingAndRental.Services.AdminAi;
using CarSellingAndRental.Services.Assistant;
using CarSellingAndRental.Services.SmartSearch;
using CarSellingAndRental.Models;
using Microsoft.AspNetCore.Identity;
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
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddControllersWithViews();

// AI assistant. "Assistant:Provider" picks the engine:
//   "Ollama"    - free local model (default); needs Ollama running with the model from "Ollama:Model".
//   "Anthropic" - Claude; the API key comes from User Secrets ("Anthropic:ApiKey") or the ANTHROPIC_API_KEY
//                 environment variable, never from appsettings.json.
builder.Services.AddMemoryCache();
builder.Services.AddScoped<CarAssistantTools>();
if (string.Equals(builder.Configuration["Assistant:Provider"], "Anthropic", StringComparison.OrdinalIgnoreCase))
{
    var anthropicKey = builder.Configuration["Anthropic:ApiKey"] ?? Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    if (!string.IsNullOrWhiteSpace(anthropicKey))
        builder.Services.AddSingleton(new AnthropicClient { ApiKey = anthropicKey });
    builder.Services.AddScoped<IAssistantEngine, ClaudeAssistantEngine>();
    builder.Services.AddScoped<ISmartSearchParser, ClaudeSmartSearchParser>();
    builder.Services.AddScoped<ICarDescriptionWriter, ClaudeDescriptionWriter>();
    builder.Services.AddScoped<IPhotoAnalyzer, ClaudePhotoAnalyzer>();
}
else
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

var app = builder.Build();

await DbSeeder.SeedAsync(app.Services);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/StatusCode/{0}");
app.UseHttpsRedirection();
// Serves files uploaded at runtime (wwwroot/uploads), which MapStaticAssets doesn't know about.
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
