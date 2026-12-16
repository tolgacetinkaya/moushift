using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Clickloom.Core;
using Clickloom.Windows;

namespace Clickloom.App;

public partial class MainWindow
{
    internal sealed record CirclePreset(CircleTemplate Kind, string Title, string? Executable = null)
    {
        public bool Matches(string? path) => Executable is not null &&
            (BrowserCircles.Identify(path) is { } browser ? Kind == browser :
                string.Equals(Path.GetFileName(path), Executable, StringComparison.OrdinalIgnoreCase));

        public bool CanApplyTo(string? path) => Kind == CircleTemplate.Grok
            ? BrowserCircles.Identify(path) is not null
            : Executable is null || Matches(path);

        public bool RequiresApplication => Executable is not null || Kind == CircleTemplate.Grok;
    }
    private static readonly CirclePreset[] BuiltInPresets =
    [
        new(CircleTemplate.Word, "Microsoft Word", "WINWORD.EXE"),
        new(CircleTemplate.WordReview, "Word – Review", "WINWORD.EXE"),
        new(CircleTemplate.Excel, "Microsoft Excel", "EXCEL.EXE"),
        new(CircleTemplate.ExcelData, "Excel – Data editing", "EXCEL.EXE"),
        new(CircleTemplate.Teams, "Microsoft Teams – Meeting", "ms-teams.exe"),
        new(CircleTemplate.Slack, "Slack", "slack.exe"),
        new(CircleTemplate.VSCode, "Visual Studio Code", "Code.exe"),
        new(CircleTemplate.Notion, "Notion", "Notion.exe"),
        new(CircleTemplate.Chrome, "Google Chrome", "chrome.exe"),
        new(CircleTemplate.Edge, "Microsoft Edge", "msedge.exe"),
        new(CircleTemplate.Firefox, "Mozilla Firefox", "firefox.exe"),
        new(CircleTemplate.Brave, "Brave", "brave.exe"),
        new(CircleTemplate.Opera, "Opera", "opera.exe"),
        new(CircleTemplate.OperaGX, "Opera GX", "opera.exe"),
        new(CircleTemplate.Codex, "Codex", "Codex.exe"),
        new(CircleTemplate.Claude, "Claude", "Claude.exe"),
        new(CircleTemplate.Grok, "Grok (web)"),
        new(CircleTemplate.Kimi, "Kimi", "Kimi.exe"),
        new(CircleTemplate.ZCode, "ZCode", "ZCode.exe"),
        new(CircleTemplate.Browser, "Browser"),
        new(CircleTemplate.Media, "Media"),
        new(CircleTemplate.WindowManagement, "Window management")
    ];
    internal static IEnumerable<CirclePreset> PresetsForApplication(string? executablePath) =>
        BuiltInPresets.Where(p => p.Matches(executablePath));

    private sealed record LibraryMouse(string Key, string Name);
    private sealed record LibraryEntry(string Group, string Title, string Subtitle, List<RingSlot> Slots,
        string? AppPath = null, string? MouseKey = null, Guid? ProfileId = null, Guid? TemplateId = null, CirclePreset? Preset = null);

    private LibraryMouse[] _libraryMice = [];
    private string? _libraryAppPath;
    private Task<ApplicationCatalogResult>? _libraryAppSearch;
    private bool _libraryScopeChosen;
    private LibraryEntry? LibrarySelection => LibraryList.SelectedItem as LibraryEntry;
    private void CirclesNav_Click(object sender, RoutedEventArgs e) => ShowPage("circles");

    private LibraryMouse[] LibraryMice() => _deviceCards.Where(c => c.DeviceKey is not null)
        .Select(c => new LibraryMouse(c.DeviceKey!, c.Name))
        .Concat(_settings.Profiles.Where(p => p.DeviceKey is not null)
            .Select(p => new LibraryMouse(p.DeviceKey!, MouseDisplayName(p.DeviceKey!, p.DeviceName ?? "Saved mouse"))))
        .DistinctBy(m => m.Key).OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();

