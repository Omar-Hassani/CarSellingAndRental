namespace CarSellingAndRental.Models;

/// <summary>
/// A message shown under the bell icon. <see cref="UserId"/> is the customer it is for; null means it is for the admins.
/// The text is stored as an English template (<see cref="Key"/>, also the translation key) with its values in
/// <see cref="Args"/>, so each reader sees it in their own language.
/// </summary>
public class Notification
{
    public int Id { get; set; }

    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public string Key { get; set; } = string.Empty;

    /// <summary>The template's values as a JSON array of strings.</summary>
    public string? Args { get; set; }

    /// <summary>Bootstrap icon name, e.g. "bi-bag-check".</summary>
    public string Icon { get; set; } = "bi-bell";

    /// <summary>Where clicking the notification goes (a local URL).</summary>
    public string? Link { get; set; }

    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
