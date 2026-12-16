namespace Clickloom.Core;

public static class BrowserCircles
{
    public static CircleTemplate? Identify(string? path) => Path.GetFileName(path)?.ToLowerInvariant() switch
    {
        "chrome.exe" => CircleTemplate.Chrome,
        "msedge.exe" => CircleTemplate.Edge,
        "firefox.exe" => CircleTemplate.Firefox,
        "brave.exe" => CircleTemplate.Brave,
        "opera.exe" => string.Equals(Path.GetFileName(Path.GetDirectoryName(OperaIdentity(path!))), "Opera GX",
            StringComparison.OrdinalIgnoreCase) ? CircleTemplate.OperaGX : CircleTemplate.Opera,
        _ => null
    };

    // Opera's shortcut and versioned browser process can point to different files in one installation.
    public static string? OperaIdentity(string? path)
    {
        if (!string.Equals(Path.GetFileName(path), "opera.exe", StringComparison.OrdinalIgnoreCase)) return path;
        string? folder = Path.GetDirectoryName(path);
        return Version.TryParse(Path.GetFileName(folder), out _) && Path.GetDirectoryName(folder) is { Length: > 0 } root
            ? Path.Combine(root, "opera.exe") : path;
    }

    public static bool SameApplication(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
        || (a?.EndsWith("opera.exe", StringComparison.OrdinalIgnoreCase) == true
            && b?.EndsWith("opera.exe", StringComparison.OrdinalIgnoreCase) == true
            && string.Equals(OperaIdentity(a), OperaIdentity(b), StringComparison.OrdinalIgnoreCase));

    public static readonly IReadOnlyList<CircleActionDefinition> Sites = new[]
    {
        Site("x", "X", "https://x.com/"),
        Site("instagram", "Instagram", "https://www.instagram.com/"),
        Site("twitch", "Twitch", "https://www.twitch.tv/"),
        Site("discord", "Discord", "https://discord.com/"),
        Site("tiktok", "TikTok", "https://www.tiktok.com/"),
        Site("youtube", "YouTube", "https://www.youtube.com/"),
        Site("whatsapp", "WhatsApp Web", "https://web.whatsapp.com/"),
        Site("github", "GitHub", "https://github.com/", "Work sites"),
        Site("gmail", "Gmail", "https://mail.google.com/", "Work sites"),
        Site("drive", "Google Drive", "https://drive.google.com/", "Work sites")
    };

    private static CircleActionDefinition Site(string id, string title, string url, string category = "Social sites") =>
        new("site." + id, "System Actions", category, title, "site." + id,
            new() { Action = new() { Kind = ActionKind.OpenBrowserSite, ApplicationPath = url } });

    public const string OperaShortcuts = "opera://settings/keyboardShortcuts";
    public const string GXControl = "opera://gx-control/";
    public const string Grok = "https://grok.com/";

    public const string BraveShields = "brave://shields/";

    public static bool IsKnownPage(string? url) => url is GXControl or OperaShortcuts or BraveShields || IsSite(url);

    public static bool CanOpen(CircleTemplate browser, string? url) => browser switch
    {
        CircleTemplate.OperaGX => url is GXControl or OperaShortcuts || IsSite(url),
        CircleTemplate.Brave => url == BraveShields || IsSite(url),
        CircleTemplate.Opera => url == OperaShortcuts || IsSite(url),
        CircleTemplate.Edge or CircleTemplate.Firefox or CircleTemplate.Chrome => IsSite(url),
        _ => false
    };

    public static bool IsSite(string? url) => url == Grok || Sites.Any(s => s.Template.Action.ApplicationPath == url);

    public static string Bookmarks(CircleTemplate browser) => browser switch
    {
        CircleTemplate.Firefox => "firefox.library",
        CircleTemplate.Edge => "edge.favorites",
        CircleTemplate.Opera or CircleTemplate.OperaGX => "opera.bookmarks",
        _ => "browser.bookmarks"
    };
}
