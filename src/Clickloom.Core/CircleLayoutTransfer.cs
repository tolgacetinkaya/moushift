using System.Text.Json;
using System.Text.Json.Serialization;

namespace Clickloom.Core;

public enum CircleTemplate { Browser, Media, WindowManagement, Word, Excel, WordReview, ExcelData, Slack, VSCode, Notion, Chrome, Codex, Claude, Grok, Kimi, ZCode, Edge, Firefox, Brave, Opera, OperaGX, Teams }

public sealed record PortableCircleLayout(List<RingSlot> Slots, int OmittedActions);
public sealed record PortableCircleExport(byte[] Content, int OmittedActions);

public static class CircleLayoutTransfer
{
    private const int FileVersion = 1;
    private const int MainSlotCount = 8;
    private const int MaximumFileBytes = 512 * 1024;
    private const string Folder = "folder";
    private const string Empty = "empty";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        MaxDepth = 12,
        WriteIndented = true
    };

    private static readonly IReadOnlyDictionary<string, CircleActionDefinition> PortableActions =
        CircleCatalog.Actions.Where(action => !action.NeedsConfiguration
                && (action.Template.Kind == RingSlotKind.Adjustment || action.Template.Action.Kind == ActionKind.Shortcut))
            .Concat(TemplateActions()).Concat(BrowserCircles.Sites).ToDictionary(action => action.Id, StringComparer.Ordinal);

    public static List<RingSlot> CreateTemplate(CircleTemplate template)
    {
        string[] actions = template switch
        {
            CircleTemplate.Browser => ["browser.newTab", "browser.reopenTab", "browser.closeTab", "browser.nextTab",
                "browser.address", "browser.reload", "navigation.back", "navigation.forward"],
            CircleTemplate.Media => ["media.play", "media.next", "volume.adjust", "volume.up",
                "media.stop", "volume.down", "volume.mute", "media.previous"],
            CircleTemplate.WindowManagement => ["navigation.tasks", "system.snapRight", "system.maximize", "navigation.nextDesktop",
                "navigation.desktop", "navigation.previousDesktop", "system.minimize", "system.snapLeft"],
            CircleTemplate.Word => ["keyboard.copy", "keyboard.paste", "keyboard.undo", "keyboard.redo",
                "keyboard.find", "word.replace", "word.comment", "word.link"],
            CircleTemplate.Excel => ["keyboard.copy", "keyboard.paste", "keyboard.undo", "keyboard.redo",
                "excel.filter", "excel.autoSum", "excel.format", "excel.date"],
            CircleTemplate.WordReview => ["word.comment", "word.track", "word.copyFormat", "word.pasteFormat",
                "word.spelling", "keyboard.find", "word.start", "word.end"],
            CircleTemplate.ExcelData => ["excel.pasteValues", "excel.pasteSpecial", "excel.filter", "excel.format",
                "excel.editCell", "excel.fillDown", "excel.fillRight", "excel.goTo"],
            CircleTemplate.Teams => ["teams.mic", Empty, "teams.hand", Empty, "teams.camera", Empty, "teams.share", Empty],
            CircleTemplate.Slack => ["slack.switch", "slack.search", "slack.channelSearch", "slack.compose",
                "slack.threads", "slack.activity", "slack.previousUnread", "slack.nextUnread"],
            CircleTemplate.VSCode => ["code.palette", "code.openFile", "code.findFiles", "code.definition",
                "code.references", "code.rename", "code.sidebar", "code.explorer"],
            CircleTemplate.Notion => ["notion.search", "notion.find", "notion.copyLink", "notion.newPage",
                "notion.newWindow", "notion.theme", "notion.bold", "notion.italic"],
            CircleTemplate.Chrome or CircleTemplate.Edge or CircleTemplate.Firefox or CircleTemplate.Brave
                or CircleTemplate.Opera or CircleTemplate.OperaGX => ["browser.newTab", "keyboard.copy", "navigation.forward",
                    "keyboard.paste", BrowserCircles.Bookmarks(template), "browser.reopenTab", "navigation.back", template switch
                    {
                        CircleTemplate.Edge => "edge.readAloud",
                        CircleTemplate.Firefox => "firefox.screenshot",
                        CircleTemplate.Brave => "brave.shields",
                        CircleTemplate.Opera => "opera.snapshot",
                        CircleTemplate.OperaGX => "gx.control",
                        _ => "chrome.searchTabs"
                    }],
            CircleTemplate.Codex => ["ai.dictation", "codex.browserTab", "ai.newChat", "keyboard.paste",
                "keyboard.undo", "keyboard.select", "keyboard.copy", "keyboard.find"],
            CircleTemplate.Claude => ["ai.windowsDictation", "keyboard.find", "ai.newChat", "keyboard.paste",
                "keyboard.undo", "keyboard.select", "keyboard.copy", "keyboard.emoji"],
            CircleTemplate.Grok => ["ai.windowsDictation", "keyboard.find", "grok.open", "keyboard.paste",
                "keyboard.undo", "keyboard.select", "keyboard.copy", "keyboard.emoji"],
            CircleTemplate.Kimi => ["ai.windowsDictation", "keyboard.find", "kimi.newChat", "keyboard.paste",
                "keyboard.undo", "keyboard.select", "keyboard.copy", "keyboard.emoji"],
            CircleTemplate.ZCode => ["ai.dictation", "zcode.commandCenter", "zcode.newTask", "zcode.terminal",
                "zcode.models", "code.sidebar", "keyboard.find", "zcode.workspace"],
            _ => throw new ArgumentOutOfRangeException(nameof(template))
        };
        return actions.Select((id, index) => id == Empty ? EmptySlot(index) : PortableActions[id].Create()).ToList();
    }

    private static RingSlot EmptySlot(int index) => new() { Name = "Action " + (index + 1) };

    public static IEnumerable<CircleActionDefinition> ApplicationActions(string? appPath) =>
        string.Equals(Path.GetFileName(appPath), "ms-teams.exe", StringComparison.OrdinalIgnoreCase)
            ? PortableActions.Values.Where(a => a.Category == "Teams meeting") : BrowserActions(appPath);

    public static IEnumerable<CircleActionDefinition> BrowserActions(string? appPath)
    {
        if (BrowserCircles.Identify(appPath) is not { } browser) yield break;
        string category = browser == CircleTemplate.OperaGX ? "Opera GX" : browser.ToString();
        string[] extra = browser switch
        {
            CircleTemplate.Firefox => ["firefox.screenshot", "firefox.sidebar", "firefox.history", "firefox.private"],
            CircleTemplate.Edge => ["edge.readingMode", "edge.duplicate", "edge.readAloud", "chrome.history", "chrome.downloads", "browser.private"],
            CircleTemplate.Opera or CircleTemplate.OperaGX => ["opera.snapshot", "opera.settings", "opera.extensions", "opera.messengers", "browser.private"],
            CircleTemplate.Brave => ["brave.shields", "chrome.history", "chrome.downloads", "browser.private"],
            _ => ["chrome.searchTabs", "chrome.taskManager", "chrome.history", "chrome.downloads", "browser.private"]
        };
        string[] common = ["browser.newTab", "browser.reopenTab", "browser.closeTab", "browser.nextTab", "browser.address",
            "browser.reload", "chrome.bookmark", BrowserCircles.Bookmarks(browser)];
        foreach (string id in common.Concat(extra))
            yield return PortableActions[id] with { Category = category };
        if (browser is CircleTemplate.Opera or CircleTemplate.OperaGX)
        {
            yield return PortableActions["opera.shortcuts"];
            if (browser == CircleTemplate.OperaGX) yield return PortableActions["gx.control"];
            foreach (var site in BrowserCircles.Sites.Where(site => site.Category == "Social sites"))
            {
                string title = site.Title == "WhatsApp Web" ? "WhatsApp" : site.Title;
                yield return new("sidebar." + site.Id[5..], "System Actions", "Opera sidebar · set shortcut",
                    "Open " + title + " panel", site.Icon, new() { Action = new() { Kind = ActionKind.Shortcut } }, true);
            }
        }
        foreach (var site in BrowserCircles.Sites) yield return site;
    }

    public static PortableCircleExport Export(IReadOnlyList<RingSlot> slots)
    {
        int omitted = 0;
        var layout = new LayoutFile(FileVersion, WriteSlots(slots, 0, ref omitted));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(layout, JsonOptions);
        if (bytes.Length > MaximumFileBytes)
            throw new InvalidDataException("Circle layout files must be 512 KB or smaller.");
        return new(bytes, omitted);
    }

    public static PortableCircleLayout Read(Stream stream)
    {
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var bytes = reader.ReadBytes(MaximumFileBytes + 1);
        if (bytes.Length > MaximumFileBytes)
            throw new InvalidDataException("Circle layout files must be 512 KB or smaller.");

        var layout = JsonSerializer.Deserialize<LayoutFile>(bytes, JsonOptions);
        if (layout?.Version != FileVersion || layout.Slots is null)
            throw new InvalidDataException("This Circle layout file version is unsupported.");

        int omitted = 0;
        var slots = ReadSlots(layout.Slots, 0, ref omitted);
        return new(slots, omitted);
    }

    private static List<LayoutSlot?> WriteSlots(IReadOnlyList<RingSlot> slots, int depth, ref int omitted)
    {
        ValidateSlotCount(slots.Count, depth);
        var portableSlots = new List<LayoutSlot?>(slots.Count);
        foreach (var slot in slots)
            portableSlots.Add(WriteSlot(slot, depth, ref omitted));
        return portableSlots;
    }

    private static LayoutSlot WriteSlot(RingSlot slot, int depth, ref int omitted)
    {
        if (slot.Kind == RingSlotKind.Folder)
            return new(Folder, PortableLabel(slot.Name), WriteSlots(slot.Children, depth + 1, ref omitted));

        if (slot.Sequence is not null)
        {
            omitted++;
            return new(Empty);
        }

        bool privateAction = CustomCircleAction.IsReference(slot.DefinitionId);
        if (PortableActions.TryGetValue(slot.DefinitionId ?? "", out var original)
            && (Matches(slot, original.Template) || (original.Template.Action.Kind is (ActionKind.OpenResource or ActionKind.OpenBrowserSite)
                && slot.Kind == RingSlotKind.Command && slot.Action.Kind == original.Template.Action.Kind
                && slot.Action.ApplicationPath == original.Template.Action.ApplicationPath && string.IsNullOrEmpty(slot.Action.Arguments))))
            return new(original.Id);
        var portableAction = PortableActions.Values.FirstOrDefault(definition =>
            !IsNativeOfficeId(definition.Id) && Matches(slot, definition.Template));
        // Recreate commands with their catalog titles and without references to local definitions.
        if (portableAction is not null) return new(portableAction.Id);

        if (slot.Kind != RingSlotKind.Command || slot.Action.Kind != ActionKind.Disabled || privateAction)
            omitted++;
        return new(Empty);
    }

    private static List<RingSlot> ReadSlots(List<LayoutSlot?> slots, int depth, ref int omitted)
    {
        ValidateSlotCount(slots.Count, depth);

        var result = new List<RingSlot>(slots.Count);
        foreach (var item in slots)
        {
            if (item?.Action is null || (item.Action != Folder && item.Children is not null))
                throw new InvalidDataException("The Circle layout contains an invalid position.");

            RingSlot slot;
            if (item.Action == Folder)
            {
                slot = CircleCatalog.Actions.Single(action => action.Id == "circle.folder").Create();
                slot.Children = ReadSlots(item.Children ?? [], depth + 1, ref omitted);
                if (PortableLabel(item.Label) is { } label) slot.Name = label;
            }
            else if (PortableActions.TryGetValue(item.Action, out var action))
            {
                slot = action.Create();
            }
            else
            {
                if (item.Action != Empty) omitted++;
                result.Add(EmptySlot(result.Count));
                continue;
            }

            result.Add(slot);
        }
        return result;
    }

    private static void ValidateSlotCount(int count, int depth)
    {
        if (depth > RingNavigation.MaximumFolderDepth || (depth == 0 && count != MainSlotCount)
            || (depth > 0 && count > RingNavigation.MaximumFolderItems))
            throw new InvalidDataException("A Circle needs eight main positions and supports two folder levels with up to nine items each.");
    }

    private static bool Matches(RingSlot slot, RingSlot template) => slot.Kind == template.Kind && slot.Kind switch
    {
        RingSlotKind.Command => MatchesShortcut(slot.Action, template.Action),
        RingSlotKind.Adjustment => MatchesShortcut(slot.IncreaseAction, template.IncreaseAction)
            && MatchesShortcut(slot.DecreaseAction, template.DecreaseAction),
        _ => false
    };

    private static bool MatchesShortcut(InputAction action, InputAction template) =>
        action.Kind == ActionKind.Shortcut && template.Kind == ActionKind.Shortcut
        && action.KeyCode == template.KeyCode && action.Modifiers == template.Modifiers;

    private static bool IsNativeOfficeId(string id) => id is "word.comment" or "word.copyFormat" or "word.pasteFormat" or "excel.pasteValues";

    // Legacy Word profiles store Add comment as a shortcut. Explicitly edited bindings keep their own behavior.
    public static string? NativeOfficeCommand(RingSlot slot) =>
        slot.Sequence is null && slot.DefinitionId is { } id && IsNativeOfficeId(id)
        && Matches(slot, PortableActions[id].Template) ? id : null;

    public static string GetActionTitle(string command) => PortableActions[command].Title;

    private static string? PortableLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label) || label.Length > 48
            || label.Any(character => char.IsControl(character) || char.GetUnicodeCategory(character) == System.Globalization.UnicodeCategory.Format
                || character is '/' or '\\' or ':' or '@'))
            return null;
        return label.Trim();
    }

    private static IEnumerable<CircleActionDefinition> TemplateActions()
    {
        yield return Shortcut("browser.newTab", "New tab", "\uE710", 0x54);
        yield return Shortcut("browser.reopenTab", "Reopen closed tab", "\uE7A7", 0x54, KeyModifiers.Control | KeyModifiers.Shift);
        yield return Shortcut("browser.closeTab", "Close tab", "\uE711", 0x57);
        yield return Shortcut("browser.nextTab", "Next tab", "\uE72A", 0x09);
        yield return Shortcut("browser.address", "Address bar", "\uE721", 0x4C);
        yield return Shortcut("browser.reload", "Reload page", "\uE72C", 0x52);
        const KeyModifiers ctrlShift = KeyModifiers.Control | KeyModifiers.Shift;
        const KeyModifiers ctrlAlt = KeyModifiers.Control | KeyModifiers.Alt;
        const KeyModifiers altShift = KeyModifiers.Alt | KeyModifiers.Shift;
        yield return Shortcut("ai.dictation", "Dictation", "\uE720", 0x44, ctrlShift);
        yield return Shortcut("ai.windowsDictation", "Windows voice typing", "\uE720", 0x48, KeyModifiers.Windows);
        yield return Shortcut("ai.newChat", "New chat", "\uE710", 0x4E);
        yield return Shortcut("codex.browserTab", "New browser tab", "\uE8A7", 0x54);
        yield return Shortcut("kimi.newChat", "New chat", "\uE710", 0x4B);
        yield return Shortcut("zcode.newTask", "New task", "\uE710", 0x4E);
        yield return Shortcut("zcode.commandCenter", "Command center", "\uE945", 0x4B);
        yield return Shortcut("zcode.terminal", "Toggle terminal", "\uE756", 0x4A);
        yield return Shortcut("zcode.models", "Select model", "\uE8FD", 0x4D);
        yield return Shortcut("zcode.workspace", "Open workspace", "\uE8B7", 0x4F);
        yield return new("grok.open", "System Actions", "Open", "Open Grok", "\uE774",
            new() { Action = new() { Kind = ActionKind.OpenResource, ApplicationPath = "https://grok.com/" } });
        yield return Shortcut("browser.bookmarks", "Bookmark manager", "\uE734", 0x4F, ctrlShift);
        yield return Shortcut("chrome.searchTabs", "Search tabs", "\uE721", 0x41, ctrlShift);
        yield return Shortcut("chrome.taskManager", "Chrome task manager", "\uE9D9", 0x1B, KeyModifiers.Shift);
        yield return Shortcut("edge.readingMode", "Immersive Reader", "\uE8F1", 0x78, KeyModifiers.None);
        yield return Shortcut("firefox.screenshot", "Take screenshot", "\uE722", 0x53, ctrlShift);
        yield return Shortcut("opera.snapshot", "Snapshot", "\uE722", 0x35, ctrlShift);
        yield return new("brave.shields", "System Actions", "Brave", "Show Shields report", "\uEA18",
            new() { Action = new() { Kind = ActionKind.OpenBrowserSite, ApplicationPath = BrowserCircles.BraveShields } });
        yield return Shortcut("teams.mic", "Mute / unmute microphone", "\uE720", 0x4D, ctrlShift) with { Category = "Teams meeting" };
        yield return Shortcut("teams.hand", "Raise / lower hand", "\uEAD6", 0x4B, ctrlShift) with { Category = "Teams meeting" };
        yield return Shortcut("teams.camera", "Turn camera on / off", "\uE714", 0x4F, ctrlShift) with { Category = "Teams meeting" };
        yield return Shortcut("teams.share", "Choose what to share", "\uE72D", 0x45, ctrlShift) with { Category = "Teams meeting" };
        yield return Shortcut("firefox.library", "Bookmarks library", "\uE8F1", 0x4F, ctrlShift);
        yield return Shortcut("firefox.sidebar", "Bookmarks sidebar", "\uE700", 0x42);
        yield return Shortcut("firefox.history", "History library", "\uE81C", 0x48, ctrlShift);
        yield return Shortcut("firefox.private", "New private window", "\uE72E", 0x50, ctrlShift);
        yield return Shortcut("edge.favorites", "Favorites", "\uE734", 0x4F, ctrlShift);
        yield return Shortcut("edge.duplicate", "Duplicate tab", "\uE8C8", 0x4B, ctrlShift);
        yield return Shortcut("edge.readAloud", "Read aloud", "\uE767", 0x55, ctrlShift);
        yield return Shortcut("opera.bookmarks", "Bookmarks", "\uE734", 0x42, ctrlShift);
        yield return new("opera.shortcuts", "System Actions", "Opera", "Configure Opera shortcuts", "\uE765",
            new() { Action = new() { Kind = ActionKind.OpenBrowserSite, ApplicationPath = BrowserCircles.OperaShortcuts } });
        yield return new("gx.control", "System Actions", "Opera GX", "GX Control (RAM / CPU)", "\uE9D9",
            new() { Action = new() { Kind = ActionKind.OpenBrowserSite, ApplicationPath = BrowserCircles.GXControl } });
        yield return Shortcut("opera.settings", "Opera settings", "\uE713", 0x50, KeyModifiers.Alt);
        yield return Shortcut("opera.extensions", "Extensions", "\uE74C", 0x45, ctrlShift);
        yield return Shortcut("opera.messengers", "Toggle last used messenger", "\uE8F2", 0x4D, ctrlShift);
        yield return Shortcut("browser.private", "New private window", "\uE72E", 0x4E, ctrlShift);
        yield return Shortcut("chrome.bookmark", "Bookmark page", "\uE734", 0x44);
        yield return Shortcut("chrome.history", "History", "\uE81C", 0x48);
        yield return Shortcut("chrome.downloads", "Downloads", "\uE896", 0x4A);
        yield return Shortcut("word.track", "Track changes", "\uE70F", 0x45, ctrlShift);
        yield return Shortcut("word.copyFormat", "Copy formatting", "\uE8C8", 0x43, ctrlAlt);
        yield return Shortcut("word.pasteFormat", "Paste formatting", "\uE77F", 0x56, ctrlAlt);
        yield return Shortcut("word.spelling", "Spelling and grammar", "\uE8C3", 0x76, KeyModifiers.None);
        yield return Shortcut("word.start", "Document start", "\uE74A", 0x24);
        yield return Shortcut("word.end", "Document end", "\uE74B", 0x23);
        yield return Shortcut("excel.pasteValues", "Paste values only", "\uE77F", 0x56, ctrlShift);
        yield return Shortcut("excel.pasteSpecial", "Paste Special", "\uE77F", 0x56, ctrlAlt);
        yield return Shortcut("excel.editCell", "Edit cell", "\uE70F", 0x71, KeyModifiers.None);
        yield return Shortcut("excel.fillDown", "Fill down", "\uE74B", 0x44);
        yield return Shortcut("excel.fillRight", "Fill right", "\uE72A", 0x52);
        yield return Shortcut("excel.goTo", "Go to cell", "\uE721", 0x74, KeyModifiers.None);
        yield return Shortcut("slack.switch", "Jump to conversation", "\uE8F1", 0x4B);
        yield return Shortcut("slack.search", "Search Slack", "\uE721", 0x47);
        yield return Shortcut("slack.channelSearch", "Find in conversation", "\uE721", 0x46);
        yield return Shortcut("slack.compose", "Compose message", "\uE70F", 0x4E);
        yield return Shortcut("slack.threads", "Threads", "\uE8F2", 0x54, ctrlShift);
        yield return Shortcut("slack.activity", "Activity", "\uEA8F", 0x4D, ctrlShift);
        yield return Shortcut("slack.previousUnread", "Previous unread", "\uE74A", 0x26, altShift);
        yield return Shortcut("slack.nextUnread", "Next unread", "\uE74B", 0x28, altShift);
        yield return Shortcut("code.palette", "Command Palette", "\uE945", 0x70, KeyModifiers.None);
        yield return Shortcut("code.openFile", "Quick Open", "\uE838", 0x50);
        yield return Shortcut("code.findFiles", "Find in files", "\uE721", 0x46, ctrlShift);
        yield return Shortcut("code.definition", "Go to definition", "\uE8AD", 0x7B, KeyModifiers.None);
        yield return Shortcut("code.references", "Find references", "\uE71B", 0x7B, KeyModifiers.Shift);
        yield return Shortcut("code.rename", "Rename symbol", "\uE70F", 0x71, KeyModifiers.None);
        yield return Shortcut("code.sidebar", "Toggle sidebar", "\uE700", 0x42);
        yield return Shortcut("code.explorer", "Explorer", "\uE8B7", 0x45, ctrlShift);
        yield return Shortcut("notion.search", "Search workspace", "\uE721", 0x50);
        yield return Shortcut("notion.find", "Find in page", "\uE721", 0x46);
        yield return Shortcut("notion.copyLink", "Copy page link", "\uE71B", 0x4C);
        yield return Shortcut("notion.newPage", "New page", "\uE710", 0x4E);
        yield return Shortcut("notion.newWindow", "New window", "\uE8A7", 0x4E, ctrlShift);
        yield return Shortcut("notion.theme", "Toggle theme", "\uE793", 0x4C, ctrlShift);
        yield return Shortcut("notion.bold", "Bold", "\uE8DD", 0x42);
        yield return Shortcut("notion.italic", "Italic", "\uE8DB", 0x49);
        yield return Shortcut("word.replace", "Replace", "\uE8AB", 0x48);
        yield return Shortcut("word.comment", "Add comment", "\uE90A", 0x4D, KeyModifiers.Control | KeyModifiers.Alt);
        yield return Shortcut("word.link", "Insert link", "\uE71B", 0x4B);
        yield return Shortcut("excel.filter", "Toggle filters", "\uE71C", 0x4C, KeyModifiers.Control | KeyModifiers.Shift);
        yield return Shortcut("excel.autoSum", "AutoSum", "\uE8EF", 0xBB, KeyModifiers.Alt);
        yield return Shortcut("excel.format", "Format cells", "\uE943", 0x31);
        yield return Shortcut("excel.date", "Insert today's date", "\uE787", 0xBA);
    }

    private static CircleActionDefinition Shortcut(string id, string name, string icon, int key,
        KeyModifiers modifiers = KeyModifiers.Control) =>
        new(id, "System Actions", "Keyboard", name, icon,
            new() { Action = new() { Kind = ActionKind.Shortcut, KeyCode = key, Modifiers = modifiers } });

    private sealed record LayoutFile(int Version, List<LayoutSlot?> Slots);
    private sealed record LayoutSlot(string? Action, string? Label = null, List<LayoutSlot?>? Children = null);
}
