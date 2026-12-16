using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Clickloom.Core;

namespace Clickloom.App;

public sealed partial class RingEditorWindow : Window
{
    private const string DragFormat = "Clickloom.CirclePlacement";
    private readonly Dictionary<Guid, CircleDocument> _documents = [];
    private readonly Dictionary<Guid, CirclePreferences> _originalPreferences = [];
    private readonly AppSettings _draft;
    private readonly string _initialSettings;
    private readonly string? _deviceKey;
    private readonly Clickloom.Windows.MouseRemappingService? _service;
    private Guid _profileId;
    internal Guid? EditingTemplateId { get; }
    internal bool TemplateLayoutChanged => EditingTemplateId.HasValue && Document.IsChanged;
    private readonly Canvas _canvas = new() { Width = 620, Height = 570, Background = Brushes.Transparent };
    private readonly StackPanel _catalog = new();
    private Brush _glass;
    private System.Windows.Media.Effects.Effect? _glassInkShadow;
    private CircleColors Palette => ThemeManager.CirclePaletteFor(_deviceKey);
    private readonly Button _showColors = new() { Content = "Circle colors", Margin = new(4, 0, 0, 0) };
    private readonly CircleAppearancePanel? _colorsPanel;
    private readonly TextBox _search = new();
    private readonly Dictionary<string, Button> _providerButtons = [];
    private readonly TextBlock _searchHint = new() { Text = "Search actions…", Margin = new(12, 0, 0, 0), IsHitTestVisible = false };
    private readonly ComboBox _profiles = new() { MinWidth = 170, MaxWidth = 260, DisplayMemberPath = "Name", SelectedValuePath = "Id" };
    private readonly ComboBox _manual = new() { MinWidth = 150, MaxWidth = 220, DisplayMemberPath = "Name", SelectedValuePath = "Id" };
    private readonly CheckBox _adapt = new() { Content = "Switch with active app" }, _inherit = new() { Content = "Use this mouse's usual Circle button" };
    private readonly ContentControl _applicationPickerHost = new() { Visibility = Visibility.Collapsed, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
    private readonly TextBlock _scopeHint = new() { FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new(0, 8, 0, 0) };
    private readonly TextBlock _contextTitle = new() { FontSize = 13, Margin = new(0, 0, 0, 6) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12 };
    private readonly TextBlock _breadcrumb = new() { FontSize = 16, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _selection = new() { FontSize = 15, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 };
    private readonly Button _undo = new() { Content = IconLabel(CircleVisuals.UndoIcon, "Undo"), ToolTip = "Undo last Circle edit (Ctrl+Z)" };
    private readonly Button _redo = new() { Content = IconLabel(CircleVisuals.RedoIcon, "Redo"), ToolTip = "Redo last Circle edit (Ctrl+Y)" };
    private readonly Button _edit = new() { Content = "Edit" }, _remove = new() { Content = "Remove" }, _open = new() { Content = "Open folder" };
    private readonly Button _addShortcut = new() { Content = "+ Add shortcut", Margin = new(12, 0, 0, 0) };
    private readonly List<int> _folder = [];
    private int[]? _selected;
    private bool _loading, _discarded;
    private RingWindow? _preview;
    private readonly System.Windows.Threading.DispatcherTimer _hoverTimer = new() { Interval = TimeSpan.FromMilliseconds(650) };
    private int[]? _hoverFolder;
    private string _provider = "System Actions";
    private CircleDocument Document => _documents[_profileId];
    private int[]? SelectedPath => _selected ?? (_folder.Count > 0 ? _folder.ToArray() : null);
    public List<RingSlot> Slots => Document.Slots;
    internal Guid EditingProfileId => _profileId;
    private MappingProfile Profile => _draft.Profiles.Single(p => p.Id == _profileId);
    private MappingProfile General => _draft.Profiles.First(p => p.DeviceKey == _deviceKey && p.ApplicationPath is null);
    private IEnumerable<MappingProfile> DeviceProfiles => EditingTemplateId.HasValue ? [] : _draft.Profiles.Where(p => p.DeviceKey == _deviceKey);
    private static Brush B(string key) => ThemeManager.Brush(key);
    private static TextBlock Text(string value, double size = 13, string color = "Ink") => new() { Text = value, FontSize = size, Foreground = B(color) };

    private static StackPanel IconLabel(string icon, string label)
    {
        var mark = CircleVisuals.IconVisual(icon, 14, B("Ink"));
        mark.Margin = new(0, 0, 7, 0);
        mark.VerticalAlignment = VerticalAlignment.Center;
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { mark, new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center } }
        };
    }

    public RingEditorWindow(IEnumerable<RingSlot> slots, Clickloom.Windows.MouseRemappingService? captureService = null, string? profileName = null, int depth = 0)
        : this(SingleProfile(slots, profileName), Guid.Empty, captureService, profileName) { }
    private static AppSettings SingleProfile(IEnumerable<RingSlot> slots, string? name)
    { var s = AppSettings.CreateDefault(); s.Profiles[0].Name = name ?? "General"; s.Profiles[0].RingSlots = slots.Select(x => x.DeepClone()).ToList(); return s; }

