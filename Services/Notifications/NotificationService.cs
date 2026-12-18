using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Html;
using Microsoft.Extensions.Localization;
using CarSellingAndRental.Data;
using CarSellingAndRental.Models;
using Microsoft.EntityFrameworkCore;

namespace CarSellingAndRental.Services.Notifications;

/// <summary>
/// Adds and reads the bell notifications. A notification with no user is for the admins.
/// Add* methods only stage the notification: it is saved with the caller's SaveChanges, in the same transaction
/// as the change it reports.
/// </summary>
public class NotificationService
{
    private readonly ApplicationDbContext _db;

    public NotificationService(ApplicationDbContext db) => _db = db;

    public void AddForAdmins(string key, string icon, string? link, params string[] args) => Add(null, key, icon, link, args);

    public void AddForUser(string userId, string key, string icon, string? link, params string[] args) => Add(userId, key, icon, link, args);

    private void Add(string? userId, string key, string icon, string? link, string[] args) =>
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Key = key,
            Icon = icon,
            Link = link,
            Args = args.Length == 0 ? null : JsonSerializer.Serialize(args),
        });

    /// <summary>The notifications of one customer, or of the admins when <paramref name="userId"/> is null.</summary>
    public IQueryable<Notification> For(string? userId) =>
        userId is null ? _db.Notifications.Where(n => n.UserId == null) : _db.Notifications.Where(n => n.UserId == userId);

    public Task<int> UnreadCountAsync(string? userId) => For(userId).CountAsync(n => !n.IsRead);

    /// <summary>Marks one notification read and returns it, or null when it isn't one of this reader's.</summary>
    public async Task<Notification?> OpenAsync(int id, string? userId)
    {
        var n = await For(userId).FirstOrDefaultAsync(x => x.Id == id);
        if (n is { IsRead: false })
        {
            n.IsRead = true;
            await _db.SaveChangesAsync();
        }
        return n;
    }

    public async Task MarkAllReadAsync(string? userId)
    {
        var unread = await For(userId).Where(n => !n.IsRead).ToListAsync();
        unread.ForEach(n => n.IsRead = true);
        await _db.SaveChangesAsync();
    }

    public static object[] ArgsOf(Notification n) =>
        string.IsNullOrEmpty(n.Args) ? Array.Empty<object>() : JsonSerializer.Deserialize<string[]>(n.Args)!.Cast<object>().ToArray();

    /// <summary>
    /// The notification in the reader's language. Each value (a name, a car, an amount) is isolated in its own
    /// &lt;bdi&gt;, so an Arabic name inside an English sentence (or the reverse) doesn't flip the whole line.
    /// </summary>
    // Keeps Arabic as readable text (the default encoder writes it as &#x...; codes); < > & " are still escaped.
    private static readonly HtmlEncoder Encoder = HtmlEncoder.Create(System.Text.Unicode.UnicodeRanges.All);

    public static IHtmlContent Render(IStringLocalizer localizer, Notification n)
    {
        var template = Encoder.Encode(localizer[n.Key].Value);
        var args = ArgsOf(n).Select(a => (object)$"<bdi>{Encoder.Encode(a?.ToString() ?? "")}</bdi>").ToArray();
        try { return new HtmlString(string.Format(template, args)); }
        catch (FormatException) { return new HtmlString(template); }
    }

    /// <summary>Only links inside the site, so a stored link can never send someone to another website.</summary>
    public static string SafeLink(string? link) =>
        !string.IsNullOrEmpty(link) && link.StartsWith('/') && !link.StartsWith("//") && !link.StartsWith("/\\") ? link : "/";
}