    private void RefreshLibraryInventory()
    {
        var selected = LibrarySelection;
        var targets = LibraryTargets.Children.OfType<CheckBox>().Where(c => c.IsChecked == true)
            .Select(c => ((LibraryMouse)c.Tag).Key).ToHashSet();
        var scope = _libraryAppPath;
        bool chosen = _libraryScopeChosen;
        RefreshCircleLibrary();
        if (selected is null || selected.MouseKey is not null || LibrarySelection is not { } current
            || current.TemplateId != selected.TemplateId || current.Preset != selected.Preset) return;
        if (chosen) { _libraryScopeChosen = true; _libraryAppPath = scope; }
        foreach (var check in LibraryTargets.Children.OfType<CheckBox>())
            check.IsChecked = targets.Contains(((LibraryMouse)check.Tag).Key);
        UpdateLibraryApplyState();
    }

    private void RefreshCircleLibrary()
    {
        var previous = LibrarySelection;
        _libraryMice = LibraryMice();
        var rows = new List<LibraryEntry>();
        foreach (var mouse in _libraryMice)
        {
            var profiles = _settings.Profiles.Where(p => p.DeviceKey == mouse.Key)
                .OrderBy(p => p.ApplicationPath is not null).ThenBy(p => p.Name).ToArray();
            if (profiles.All(p => p.ApplicationPath is not null))
                rows.Add(new("Mouse Circles", mouse.Name, "All applications", DefaultLibrarySlots(), MouseKey: mouse.Key));
            foreach (var p in profiles)
                rows.Add(new("Mouse Circles", mouse.Name, p.ApplicationPath is null ? "All applications" : p.Name,
                    p.RingSlots, p.ApplicationPath, mouse.Key, p.Id));
        }
        rows.AddRange(_settings.CircleTemplates.OrderBy(t => t.Name).Select(t => new LibraryEntry(
            "My templates", t.Name, AppLabel(t.ApplicationPath), t.RingSlots, t.ApplicationPath, TemplateId: t.Id)));
        foreach (var preset in BuiltInPresets)
            rows.Add(new("Built-in templates", preset.Title, "Ready to use", CircleLayoutTransfer.CreateTemplate(preset.Kind), Preset: preset));
        var view = new ListCollectionView(rows);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(LibraryEntry.Group)));
        LibraryList.ItemsSource = view;
        LibraryList.SelectedItem = rows.FirstOrDefault(r => previous != null && r.MouseKey == previous.MouseKey
            && r.ProfileId == previous.ProfileId && r.TemplateId == previous.TemplateId && r.Preset == previous.Preset) ?? rows[0];
    }

    private List<RingSlot> DefaultLibrarySlots() => _settings.Profiles.First(p => p.DeviceKey is null && p.ApplicationPath is null).RingSlots;
    private static string AppLabel(string? path) => path is null ? "All applications" : Path.GetFileName(path);

    private async void LibrarySelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (LibrarySelection is not { } row) return;
        LibraryTitle.Text = row.MouseKey is null ? row.Title : row.Subtitle;
        LibrarySubtitle.Text = row.MouseKey is null ? row.Group : row.Title;
        LibraryPreview.SetSlots(row.Slots, ThemeManager.CirclePaletteFor(row.MouseKey));
        bool device = row.MouseKey is not null;
        LibraryEdit.Visibility = row.Preset is null ? Visibility.Visible : Visibility.Collapsed;
        LibraryEdit.Content = device ? "Edit this mouse’s Circle" : "Edit template";
        LibrarySave.Visibility = device ? Visibility.Visible : Visibility.Collapsed;
        LibraryApplyPanel.Visibility = device ? Visibility.Collapsed : Visibility.Visible;
        LibraryUsageTitle.Visibility = LibraryUsage.Visibility = row.Preset is not null ? Visibility.Collapsed : Visibility.Visible;
        LibraryUsageTitle.Text = device ? "Circle settings" : "Used by";
        if (device)
        {
            var linked = _settings.Profiles.FirstOrDefault(p => p.Id == row.ProfileId)?.CircleTemplateId;
            var name = _settings.CircleTemplates.FirstOrDefault(t => t.Id == linked)?.Name;
            LibraryUsage.Text = row.Title + "\n" + AppLabel(row.AppPath) + "\n\n" +
                (name is null ? "Independent Circle" : $"Linked to {name}. Editing the layout here makes it independent.");
        }
        else if (row.TemplateId is Guid template)
        {
            var uses = _settings.Profiles.Where(p => p.CircleTemplateId == template)
                .Select(p => $"{_libraryMice.FirstOrDefault(m => m.Key == p.DeviceKey)?.Name ?? p.DeviceName} · {AppLabel(p.ApplicationPath)}");
            LibraryUsage.Text = string.Join("\n", uses.DefaultIfEmpty("No mice yet"));
        }
        _libraryScopeChosen = false;
        _libraryAppPath = row.AppPath;
        LibraryTargets.Children.Clear();
        if (device) return;
        foreach (var mouse in _libraryMice)
        {
            var check = new CheckBox { Tag = mouse, Content = mouse.Name, Margin = new Thickness(0, 4, 0, 6) };
            check.Checked += (_, _) => UpdateLibraryApplyState();
            check.Unchecked += (_, _) => UpdateLibraryApplyState();
            LibraryTargets.Children.Add(check);
        }
        UpdateLibraryApplyState();
        if (row.Preset?.Executable is null) return;
        var known = _settings.Profiles.Select(p => p.ApplicationPath)
            .Where(p => row.Preset.Matches(p) && File.Exists(p))
            .DistinctBy(BrowserCircles.OperaIdentity, StringComparer.OrdinalIgnoreCase).ToArray();
        if (known.Length == 1) { _libraryAppPath = known[0]; UpdateLibraryApplyState(); return; }
        if (_previewOnly || known.Length > 1) return;
        try
        {
            var apps = await (_libraryAppSearch ??= ApplicationCatalog.ScanAsync());
            if (!ReferenceEquals(LibrarySelection, row) || _libraryScopeChosen || _disposed) return;
            var matches = apps.Applications.Where(a => a.CanSelect && row.Preset.Matches(a.ExecutablePath))
                .DistinctBy(a => BrowserCircles.OperaIdentity(a.ExecutablePath), StringComparer.OrdinalIgnoreCase).ToArray();
            if (matches.Length == 1) { _libraryAppPath = matches[0].ExecutablePath; UpdateLibraryApplyState(); }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { _libraryAppSearch = null; }
    }

    private static string SlotSummary(IEnumerable<RingSlot> slots) => string.Join("  ·  ", slots.Select(s =>
        s.Kind == RingSlotKind.Folder ? $"{s.Name} ({s.Children.Count})" : CircleVisuals.Empty(s) ? "Empty" : s.Name));

    private void UpdateLibraryApplyState()
    {
        if (LibrarySelection is not { } row) return;
        bool missing = row.Preset?.CanApplyTo(_libraryAppPath) == false;
        LibraryScope.Text = missing && row.Preset?.Kind == CircleTemplate.Grok ? "Choose Chrome, Edge, Firefox, Brave, Opera or Opera GX for Grok (all tabs)" : missing ? $"Choose {row.Title} to continue" : AppLabel(_libraryAppPath);
        LibraryScope.ToolTip = missing ? row.Preset?.Executable : _libraryAppPath;
        LibraryAllApps.Visibility = row.Preset?.RequiresApplication != true && _libraryAppPath is not null ? Visibility.Visible : Visibility.Collapsed;
        int count = LibraryTargets.Children.OfType<CheckBox>().Count(c => c.IsChecked == true);
        LibraryTargetHint.Text = _libraryMice.Length == 0 ? "Connect a mouse to apply a template." : count == 0 ? "Select one or more mice." : "";
        LibraryApply.IsEnabled = !missing && count > 0;
    }

    private void SelectLibraryApp_Click(object sender, RoutedEventArgs e)
    {
        if (LibrarySelection is not { } row) return;
        LibraryColumns.Visibility = Visibility.Collapsed;
        LibraryPicker.Visibility = Visibility.Visible;
        LibraryPicker.Content = new ApplicationPicker(this, row.Title, [], false, (entry, _) =>
        {
            _libraryAppPath = entry.ExecutablePath; _libraryScopeChosen = true;
            CloseLibraryPicker(); UpdateLibraryApplyState();
        }, CloseLibraryPicker, selectTarget: true, initialSearch: row.Preset?.Executable ?? "");
    }

    private void CloseLibraryPicker()
    {
        (LibraryPicker.Content as ApplicationPicker)?.Dispose();
        LibraryPicker.Content = null; LibraryPicker.Visibility = Visibility.Collapsed;
        LibraryColumns.Visibility = Visibility.Visible;
    }

    private void LibraryAllApps_Click(object sender, RoutedEventArgs e)
    { _libraryScopeChosen = true; _libraryAppPath = null; UpdateLibraryApplyState(); }

    private MappingProfile LibraryDeviceProfile(AppSettings draft, LibraryEntry row)
    {
        if (row.ProfileId is Guid id) return draft.Profiles.Single(p => p.Id == id);
        var existing = draft.Profiles.FirstOrDefault(p => p.DeviceKey == row.MouseKey && p.ApplicationPath is null);
        if (existing != null) return existing;
        var profile = ProfileResolver.CreateDeviceDefault(row.MouseKey!, row.Title, DefaultLibrarySlots());
        draft.Profiles.Add(profile);
        return profile;
    }

    private void EditLibrary_Click(object sender, RoutedEventArgs e)
    {
        if (LibrarySelection is not { } row) return;
        if (row.TemplateId is Guid template) { EditLibraryTemplate(template); return; }
        if (row.MouseKey is null) return;
        if (row.ProfileId is Guid existing) { EditLibraryCircle(existing); return; }
        var draft = _settings.DeepClone();
        var profile = LibraryDeviceProfile(draft, row);
        if (CommitSettings(draft, "Mouse Circle ready.")) EditLibraryCircle(profile.Id);
    }

    private void SaveLibraryTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (LibrarySelection is not { MouseKey: not null } row) return;
        var prompt = new ProfileNameWindow(row.Title + " · " + row.Subtitle, "template") { Owner = this, Title = "Save as template" };
        if (prompt.ShowDialog() == true) SaveLibraryTemplate(row, prompt.ProfileName);
    }

    private void SaveLibraryTemplate(LibraryEntry row, string name)
    {
        try
        {
            var draft = _settings.DeepClone();
            var profile = LibraryDeviceProfile(draft, row);
            var saved = CircleLibrary.SaveTemplate(draft, name, profile.Id);
            if (!_settings.Profiles.Any(p => p.Id == profile.Id)) draft.Profiles.Remove(profile);
            if (!CommitSettings(draft, "Circle template saved.")) return;
            RefreshCircleLibrary();
            LibraryList.SelectedItem = LibraryList.Items.OfType<LibraryEntry>().Single(r => r.TemplateId == saved.Id);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException) { ShowCircleLayoutError("Could not save template", error.Message); }
    }

    private void ApplyLibrary_Click(object sender, RoutedEventArgs e)
    {
        if (LibrarySelection is not { } row || !LibraryApply.IsEnabled) return;
        var targets = LibraryTargets.Children.OfType<CheckBox>().Where(c => c.IsChecked == true)
            .Select(c => (LibraryMouse)c.Tag).ToArray();
        var path = _libraryAppPath;
        var details = targets.Select(m =>
        {
            var old = _settings.Profiles.FirstOrDefault(p => p.DeviceKey == m.Key && ProfileResolver.SameApplication(p.ApplicationPath, path));
            return old is null ? $"{m.Name} · Create Circle" : $"{m.Name} · Replace layout\n{SlotSummary(old.RingSlots)}";
        });
        var scope = path ?? "All applications";
        var message = $"{scope}\n\n{string.Join("\n\n", details)}\n\nNew layout\n{SlotSummary(row.Slots)}\n\nThe mouse buttons keep their current assignments.";
        var prompt = new ConfirmActionWindow("Apply Circle", $"Use {row.Title} on {targets.Length} selected {(targets.Length == 1 ? "mouse" : "mice")}?", message, "Apply") { Owner = this };
        var before = _settings;
        if (prompt.ShowDialog() != true) return;
        if (!ReferenceEquals(_settings, before)) { StatusText.Text = "Settings changed. Review the selected Circles again."; return; }
        ApplyLibraryTemplate(row, targets, path);
    }

    private void ApplyLibraryTemplate(LibraryEntry row, LibraryMouse[] targets, string? path)
    {
        if (row.Preset?.CanApplyTo(path) == false)
        {
            StatusText.Text = $"Choose the matching application for {row.Title}.";
            return;
        }
        try
        {
            var draft = _settings.DeepClone();
            CircleLibrary.Apply(draft, row.Slots, row.TemplateId, targets.Select(m => (m.Key, m.Name)).ToArray(), path);
            if (CommitSettings(draft, $"{row.Title} applied to {targets.Length} selected mice.")) RefreshCircleLibrary();
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException) { ShowCircleLayoutError("Could not apply template", error.Message); }
    }
}