    public RingEditorWindow(AppSettings settings, Guid profileId, Clickloom.Windows.MouseRemappingService? service, string? deviceName,
        bool fromLibrary = false, Guid? templateId = null)
    {
        _draft = settings.DeepClone(); _initialSettings = System.Text.Json.JsonSerializer.Serialize(_draft);
        EditingTemplateId = templateId;
        _profileId = templateId ?? (profileId == Guid.Empty ? _draft.Profiles[0].Id : profileId);
        _deviceKey = templateId.HasValue ? null : Profile.DeviceKey;
        _service = service;
        var template = templateId.HasValue ? _draft.CircleTemplates.Single(t => t.Id == templateId.Value) : null;
        if (template is not null) _documents[_profileId] = new(template.RingSlots);
        _glass = CircleVisuals.Glass(Palette);
        _glassInkShadow = CircleVisuals.GlassInkShadow(Palette);
        foreach (var profile in DeviceProfiles)
        {
            _documents[profile.Id] = new(profile.RingSlots);
            _originalPreferences[profile.Id] = new(profile.CircleAutoSwitch, profile.ManualCircleProfileId, profile.InheritCircleTrigger);
        }
        string caption = template?.Name ?? deviceName ?? Profile.DeviceName ?? "Click Circle";
        Title = "Click Circle · " + caption;
        Width = 1220; Height = 880; MinWidth = 1080; MinHeight = 720;
        Background = B("Bg"); Foreground = B("Ink"); FontFamily = CircleVisuals.TextFont; FontSize = 13;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var root = new Grid();
        TextElement.SetFontFamily(root, CircleVisuals.TextFont);
        foreach (var height in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) root.RowDefinitions.Add(new() { Height = height });
        var header = new DockPanel { Margin = new(28, 22, 28, 20) };
        var history = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(_undo, "Undo Circle edit");
        System.Windows.Automation.AutomationProperties.SetName(_redo, "Redo Circle edit");
        _undo.Click += (_, _) => History(false); _redo.Click += (_, _) => History(true); _undo.Margin = new(0, 0, 6, 0);
        history.Children.Add(_undo); history.Children.Add(_redo);
        if (_deviceKey is not null) history.Children.Add(CreateAddProfileButton());
        DockPanel.SetDock(history, Dock.Right); header.Children.Add(history);
        string backLabel = fromLibrary ? "Back to Circles" : "Back to buttons";
        var backToButtons = new Button { Content = IconLabel(CircleVisuals.BackIcon, backLabel), Margin = new(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(backToButtons, backLabel);
        backToButtons.Click += (_, _) => { if (_hostedClose is not null) _hostedClose(); else Close(); };
        DockPanel.SetDock(backToButtons, Dock.Left); header.Children.Add(backToButtons);
        var heading = new StackPanel(); var title = Text(template is null ? "Click Circle" : "Edit template", 34); title.FontWeight = FontWeights.SemiBold; heading.Children.Add(title);
        var subtitle = Text(caption, 13, "Muted"); subtitle.Margin = new(0, 5, 0, 0); heading.Children.Add(subtitle); header.Children.Add(heading); root.Children.Add(header);
        var contextLabel = new StackPanel(); _contextTitle.Text = "Circle for"; _contextTitle.Foreground = B("Muted"); contextLabel.Children.Add(_contextTitle);
        var tabs = new WrapPanel(); tabs.Children.Add(_profiles);
        contextLabel.Children.Add(tabs);
        _adapt.Margin = new(12, 4, 12, 4); _adapt.VerticalAlignment = VerticalAlignment.Center;
        tabs.Children.Add(_adapt); tabs.Children.Add(_manual);
        _scopeHint.Foreground = B("Muted"); contextLabel.Children.Add(_scopeHint);
        var contextSurface = new Border { Child = contextLabel, Style = (Style)FindResource("Surface"), Margin = new(0, 0, 0, 10), Padding = new(19, 10, 19, 10) };
        _profiles.SelectionChanged += (_, _) => { if (_loading || _profiles.SelectedValue is not Guid id) return; _profileId = id; ResetNavigation(); Refresh(); RefreshCatalog(); UpdateScopeHint(); };
        _adapt.Checked += (_, _) => ChangeAdapt(); _adapt.Unchecked += (_, _) => ChangeAdapt();
        _manual.ToolTip = "Circle used for every app while automatic switching is off";
        _manual.SelectionChanged += (_, _) => { if (!_loading && _manual.SelectedValue is Guid id) { General.ManualCircleProfileId = id; UpdateScopeHint(); } };
        _inherit.Checked += (_, _) => { if (!_loading) Profile.InheritCircleTrigger = true; }; _inherit.Unchecked += (_, _) => { if (!_loading) Profile.InheritCircleTrigger = false; };

        var body = new Grid { Margin = new(16, 0, 16, 0) }; body.ColumnDefinitions.Add(new() { MinWidth = 340 }); body.ColumnDefinitions.Add(new() { Width = new(6) }); body.ColumnDefinitions.Add(_libraryColumn);
        body.RowDefinitions.Add(new() { Height = GridLength.Auto }); body.RowDefinitions.Add(new());
        if (!fromLibrary || _deviceKey is not null) body.Children.Add(contextSurface);
        var splitter = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Style = (Style)FindResource("WorkspaceSplitter"), ResizeDirection = GridResizeDirection.Columns, ResizeBehavior = GridResizeBehavior.PreviousAndNext, ToolTip = "Drag to resize action library" };
        Grid.SetColumn(splitter, 1); Grid.SetRowSpan(splitter, 2); splitter.DragCompleted += (_, e) => { if (!e.Canceled) _libraryResized?.Invoke(_libraryColumn.ActualWidth); }; body.Children.Add(splitter);
        var workspace = new Grid { Margin = new(8, 0, 8, 0) };
        workspace.RowDefinitions.Add(new() { Height = GridLength.Auto }); workspace.RowDefinitions.Add(new()); workspace.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var trail = new DockPanel { Margin = new(14, 12, 14, 0) }; var back = new Button { Content = "‹", ToolTip = "Back", Margin = new(0, 0, 10, 0) };
        _addShortcut.Click += (_, _) => AddShortcut(); DockPanel.SetDock(_addShortcut, Dock.Right); trail.Children.Add(_addShortcut);
        back.Click += (_, _) => { if (_folder.Count > 0) _folder.RemoveAt(_folder.Count - 1); _selected = null; Refresh(); }; trail.Children.Add(back); trail.Children.Add(_breadcrumb); workspace.Children.Add(trail);
        var view = new Viewbox { Child = _canvas, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, MaxWidth = 680, MaxHeight = 600, Margin = new(4) }; Grid.SetRow(view, 1); workspace.Children.Add(view);
        var inspector = new DockPanel { Margin = new(16, 4, 16, 16) };
        var operations = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _edit.Click += (_, _) => EditSelected(); _remove.Click += (_, _) => RemoveSelected(); _open.Click += (_, _) => EnterSelected();
        foreach (var button in new[] { _open, _edit, _remove }) { button.Margin = new(5, 0, 0, 0); operations.Children.Add(button); }
        DockPanel.SetDock(operations, Dock.Right); inspector.Children.Add(operations);
        var detail = new StackPanel(); detail.Children.Add(_selection); _inherit.Margin = new(0, 10, 0, 0); detail.Children.Add(_inherit); inspector.Children.Add(detail); Grid.SetRow(inspector, 2); workspace.Children.Add(inspector);
        var stage = new Border { Background = B("DashboardStage"), BorderBrush = B("DashboardEdge"), BorderThickness = new(1), CornerRadius = new(7), Child = workspace };
        Grid.SetRow(stage, 1); body.Children.Add(stage);
        var library = new DockPanel { Margin = new(24, 14, 24, 18) }; var libraryHead = new StackPanel();
        var hint = Text("Drag an action onto the Circle.", 12, "Muted"); hint.Margin = new(0, 8, 0, 16); libraryHead.Children.Add(hint);
        _search.ToolTip = "Search actions"; System.Windows.Automation.AutomationProperties.SetName(_search, "Search actions");
        _search.TextChanged += (_, _) => { _searchHint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; RefreshCatalog(); };
        var searchField = new Grid(); _searchHint.Foreground = B("Muted"); searchField.Children.Add(_search); searchField.Children.Add(_searchHint); libraryHead.Children.Add(searchField);
        var providers = new UniformGrid { Columns = 3, Margin = new(0, 12, 0, 14) };
        foreach (string provider in new[] { "System Actions", "Circle Actions", CustomCircleAction.Provider })
        { var button = new Button { Content = provider, FontSize = 11, Padding = new(3, 8, 3, 8), Margin = new(0, 0, 4, 0) }; _providerButtons[provider] = button; button.Click += (_, _) => { _provider = provider; RefreshCatalog(); }; providers.Children.Add(button); }
        libraryHead.Children.Add(providers); DockPanel.SetDock(libraryHead, Dock.Top); library.Children.Add(libraryHead);
        library.Children.Add(new ScrollViewer { Content = _catalog, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var libraryTab = new Button { Content = "Action library", Margin = new(0, 0, 4, 0) };
        _showColors.IsEnabled = _deviceKey is not null;
        if (template is not null) _showColors.Visibility = Visibility.Collapsed;
        var sideTabs = new UniformGrid { Columns = template is null ? 2 : 1, Margin = new(18, 16, 18, 0), Children = { libraryTab, _showColors } };
        var sideContent = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        DockPanel.SetDock(sideTabs, Dock.Top);
        var sidePanel = new DockPanel { Children = { sideTabs, sideContent } };
        var libraryBorder = new Border { Background = B("DashboardCard"), BorderBrush = B("DashboardEdge"), BorderThickness = new(1), CornerRadius = new(7), Child = sidePanel };
        Grid.SetColumn(libraryBorder, 2); Grid.SetRowSpan(libraryBorder, 2); body.Children.Add(libraryBorder); Grid.SetRow(body, 1); root.Children.Add(body);
        _colorsPanel = _deviceKey is null ? null : new CircleAppearancePanel(_deviceKey, () =>
        {
            _preview?.Close();
            _glass = CircleVisuals.Glass(Palette);
            _glassInkShadow = CircleVisuals.GlassInkShadow(Palette);
            Refresh();
        }, () => SelectedPath is { } path ? RingNavigation.Resolve(Slots, path) : null, SetSelectedOutline);
        void SelectTab(bool colors)
        {
            if (colors && _colorsPanel is not null) _colorsPanel.Refresh();
            sideContent.Content = colors && _colorsPanel is not null ? _colorsPanel : library;
            foreach (var (tab, selected) in new[] { (libraryTab, !colors), (_showColors, colors) })
            {
                tab.SetResourceReference(Control.BackgroundProperty, selected ? "Selection" : "ControlSurface");
                tab.SetResourceReference(Control.BorderBrushProperty, selected ? "Accent" : "ControlEdge");
                tab.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
                System.Windows.Automation.AutomationProperties.SetItemStatus(tab, selected ? "Selected" : "");
            }
        }
        libraryTab.Click += (_, _) => SelectTab(false);
        _showColors.Click += (_, _) => { if (_colorsPanel is not null && sideContent.Content != _colorsPanel) SelectTab(true); };
        SelectTab(false);
        var footer = new DockPanel { Margin = new(28, 16, 28, 20) }; var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var preview = new Button { Content = "Preview", Margin = new(8, 0, 8, 0) };
        preview.Click += (_, _) =>
        {
            _preview?.Close();
            var window = new RingWindow(Slots, true, deviceKey: _deviceKey);
            _preview = window;
            window.Closed += (_, _) => _preview = null;
            window.Show();
            window.PositionAtCursor();
        };
        buttons.Children.Add(preview);
        var save = new Button { Content = "Save changes", Style = (Style)FindResource("Primary") };
        save.Click += (_, _) =>
        {
            try
            {
                if (_hostedSave is not null) { _hostedSave(); return; }
                var candidate = _draft.DeepClone();
                ApplyTo(candidate);
                var errors = SettingsValidator.Validate(candidate);
                if (errors.Count > 0) SetStatus(string.Join(" ", errors), true);
                else DialogResult = true;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException)
            {
                SetStatus(error.Message, true);
            }
        };
        buttons.Children.Add(save);
        DockPanel.SetDock(buttons, Dock.Right); footer.Children.Add(buttons); _status.Foreground = B("Muted"); footer.Children.Add(_status); Grid.SetRow(footer, 2); root.Children.Add(footer);
        AttachDragLayer(root); Grid.SetRowSpan(_applicationPickerHost, 3); Panel.SetZIndex(_applicationPickerHost, 100); root.Children.Add(_applicationPickerHost); Content = new AdornerDecorator { Child = root };
        _hoverTimer.Tick += (_, _) => { _hoverTimer.Stop(); if (_hoverFolder is { } path) { _folder.Clear(); _folder.AddRange(path); _hoverFolder = null; _selected = null; Refresh(); } };
        root.PreviewKeyDown += (_, e) => { if (_applicationPickerHost.Visibility == Visibility.Visible || (Keyboard.Modifiers & ModifierKeys.Control) == 0 || Keyboard.FocusedElement is TextBox) return; if (e.Key is Key.Z or Key.Y) { History(e.Key == Key.Y); e.Handled = true; } };
        Closing += (_, e) => { if (DialogResult == true || _discarded || !HasChanges()) return; if (new ConfirmActionWindow("Discard changes", "Discard Circle changes?", "Your saved profiles have not been changed. Discard this editing session?", "Discard") { Owner = DialogOwner }.ShowDialog() != true) e.Cancel = true; };
        Closed += (_, _) => { HideApplicationPicker(); EndDragPresentation(); _preview?.Close(); };
        if (template is null) RefreshProfiles();
        Refresh(); RefreshCatalog();
    }
    private bool HasChanges() => _documents.Values.Any(d => d.IsChanged) || System.Text.Json.JsonSerializer.Serialize(_draft) != _initialSettings;
    public void ApplyTo(AppSettings target)
    {
        if (EditingTemplateId is Guid templateId)
        {
            if (Document.IsChanged) CircleLibrary.UpdateTemplate(target, templateId, Slots);
            return;
        }
        foreach (var profile in DeviceProfiles.ToArray())
        {
            var original = _originalPreferences.GetValueOrDefault(profile.Id);
            var existing = target.Profiles.FirstOrDefault(p => p.Id == profile.Id && p.DeviceKey == _deviceKey);
            if (existing is null)
            {
                if (original is not null) continue;
                existing = profile.DeepClone();
                target.Profiles.Add(existing);
            }
            var document = _documents[profile.Id];
            if (original is null || document.IsChanged)
            {
                existing.RingSlots = document.Slots.Select(s => s.DeepClone()).ToList();
                existing.CircleTemplateId = null;
            }
            if (original is null || original.AutoSwitch != profile.CircleAutoSwitch)
                existing.CircleAutoSwitch = profile.CircleAutoSwitch;
            if (original is null || original.ManualProfileId != profile.ManualCircleProfileId)
                existing.ManualCircleProfileId = profile.ManualCircleProfileId;
            if (original is null || original.InheritTrigger != profile.InheritCircleTrigger)
                existing.InheritCircleTrigger = profile.InheritCircleTrigger;
        }
        ApplyMyActions(target);
    }
    private Button CreateAddProfileButton()
    {
        var button = new Button { Content = "+ Add Profile", Margin = new(12, 0, 0, 0) };
        var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
        void Add(string label, string hint, Action select)
        {
            var item = new MenuItem { Header = label, ToolTip = hint };
            item.Click += (_, _) => select();
            menu.Items.Add(item);
        }
        Add("General Profile", "Edit the default Circle for this mouse", () => ShowProfileStarter(null, false));
        Add("Application Profile", "Create or edit a Circle for one application", ShowApplicationPicker);
        Add("Import Profile", "Import a .moushift-circle layout into the selected profile", ImportProfile);
        button.ContextMenu = menu;
        button.Click += (_, _) => menu.IsOpen = true;
        return button;
    }

    private void ImportProfile()
    {
        var layout = MainWindow.PickCircleLayout(DialogOwner);
        if (layout is null) return;
        string target = Profile.ApplicationPath is null ? "General Profile" : Profile.Name;
        string message = $"Replace the Circle in {target} for {General.DeviceName ?? "this mouse"}? Choose Save changes to keep the imported layout.";
        if (MainWindow.ImportOmissions(layout) is string note) message += "\n\n" + note;
        if (new ConfirmActionWindow("Import Profile", "Replace this Circle layout?", message, "Use layout")
            { Owner = DialogOwner }.ShowDialog() == true) StageImportedLayout(layout);
    }

    private void StageImportedLayout(PortableCircleLayout layout)
    {
        if (!ReplaceSlots(Document, layout.Slots, out var error)) { SetStatus(error, true); return; }
        ResetNavigation();
        Refresh();
        SetStatus("Layout imported. Choose Save changes to keep it.");
    }

    private static bool ReplaceSlots(CircleDocument document, IEnumerable<RingSlot> source, out string error) =>
        document.Change(slots =>
        {
            slots.Clear();
            slots.AddRange(source.Select(slot => slot.DeepClone()));
        }, out error);

    internal void ShowApplicationPicker() => ShowApplicationPicker(null);

    private void ShowApplicationPicker(bool? automatic)
    {
        if (_deviceKey is null) return;
        HideApplicationPicker();
        _preview?.Close();
        _applicationPickerHost.Content = new ApplicationPicker(DialogOwner, General.DeviceName ?? "This mouse",
            DeviceProfiles.Where(p => p.ApplicationPath is not null).Select(p => p.ApplicationPath!),
            automatic ?? General.CircleAutoSwitch ?? General.AutoSwitchApplications ?? _draft.AutoSwitchProfiles, SelectApplication, HideApplicationPicker);
        _applicationPickerHost.Visibility = Visibility.Visible;
    }
    private void HideApplicationPicker()
    { (_applicationPickerHost.Content as ApplicationPicker)?.Dispose(); _applicationPickerHost.Content = null; _applicationPickerHost.Visibility = Visibility.Collapsed; }
    private void SelectApplication(Clickloom.Windows.ApplicationEntry app, bool automatic)
    {
        if (_deviceKey is null || app.ExecutablePath is null) return;
        ShowProfileStarter(app, automatic);
    }

    private void OpenProfileDraft(Guid id)
    {
        _profileId = id;
        HideApplicationPicker();
        ResetNavigation();
        RefreshProfiles();
        Refresh();
        RefreshCatalog();
    }

    private void ShowProfileStarter(Clickloom.Windows.ApplicationEntry? app, bool automatic)
    {
        HideApplicationPicker();
        _preview?.Close();
        var choices = new List<(string Name, List<RingSlot> Slots)>();
        foreach (var preset in MainWindow.PresetsForApplication(app?.ExecutablePath))
            choices.Add((choices.Count == 0 && preset.Kind != CircleTemplate.Teams && BrowserCircles.Identify(app?.ExecutablePath) is null ? "Default" : preset.Title,
                CircleLayoutTransfer.CreateTemplate(preset.Kind)));
        if (choices.Count == 0) choices.Add(("Default", RingDefaults.Create()));
        choices.Add(("Start with a blank profile", RingNavigation.EmptyFolder()));
        var existing = app is null ? General : ProfileResolver.FindApplication(DeviceProfiles, app.ExecutablePath);
        if (app is not null) choices.Add(("Copy this mouse's general layout", _documents[General.Id].Slots));
        if (existing is not null) choices.Add(("Keep current layout", _documents[existing.Id].Slots));

        var panel = new StackPanel { Margin = new(28), MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Center };
        var back = new Button { Content = app is null ? "Back to Circle" : "Back to applications", HorizontalAlignment = HorizontalAlignment.Left };
        back.Click += (_, _) => { if (app is null) HideApplicationPicker(); else ShowApplicationPicker(automatic); };
        panel.Children.Add(back);
        var title = Text("Choose a profile for " + (app?.Name ?? "System"), 27);
        title.Margin = new(0, 18, 0, 6);
        panel.Children.Add(title);
        panel.Children.Add(Text(existing is not null
            ? "This profile already exists. Save changes will update its Circle on this mouse."
            : "Choose a starting layout for this application on this mouse.", 13, "Muted"));
        var layouts = new ComboBox { ItemsSource = choices.Select(c => c.Name).ToArray(), SelectedIndex = existing is null ? 0 : choices.Count - 1, Margin = new(0, 14, 0, 8) };
        System.Windows.Automation.AutomationProperties.SetName(layouts, "Starting layout");
        panel.Children.Add(layouts);
        var preview = new CirclePreview();
        preview.SetSlots(choices[layouts.SelectedIndex].Slots, Palette);
        layouts.SelectionChanged += (_, _) => { if (layouts.SelectedIndex >= 0) preview.SetSlots(choices[layouts.SelectedIndex].Slots, Palette); };
        panel.Children.Add(preview);
        var use = new Button { Content = "Use layout", Style = (Style)FindResource("Primary"), HorizontalAlignment = HorizontalAlignment.Right };
        use.Click += (_, _) => ApplyProfileStarter(app, automatic, choices[layouts.SelectedIndex].Slots);
        panel.Children.Add(use);
        _applicationPickerHost.Content = new ScrollViewer { Background = B("Bg"), Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        _applicationPickerHost.Visibility = Visibility.Visible;
        layouts.Focus();
    }

    private void ApplyProfileStarter(Clickloom.Windows.ApplicationEntry? app, bool automatic, List<RingSlot> slots)
    {
        try
        {
            var profile = General;
            if (app?.ExecutablePath is string path)
            {
                profile = ApplicationCircleProfiles.GetOrCreate(_draft, _deviceKey!, path, app.Name);
                if (_documents.TryGetValue(profile.Id, out var document))
                {
                    if (!ReplaceSlots(document, slots, out var appError)) throw new InvalidOperationException(appError);
                }
                else _documents.Add(profile.Id, new(slots));
                General.CircleAutoSwitch = automatic;
            }
            else if (!ReplaceSlots(_documents[General.Id], slots, out var error))
                throw new InvalidOperationException(error);
            OpenProfileDraft(profile.Id);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        { HideApplicationPicker(); SetStatus(error.Message, true); }
    }
    private void RefreshProfiles()
    {
        _loading = true; var profiles = DeviceProfiles.OrderBy(p => p.ApplicationPath is not null).Select(p => new ProfileChoice(p.Id, p.ApplicationPath is null ? "General Profile" : p.Name)).ToArray(); _profiles.ItemsSource = profiles; _profiles.SelectedValue = _profileId;
        _manual.ItemsSource = profiles; _manual.SelectedValue = General.ManualCircleProfileId ?? General.Id;
        _adapt.IsChecked = General.CircleAutoSwitch ?? General.AutoSwitchApplications ?? _draft.AutoSwitchProfiles;
        _manual.Visibility = _adapt.IsChecked == true ? Visibility.Collapsed : Visibility.Visible; _loading = false; UpdateScopeHint();
    }
    private void ChangeAdapt() { if (_loading) return; General.CircleAutoSwitch = _adapt.IsChecked == true; _manual.Visibility = _adapt.IsChecked == true ? Visibility.Collapsed : Visibility.Visible; UpdateScopeHint(); }
    private void UpdateScopeHint()
    {
        _scopeHint.Text = _adapt.IsChecked != true ? "Automatic switching is off. The fixed Circle is used in every app."
            : Profile.ApplicationPath is null ? "Default for this mouse. Used whenever an app has no custom Circle."
            : $"Used when {Profile.Name} is in front. Save changes to apply to this mouse.";
    }
    private void History(bool redo) { if (redo) Document.Redo(); else Document.Undo(); ResetNavigation(); Refresh(); }
    private void ResetNavigation() { _folder.Clear(); _selected = null; }
    private void Refresh()
    {
        _loading = true;
        _inherit.IsChecked = !EditingTemplateId.HasValue && Profile.InheritCircleTrigger;
        _inherit.Visibility = EditingTemplateId.HasValue || Profile.ApplicationPath is null ? Visibility.Collapsed : Visibility.Visible;
        _loading = false;
        _undo.IsEnabled = Document.CanUndo; _redo.IsEnabled = Document.CanRedo;
        if (_folder.Count > 0 && RingNavigation.Resolve(Slots, _folder)?.Kind != RingSlotKind.Folder) _folder.Clear();
        _breadcrumb.Text = _folder.Count == 0 ? "Main Circle" : "Main Circle / " + RingNavigation.Resolve(Slots, _folder)!.Name;
        ClearDropVisual(); _nodeViews.Clear(); _canvas.Children.Clear();
        _canvas.Width = _folder.Count == 0 ? 400 : 680; _canvas.Height = _folder.Count == 0 ? 326 : 570;
        var center = _folder.Count == 0 ? new Point(200, 155) : new Point(340, 268);
        for (int i = 0; i < Slots.Count; i++) Node(Slots[i], [i], CircleVisuals.Root(center, i, 104), _folder.Count == 0 || _folder[0] == i);
        if (_folder.Count > 0)
        {
            var children = RingNavigation.Resolve(Slots, _folder)!.Children;
            int positions = Math.Min(9, children.Count + 1);
            for (int i = 0; i < children.Count; i++) Node(children[i], _folder.Append(i).ToArray(), CircleVisuals.Child(center, _folder[0], i, positions, 190), true);
            if (children.Count < 9)
            {
                int[] append = _folder.Append(children.Count).ToArray();
                var point = CircleVisuals.Child(center, _folder[0], children.Count, positions, 190);
                var placeholder = new Border { Width = 58, Height = 58, CornerRadius = new(29), Background = _glass, BorderBrush = B("Accent"), BorderThickness = new(1), AllowDrop = true, Cursor = Cursors.Hand, ToolTip = "Drop an action here, or click to add a shortcut", Child = Text("+", 25, "Accent") };
                ((TextBlock)placeholder.Child).HorizontalAlignment = HorizontalAlignment.Center;
                System.Windows.Automation.AutomationProperties.SetName(placeholder, "Add shortcut to folder");
                _nodeViews[PathKey(append)] = placeholder;
                WireDrop(placeholder, append, true); placeholder.MouseLeftButtonUp += (_, e) => { AddShortcut(); e.Handled = true; }; Put(placeholder, point, 58, 58);
                var label = Text(children.Count == 0 ? "Add your first shortcut" : "Add shortcut", 12, "Accent"); label.Width = 160; label.TextAlignment = TextAlignment.Center; label.IsHitTestVisible = false;
                Canvas.SetLeft(label, point.X - 80); Canvas.SetTop(label, point.Y + 35); _canvas.Children.Add(label);
            }
        }
        var middleLabel = Text(_folder.Count == 0 ? "M" : "‹", 24);
        middleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        middleLabel.Foreground = CircleVisuals.LabelInk(Palette);
        var middle = new Border { Width = 66, Height = 66, CornerRadius = new(33), Child = middleLabel, ToolTip = "Back to main Circle", Background = CircleVisuals.LabelSurface(Palette), BorderBrush = B("CircleGlassEdge"), BorderThickness = new(1), Cursor = Cursors.Hand };
        middle.MouseLeftButtonUp += (_, _) => { if (_folder.Count > 0) _folder.RemoveAt(_folder.Count - 1); _selected = null; Refresh(); }; Put(middle, center, 66, 66);
        var slot = SelectedPath is not { } selectedPath ? null : RingNavigation.Resolve(Slots, selectedPath);
        _selection.Text = slot?.Name ?? "Select a position"; _edit.IsEnabled = _remove.IsEnabled = slot is not null; _open.Visibility = slot?.Kind == RingSlotKind.Folder ? Visibility.Visible : Visibility.Collapsed;
        if (_colorsPanel?.Parent is not null) _colorsPanel.Refresh();
        bool folderContext = _selected is null && _folder.Count > 0;
        _edit.Content = folderContext ? "Folder settings" : !EditingTemplateId.HasValue && slot is not null && FindMyAction(slot.DefinitionId) is not null ? "Edit saved action" : "Edit";
        _remove.Content = folderContext ? "Delete folder" : "Remove";
        if (folderContext) _open.Visibility = Visibility.Collapsed;
        _addShortcut.Visibility = _folder.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _addShortcut.IsEnabled = _folder.Count > 0 && RingNavigation.Resolve(Slots, _folder)!.Children.Count < 9;
        SetStatus(_folder.Count > 0 ? "Drop actions onto this folder or its + node · Add shortcut for a custom key combination" : "Click a folder to open it · Drop actions onto folders to add inside");
    }
    private void Node(RingSlot slot, int[] path, Point point, bool emphasized)
    {
        bool selected = _selected?.SequenceEqual(path) == true;
        var glyph = CircleVisuals.IconVisual(CircleVisuals.Icon(slot), 21, CircleVisuals.GlyphInk(Palette, CircleVisuals.Empty(slot)));
        glyph.HorizontalAlignment = HorizontalAlignment.Center;
        glyph.VerticalAlignment = VerticalAlignment.Center;
        glyph.Effect = _glassInkShadow;
        var highlight = new Border { CornerRadius = new(26), Background = selected ? B("RingSelection") : null, Child = glyph };
        var node = new Border { Width = 52, Height = 52, CornerRadius = new(26), Background = _glass, BorderBrush = B(selected ? "Accent" : "CircleGlassEdge"), BorderThickness = new(selected ? 1.7 : 1), Opacity = emphasized ? 1 : .5, Cursor = Cursors.Hand, AllowDrop = true,
            ToolTip = slot.Name + (slot.Kind == RingSlotKind.Folder ? " · Click to open · Drop actions to add inside" : " · Double-click to edit"), Child = CircleVisuals.WithOutline(slot, highlight, emphasized, Palette) };
        System.Windows.Automation.AutomationProperties.SetName(node, slot.Name); WireDrag(node, new PlacementDrag(_profileId, null, path)); WireDrop(node, path, false);
        _nodeViews[PathKey(path)] = node;
        node.Focusable = true;
        node.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Space or Key.Enter or Key.Delete)) return;
            e.Handled = true;
            if (e.Key == Key.Space) { SelectNode(path); return; }
            _selected = path;
            if (e.Key == Key.Delete) RemoveSelected();
            else if (slot.Kind == RingSlotKind.Folder) EnterSelected();
            else EditSelected();
            Refresh();
        };
        node.MouseLeftButtonUp += (_, e) => { SelectNode(path); e.Handled = true; };
        node.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) { _selected = path; if (slot.Kind == RingSlotKind.Folder) EnterSelected(); else EditSelected(); e.Handled = true; } };
        Put(node, point, 52, 52);
        var label = Text(CircleVisuals.Empty(slot) ? "Add action" : slot.Name, 12.5, selected ? "Accent" : "Muted"); label.Width = 118; label.TextAlignment = TextAlignment.Center; label.TextTrimming = TextTrimming.CharacterEllipsis; label.Opacity = emphasized ? 1 : .55; label.IsHitTestVisible = false;
        double labelLeft = point.X - 59, labelTop = point.Y + 30;
        if (path.Length > 1)
        {
            // Folder captions sit outside the arc, leaving the next drop target clear.
            label.Width = 110;
            if (point.X > _canvas.Width / 2 + 32) { labelLeft = point.X + 34; labelTop = point.Y - 13; label.TextAlignment = TextAlignment.Left; }
            else if (point.X < _canvas.Width / 2 - 32) { labelLeft = point.X - 144; labelTop = point.Y - 13; label.TextAlignment = TextAlignment.Right; }
            else { labelLeft = point.X - 55; labelTop = point.Y < 268 ? point.Y - 57 : point.Y + 32; }
        }
        Canvas.SetLeft(label, labelLeft); Canvas.SetTop(label, labelTop); _canvas.Children.Add(label);
        if (path.Length > 1 && slot.Action.Kind == ActionKind.Shortcut && CircleLayoutTransfer.NativeOfficeCommand(slot) is null)
        {
            var combination = Text(InputPresentation.Action(slot.Action), 10, "Muted"); combination.Width = label.Width; combination.TextAlignment = label.TextAlignment; combination.TextTrimming = TextTrimming.CharacterEllipsis; combination.IsHitTestVisible = false;
            Canvas.SetLeft(combination, labelLeft); Canvas.SetTop(combination, labelTop + 16); _canvas.Children.Add(combination);
        }
    }
    private void SelectNode(int[] path)
    { _selected = path; if (RingNavigation.Resolve(Slots, path)?.Kind == RingSlotKind.Folder) EnterSelected(); else Refresh(); }
    private void AddShortcut()
    { if (_folder.Count > 0) PlaceDefinition(CircleCatalog.Actions.Single(a => a.Id == "keyboard.shortcut"), _folder.Append(RingNavigation.Resolve(Slots, _folder)!.Children.Count).ToArray(), true); }
    private void Put(FrameworkElement item, Point point, double width, double height) { Canvas.SetLeft(item, point.X - width / 2); Canvas.SetTop(item, point.Y - height / 2); _canvas.Children.Add(item); }
    private void WireDrag(FrameworkElement item, PlacementDrag payload)
    {
        Point? start = null; item.PreviewMouseLeftButtonDown += (_, e) => start = e.GetPosition(item);
        item.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || start is not { } origin) return; var delta = e.GetPosition(item) - origin;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            start = null;
            try { BeginDragPresentation(item, payload); DragDrop.DoDragDrop(item, new DataObject(DragFormat, payload), payload.Definition is null ? DragDropEffects.Move : DragDropEffects.Copy); }
            finally { EndDragPresentation(); }
        };
        item.GiveFeedback += (_, e) => { _dragCard?.FollowCursorOnce(); if (e.Effects == DragDropEffects.None) { ClearDropVisual(); if (_dragCard?.Intent != CircleDragIntent.Blocked) _dragCard?.SetIntent(CircleDragIntent.Waiting, "Choose a Circle position"); } e.UseDefaultCursors = true; e.Handled = true; };
        item.QueryContinueDrag += (_, e) => { if (e.EscapePressed) { e.Action = DragAction.Cancel; e.Handled = true; } };
    }
    private void WireDrop(FrameworkElement item, int[] target, bool insert)
    {
        item.DragOver += (_, e) =>
        {
            e.Handled = true; e.Effects = DragDropEffects.None;
            if (e.Data.GetData(DragFormat) is not PlacementDrag drag) return;
            bool folderPeek = QueueFolderHover(drag, target, insert);
            if (!DescribeDrop(drag, target, insert, out var plan, out string error))
            { if (!folderPeek) StopFolderHover(); ClearDropVisual(); _dragCard?.SetIntent(CircleDragIntent.Blocked, error); SetStatus(error, true); return; }
            e.Effects = drag.Definition is null ? DragDropEffects.Move : DragDropEffects.Copy;
            SetStatus(plan.Description); _dragCard?.SetIntent(plan.Intent, plan.Description); ShowDropVisual(item);
        };
        item.DragLeave += (_, _) => { StopFolderHover(); ClearDropVisual(); };
        item.Drop += (_, e) =>
        {
            e.Handled = true; e.Effects = DragDropEffects.None;
            if (e.Data.GetData(DragFormat) is not PlacementDrag drag || !DescribeDrop(drag, target, insert, out var plan, out string problem))
            { EndDragPresentation(); return; }
            // Remove the visual before opening a parameter dialog. Cancelling the dialog preserves the old action.
            EndDragPresentation(); e.Effects = drag.Definition is null ? DragDropEffects.Move : DragDropEffects.Copy;
            if (drag.Definition is not null) { PlaceDefinition(drag.Definition, target, insert); return; } if (drag.Source is null) return;
            bool ok = plan.Insert ? Document.MoveInto(drag.Source, plan.Path, out string error) : Document.Swap(drag.Source, plan.Path, out error);
            if (ok && plan.Insert) OpenContainingFolder(plan.Path); Refresh(); if (!ok) SetStatus(error, true); else { AnimatePlacement(plan.Path); if (!plan.Insert) AnimatePlacement(drag.Source); }
        };
    }
    private void PlaceDefinition(CircleActionDefinition definition, int[] target, bool insert)
    {
        if (definition.Template.Kind == RingSlotKind.Folder && RingNavigation.Resolve(Slots, target)?.Kind == RingSlotKind.Folder) { SetStatus("Choose a main Circle position for a new folder.", true); return; }
        (target, insert) = Document.DropTarget(target, insert, definition.Template.Kind);
        if (insert && RingNavigation.Resolve(Slots, target.Take(target.Length - 1).ToArray())?.Children.Count >= 9) { SetStatus("This folder already contains nine actions.", true); return; }
        if (target.Length > 1 && definition.Template.Kind == RingSlotKind.Folder) { SetStatus("Folders belong on the main Circle.", true); return; }
        var old = insert ? null : RingNavigation.Resolve(Slots, target); var slot = definition.Create();
        if (definition.NeedsConfiguration) { var form = new CircleActionWindow(slot, _service, DeviceProfiles) { Owner = DialogOwner }; if (form.ShowDialog() != true) return; slot = form.Result; }
        if (!ConfirmRemoval(old)) return; CompletePlacement(target, slot, insert);
    }
    private bool CompletePlacement(int[] target, RingSlot slot, bool insert)
    {
        bool ok = Document.Place(target, slot, insert, out string error);
        if (ok)
        {
            _selected = target;
            if (slot.Kind == RingSlotKind.Folder) { _folder.Clear(); _folder.AddRange(target); _selected = null; }
            else if (insert) OpenContainingFolder(target);
        }
        Refresh(); if (!ok) SetStatus(error, true); else AnimatePlacement(target); return ok;
    }
    private void OpenContainingFolder(int[] path) { _folder.Clear(); _folder.AddRange(path.Take(path.Length - 1)); _selected = path; }
    private bool ConfirmRemoval(RingSlot? slot) => slot?.Kind != RingSlotKind.Folder || slot.Children.Count == 0
        || new ConfirmActionWindow("Remove folder", "Remove “" + slot.Name + "” ?", "This folder contains " + slot.Children.Count + " actions. You can undo this change until you close the editor.", "Continue") { Owner = DialogOwner }.ShowDialog() == true;
    private void EnterSelected() { if (_selected is null || RingNavigation.Resolve(Slots, _selected)?.Kind != RingSlotKind.Folder) return; _folder.Clear(); _folder.AddRange(_selected); _selected = null; Refresh(); }
    private void EditSelected()
    {
        if (SelectedPath is not { } selected || RingNavigation.Resolve(Slots, selected) is not { } slot) return;
        if (!EditingTemplateId.HasValue && FindMyAction(slot.DefinitionId) is { } saved)
        {
            EditMyAction(saved, saved.Slot);
            return;
        }
        var targets = DeviceProfiles;
        if (EditingTemplateId.HasValue && slot.Action.Kind == ActionKind.SelectCircleProfile)
        {
            Guid.TryParse(slot.Action.Arguments, out var targetId);
            var original = _draft.Profiles.FirstOrDefault(p => p.Id == targetId);
            targets = _draft.Profiles.Where(p => p.DeviceKey is not null && (original is null || p.DeviceKey == original.DeviceKey))
                .DistinctBy(p => p.ApplicationPath, StringComparer.OrdinalIgnoreCase);
        }
        var form = new CircleActionWindow(slot, _service, targets) { Owner = DialogOwner }; if (form.ShowDialog() != true) return;
        var path = selected.ToArray();
        bool ok = Document.Change(root =>
        {
            var value = RingNavigation.Resolve(root, path)!;
            var replacement = form.Result;
            value.Name = replacement.Name;
            value.Icon = replacement.Icon;
            value.Action = replacement.Action.DeepClone();
            value.IncreaseAction = replacement.IncreaseAction.DeepClone();
            value.DecreaseAction = replacement.DecreaseAction.DeepClone();
            value.Sequence = replacement.Sequence?.Select(step => step.DeepClone()).ToList();
            if (CustomCircleAction.IsReference(value.DefinitionId)) value.DefinitionId = "";
        }, out string error);
        Refresh(); if (!ok) SetStatus(error, true);
    }
    private void SetSelectedOutline(RingOutline? outline)
    {
        if (SelectedPath is not { } path) return;
        bool ok = Document.Change(root => RingNavigation.Resolve(root, path)!.Outline = outline?.DeepClone(), out string error);
        Refresh();
        if (!ok) SetStatus(error, true);
    }
    private void RemoveSelected() { if (SelectedPath is not { } path || !ConfirmRemoval(RingNavigation.Resolve(Slots, path))) return; bool ok = Document.Remove(path, out string error); _selected = null; Refresh(); if (!ok) SetStatus(error, true); }
    private void RefreshCatalog()
    {
        _catalog.Children.Clear(); string query = _search.Text.Trim();
        foreach (var (name, button) in _providerButtons) { button.Background = B(_provider == name ? "RingSelection" : "Bg"); button.BorderBrush = B(_provider == name ? "Accent" : "Line"); }
        if (!EditingTemplateId.HasValue && _provider == CustomCircleAction.Provider) AddMyActionControls();
        string? appPath = EditingTemplateId is Guid id ? _draft.CircleTemplates.Single(t => t.Id == id).ApplicationPath : Profile.ApplicationPath;
        var actions = CircleLayoutTransfer.ApplicationActions(appPath).Concat(CircleCatalog.Actions).Concat((_draft.MyActions ?? []).Select(action => action.Definition()))
            .Where(a => !EditingTemplateId.HasValue || a.Template.Action.Kind != ActionKind.SelectCircleProfile)
            .Where(a => (query.Length > 0 || a.Provider == _provider) && (query.Length == 0 || (a.Title + " " + a.Category + " " + a.Provider).Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
        foreach (var category in actions.GroupBy(a => (a.Provider, a.Category)))
        {
            var list = new StackPanel();
            foreach (var definition in category)
            {
                var icon = CircleVisuals.IconVisual(definition.Icon, 17, B("Accent"));
                icon.Margin = new(0, 0, 12, 0);
                var content = new DockPanel(); content.Children.Add(icon);
                var title = Text(definition.Title, 12.5); title.TextTrimming = TextTrimming.CharacterEllipsis; content.Children.Add(title);
                var row = new Border { Child = content, Background = B("PanelLight"), BorderBrush = B("ControlEdge"), BorderThickness = new(1), CornerRadius = new(8), Padding = new(14, 10, 14, 10), Margin = new(0, 3, 0, 3), Cursor = Cursors.Hand, ToolTip = "Drag to a position, or double-click to add" };
                WireDrag(row, new PlacementDrag(_profileId, definition, null)); row.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) { if (_selected is not null) PlaceDefinition(definition, _selected, false); else if (_folder.Count > 0) PlaceDefinition(definition, _folder.Append(RingNavigation.Resolve(Slots, _folder)!.Children.Count).ToArray(), true); else SetStatus("Select a position first.", true); e.Handled = true; } };
                list.Children.Add(!EditingTemplateId.HasValue && FindMyAction(definition.Id) is { } saved ? MyActionRow(row, saved) : row);
            }
            _catalog.Children.Add(new Expander { Header = category.Key.Category, Content = list, IsExpanded = query.Length > 0 || category.Key.Provider == CustomCircleAction.Provider, Foreground = B("Muted"), Margin = new(0, 4, 0, 10), Padding = new(0, 6, 0, 0) });
        }
        if (actions.Length == 0 && (_provider != CustomCircleAction.Provider || query.Length > 0))
            _catalog.Children.Add(Text("No matching actions", 13, "Muted"));
    }
    private void SetStatus(string text, bool error = false) { _status.Text = text; _status.Foreground = B(error ? "Danger" : "Muted"); }
    private sealed record PlacementDrag(Guid ProfileId, CircleActionDefinition? Definition, int[]? Source);
    private sealed record CirclePreferences(bool? AutoSwitch, Guid? ManualProfileId, bool InheritTrigger);
    private sealed record ProfileChoice(Guid Id, string Name) { public override string ToString() => Name; }
    internal void VerifyEditing()
    {
        var prior = Slots[0].DeepClone(); var folder = CircleCatalog.Actions.Single(a => a.Id == "circle.folder").Create(); folder.Name = "Work";
        if (!Document.Place([0], folder, false, out var error) || !Document.Place([0, 0], CircleCatalog.Actions.Single(a => a.Id == "keyboard.copy").Create(), true, out error) || !Document.Swap([0, 0], [1], out error)) throw new InvalidOperationException(error);
        Document.Undo(); if (Slots[0].Children[0].Action.KeyCode != 0x43) throw new InvalidOperationException("Swap undo lost contents.");
        Document.Undo(); Document.Undo(); if (Slots[0].Name != prior.Name) throw new InvalidOperationException("History lost the original document.");
        Document.Redo(); ResetNavigation(); Refresh(); _discarded = true;
        var fixture = AppSettings.CreateDefault();
        var a = ProfileResolver.CreateDeviceDefault("verify:a", "A"); var b = ProfileResolver.CreateDeviceDefault("verify:b", "B");
        var app = ProfileResolver.CreateDeviceDefault("verify:a", "A"); app.ApplicationPath = @"C:\Apps\editor.exe"; app.Name = "Editor";
        fixture.Profiles.AddRange([a, b, app]); string before = System.Text.Json.JsonSerializer.Serialize(b);
        var editor = new RingEditorWindow(fixture, a.Id, null, "A");
        if (editor._documents.ContainsKey(b.Id)) throw new InvalidOperationException("Another mouse appeared in the Circle workspace.");
        if (!editor.CompletePlacement([3], new RingSlot { Name = "My shortcuts", Kind = RingSlotKind.Folder }, false)
            || !editor._folder.SequenceEqual(new[] { 3 }) || editor._addShortcut.Visibility != Visibility.Visible)
            throw new InvalidOperationException("Creating a folder did not open its shortcut contents.");
        var target = editor.Document.DropTarget([3], false, RingSlotKind.Command);
        if (!editor.CompletePlacement(target.Path, new() { Name = "Switch app", Action = new() { Kind = ActionKind.Shortcut, KeyCode = 9, Modifiers = KeyModifiers.Alt } }, target.Insert))
            throw new InvalidOperationException("Could not add a shortcut inside a folder.");
        target = editor.Document.DropTarget([3], false, RingSlotKind.Command);
        editor.CompletePlacement(target.Path, new() { Name = "Save as", Action = new() { Kind = ActionKind.Shortcut, KeyCode = 0x53, Modifiers = KeyModifiers.Control | KeyModifiers.Shift } }, target.Insert);
        editor.PlaceDefinition(CircleCatalog.Actions.Single(x => x.Id == "keyboard.copy"), [3], false);
        if (editor.Slots[3].Kind != RingSlotKind.Folder || editor.Slots[3].Children.Count != 3
            || editor.Slots[3].Children[0].Action.Modifiers != KeyModifiers.Alt || editor.Slots[3].Children[1].Action.KeyCode != 0x53)
            throw new InvalidOperationException("Dropping an action replaced its folder or lost distinct shortcuts.");
        editor.Document.Undo(); editor.ResetNavigation(); editor.SelectNode([3]);
        if (!editor._folder.SequenceEqual(new[] { 3 }) || editor.Slots[3].Children.Count != 2)
            throw new InvalidOperationException("Single-click folder navigation or child undo failed.");
        editor._documents[app.Id].Place([0], CircleCatalog.Actions.Single(x => x.Id == "volume.adjust").Create(), false, out error);
        // The real picker callback must keep unsaved defaults and reopen existing app drafts.
        string savedBefore = System.Text.Json.JsonSerializer.Serialize(fixture);
        editor.SelectApplication(new("Browser", @"C:\Apps\browser.exe", "Fixture"), true);
        if (editor._applicationPickerHost.Content is not ScrollViewer || editor.DeviceProfiles.Any(p => p.Name == "Browser"))
            throw new InvalidOperationException("Choosing a new app must wait for its starter layout.");
        var starterPanel = (StackPanel)((ScrollViewer)editor._applicationPickerHost.Content).Content;
        var starterList = starterPanel.Children.OfType<ComboBox>().Single();
        starterList.SelectedIndex = starterList.Items.Count - 1;
        starterPanel.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Guid browserId = editor.EditingProfileId;
        if (editor.Slots[3].Children.Count != 2 || editor.Profile.InheritCircleTrigger != true
            || editor.General.CircleAutoSwitch != true || editor._profiles.SelectedValue is not Guid selectedApp || selectedApp != browserId)
            throw new InvalidOperationException("App selection did not copy the current Circle draft or select its profile.");
        editor.Document.Place([0], CircleCatalog.Actions.Single(x => x.Id == "keyboard.copy").Create(), false, out error);
        editor.SelectApplication(new("Browser", @"C:\Apps\BROWSER.exe", "Fixture"), true);
        var existingPanel = (StackPanel)((ScrollViewer)editor._applicationPickerHost.Content).Content;
        if ((string)existingPanel.Children.OfType<ComboBox>().Single().SelectedItem != "Keep current layout")
            throw new InvalidOperationException("An existing profile must initially keep the current layout.");
        existingPanel.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (editor.EditingProfileId != browserId || editor.Slots[0].Action.KeyCode != 0x43
            || System.Text.Json.JsonSerializer.Serialize(fixture) != savedBefore)
            throw new InvalidOperationException("Reopening an app replaced its draft or wrote saved settings.");
        var word = new Clickloom.Windows.ApplicationEntry("Word", @"C:\Office\WINWORD.EXE", "Fixture");
        editor.SelectApplication(word, true);
        var wordPanel = (StackPanel)((ScrollViewer)editor._applicationPickerHost.Content).Content;
        var wordLayouts = wordPanel.Children.OfType<ComboBox>().Single();
        if (!wordLayouts.Items.Contains("Default") || wordLayouts.Items.Count != 4)
            throw new InvalidOperationException("Word must offer its built-in layouts alongside blank and copy.");
        editor.HideApplicationPicker();
        if (editor.DeviceProfiles.Any(p => p.ApplicationPath == word.ExecutablePath))
            throw new InvalidOperationException("Cancelling the starter created an app profile.");
        editor.SelectApplication(word, true);
        wordPanel = (StackPanel)((ScrollViewer)editor._applicationPickerHost.Content).Content;
        wordPanel.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!editor.Slots.Any(slot => slot.DefinitionId == "word.comment"))
            throw new InvalidOperationException("Word Default opened with the wrong application layout.");
        var gx = new Clickloom.Windows.ApplicationEntry("Opera GX", @"C:\Apps\Opera GX\opera.exe", "Fixture");
        editor.SelectApplication(gx, true);
        var gxPanel = (StackPanel)((ScrollViewer)editor._applicationPickerHost.Content).Content;
        gxPanel.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!editor.Slots.Any(slot => slot.DefinitionId == "gx.control")
            || !editor._catalog.Children.OfType<Expander>().Any(e => Equals(e.Header, "Social sites"))
            || BrowserCircles.Sites.Any(site => CircleVisuals.IconVisual(site.Icon, 20, Brushes.White) is not Image { Source.Width: > 0 }))
            throw new InvalidOperationException("The GX starter, browser library or bundled site icons were unavailable.");
        var teams = new Clickloom.Windows.ApplicationEntry("Microsoft Teams", @"C:\Apps\ms-teams.exe", "Fixture");
        editor.SelectApplication(teams, true);
        var teamsPanel = (StackPanel)((ScrollViewer)editor._applicationPickerHost.Content).Content;
        var teamsLayouts = teamsPanel.Children.OfType<ComboBox>().Single();
        if (!Equals(teamsLayouts.SelectedItem, "Microsoft Teams – Meeting"))
            throw new InvalidOperationException("Selecting Teams did not offer its meeting starter.");
        teamsPanel.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (editor.Slots[0].DefinitionId != "teams.mic" || !editor._catalog.Children.OfType<Expander>().Any(e => Equals(e.Header, "Teams meeting"))
            || editor._catalog.Children.OfType<Expander>().Any(e => Equals(e.Header, "Work sites")))
            throw new InvalidOperationException("The Teams editor did not load its scoped actions.");
        editor._profiles.SelectedValue = browserId;
        if (editor._catalog.Children.OfType<Expander>().Any(e => e.Header is "Social sites" or "Work sites" or "Teams meeting"))
            throw new InvalidOperationException("Switching away from a browser left its site actions visible.");
        var menu = editor.CreateAddProfileButton().ContextMenu!;
        var choices = menu.Items.Cast<MenuItem>().ToArray();
        if (!choices.Select(item => item.Header).SequenceEqual(new[] { "General Profile", "Application Profile", "Import Profile" }))
            throw new InvalidOperationException("Missing profile menu choices.");
        choices[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        var generalStarter = (StackPanel)((ScrollViewer)editor._applicationPickerHost.Content).Content;
        generalStarter.Children.OfType<ComboBox>().Single().SelectedItem = "Start with a blank profile";
        generalStarter.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (editor.Slots.Count != 8 || editor.Slots.Any(slot => slot.Action.Kind != ActionKind.Disabled))
            throw new InvalidOperationException("Blank general layout must have eight empty positions.");
        editor.History(false);
        if (editor.EditingProfileId != a.Id || editor._documents[browserId].Slots[0].Action.KeyCode != 0x43)
            throw new InvalidOperationException("Opening the general profile lost the application draft.");
        editor._profiles.SelectedValue = browserId;
        var imported = CircleLayoutTransfer.CreateTemplate(CircleTemplate.Media);
        editor.StageImportedLayout(new(imported, 0));
        if (editor.Slots[0].DefinitionId != imported[0].DefinitionId || !editor.Document.CanUndo
            || System.Text.Json.JsonSerializer.Serialize(fixture) != savedBefore)
            throw new InvalidOperationException("Import did not stage an undoable change in the selected profile.");
        editor.History(false);
        if (editor.Slots[0].Action.KeyCode != 0x43)
            throw new InvalidOperationException("Undo did not restore the application draft after import.");
        editor.ShowColorSettings(false);
        editor.SelectNode([3]);
        editor.SelectNode([3, 0]);
        var colors = (StackPanel)editor._colorsPanel!.Content;
        colors.Children.OfType<ComboBox>().Single().SelectedIndex = 1;
        colors.Children.OfType<ComboBox>().Last().SelectedItem = 6d;
        var customNode = (Grid)editor._nodeViews["3/0"].Child;
        if (customNode.Children.OfType<System.Windows.Shapes.Ellipse>().Single().StrokeThickness != 6 ||
            editor.Slots[3].Children[1].Outline is not null)
            throw new InvalidOperationException("The outline controls did not style the selected item independently.");
        editor.SelectNode([3]);
        colors.Children.OfType<ComboBox>().Single().SelectedIndex = 2;
        if (editor._nodeViews["3"].Child is Grid)
            throw new InvalidOperationException("A disabled folder outline still appears in the editor.");
        editor.ApplyTo(fixture); editor._discarded = true; editor.Close();
        if (System.Text.Json.JsonSerializer.Serialize(fixture.Profiles.Single(p => p.Id == b.Id)) != before
            || fixture.Profiles.Single(p => p.Id == browserId).RingSlots[3].Children[0].Outline?.Thickness != 6
            || fixture.Profiles.Single(p => p.Id == a.Id).RingSlots[3].Children[0].Outline is not null
            || fixture.Profiles.Single(p => p.Id == app.Id).RingSlots[0].Kind != RingSlotKind.Adjustment
            || fixture.Profiles.Single(p => p.Id == a.Id).RingSlots[0].Kind != RingSlotKind.Command)
            throw new InvalidOperationException("Circle workspace save crossed a mouse/application boundary.");
        VerifyLibraryEditing();
        Console.WriteLine("PASS Circle editor: folder creation/open, distinct custom shortcuts, drop into folder, undo and scoped save; no live profiles changed.");
    }
    private static void VerifyLibraryEditing()
    {
        var state = AppSettings.CreateDefault();
        var general = ProfileResolver.CreateDeviceDefault("verify:library", "Library mouse");
        state.Profiles.Add(general);
        var template = CircleLibrary.SaveTemplate(state, "Test template", general.Id);
        CircleLibrary.Apply(state, template.RingSlots, template.Id, [(general.DeviceKey!, "Library mouse")], null);
        var linked = state.Profiles.Single(p => p.Id == general.Id);
        var editor = new RingEditorWindow(state, Guid.Empty, null, null, fromLibrary: true, templateId: template.Id);
        if (editor._colorsPanel is not null || editor._documents.Count != 1 || editor.HasChanges())
            throw new InvalidOperationException("A saved template opened with unexpected edits or device context.");
        var paste = CircleCatalog.Actions.Single(a => a.Id == "keyboard.paste").Create();
        if (!editor.Document.Place([0], paste, false, out var error)) throw new InvalidOperationException(error);
        editor.ApplyTo(state);
        editor._discarded = true; editor.Close();
        if (state.CircleTemplates.Single(t => t.Id == template.Id).RingSlots[0].Name != paste.Name ||
            state.Profiles.Single(p => p.Id == linked.Id).RingSlots[0].Name != paste.Name)
            throw new InvalidOperationException("Saving a template did not update its linked Circle.");

        editor = new RingEditorWindow(state, linked.Id, null, "Library mouse", fromLibrary: true);
        editor.ApplyTo(state);
        if (state.Profiles.Single(p => p.Id == linked.Id).CircleTemplateId != template.Id)
            throw new InvalidOperationException("Saving an unchanged Circle detached its template.");
        if (!editor.Document.Place([0], CircleCatalog.Actions.Single(a => a.Id == "keyboard.copy").Create(), false, out error))
            throw new InvalidOperationException(error);
        editor.ApplyTo(state);
        editor._discarded = true; editor.Close();
        if (state.Profiles.Single(p => p.Id == linked.Id).CircleTemplateId is not null ||
            state.CircleTemplates.Single(t => t.Id == template.Id).RingSlots[0].Name != paste.Name)
            throw new InvalidOperationException("A local Circle edit overwrote the shared template.");
        Console.WriteLine("PASS Circle library editor: scoped draft, shared edits and independent profile changes.");
    }

    internal void ShowAdjustmentPreview() { Document.Place([0], CircleCatalog.Actions.Single(x => x.Id == "volume.adjust").Create(), false, out _); _selected = [0]; Refresh(); _discarded = true; }
    internal void ShowColorSettings(bool picker)
    {
        _showColors.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (picker) _colorsPanel?.ShowBackgroundPicker();
    }
    internal void ShowFolderPreview(bool empty = false)
    {
        var folder = new RingSlot { Name = "My shortcuts", Kind = RingSlotKind.Folder, Icon = "\uE821" };
        if (!empty) folder.Children = [new() { Name = "Switch app", Action = new() { Kind = ActionKind.Shortcut, KeyCode = 9, Modifiers = KeyModifiers.Alt } }, new() { Name = "Save as", Action = new() { Kind = ActionKind.Shortcut, KeyCode = 0x53, Modifiers = KeyModifiers.Control | KeyModifiers.Shift } }];
        Document.Place([2], folder, false, out _); _folder.Clear(); _folder.Add(2); _selected = null; Refresh(); _discarded = true;
    }
}
