using System.IO;
using System.Windows;
using System.Windows.Controls;
using Clickloom.Core;

namespace Clickloom.App;

public partial class MainWindow
{
    internal void AddThirdDesignDevice()
    {
        var connection = new Clickloom.Windows.MouseConnection("preview:razer", "Razer Mouse Dock Pro", "Razer", "USB", true, false, []);
        _deviceCards.Add(new(connection.Key, connection.DisplayName, connection.Manufacturer, connection.Status, ThemeManager.Brush("Accent"), connection.Key));
        ApplyWorkspaceSizing();
    }

    internal void PrepareWorkspaceCapture(string[] args)
    {
        if (args.Contains("--collapsed-nav")) ToggleSidebar_Click(this, new RoutedEventArgs());
        if (args.Contains("--edit-positions")) ShowButtonPositions();
        if (args.Contains("--edit-positions") && args.Contains("--edit-button")) PrepareDesignButtonEditor();
        if (args.Contains("--edit-circle")) OpenCircleWorkspace();
        if (args.Contains("--left-side"))
        {
            LeftViewButton.IsChecked = true;
        }
        UpdateLayout(); PlaceMarkers();
        if (_circleEditor is not null && args.Contains("--folder")) _circleEditor.ShowFolderPreview();
        if (_circleEditor is not null && args.Contains("--show-circle-colors")) _circleEditor.ShowColorSettings(args.Contains("--show-color-picker"));
        if (_circleEditor is not null && args.Contains("--drag-preview")) { UpdateLayout(); _circleEditor.ShowDragPresentationPreview(); }
        if (args.Contains("--three-devices"))
        {
            BackToGallery_Click(this, new RoutedEventArgs());
            EnterInteractivePreview();
            StatusText.Text = "Sample devices · edits save in the preview only";
        }
        if (args.Contains("--verify-circles")) VerifyLibraryFlow();
        if (args.Contains("--show-circles"))
        {
            CirclesNav_Click(this, new RoutedEventArgs());
            LibraryList.SelectedItem = LibraryList.Items.OfType<LibraryEntry>().First(r => r.Preset?.Kind == CircleTemplate.Word);
        }
        if (args.Contains("--show-profiles")) ProfilesNav_Click(this, new RoutedEventArgs());
        if (args.Contains("--show-settings")) AppearanceNav_Click(this, new RoutedEventArgs());
        if (args.Contains("--connection-details")) ConnectionDetails.IsExpanded = true;
    }

    private void VerifyLibraryFlow()
    {
        if (!_previewOnly || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CLICKLOOM_DATA_DIR")))
            throw new InvalidOperationException("Circle library checks require isolated fixture profiles.");
        var baseline = _settings.DeepClone();
        try
        {
            CirclesNav_Click(this, new RoutedEventArgs());
            var source = LibraryList.Items.OfType<LibraryEntry>().First(r => r.ProfileId != null && r.MouseKey == "preview:corsair");
            var before = _settings.Profiles.Single(p => p.Id == source.ProfileId);
            string assignments = System.Text.Json.JsonSerializer.Serialize(before.Bindings);
            LibraryList.SelectedItem = source;
            SaveLibraryTemplate(source, "Library fixture " + Guid.NewGuid().ToString("N")[..6]);
            var saved = LibrarySelection ?? throw new InvalidOperationException("Template selection was lost.");
            var targets = _libraryMice.Where(m => m.Key.StartsWith("preview:")).Take(2).ToArray();
            if (!saved.TemplateId.HasValue || targets.Length != 2 || LibraryApply.IsEnabled)
                throw new InvalidOperationException("A saved template or explicit mouse selection is missing.");
            foreach (var check in LibraryTargets.Children.OfType<CheckBox>().Where(c => targets.Contains((LibraryMouse)c.Tag)))
                check.IsChecked = true;
            if (!LibraryApply.IsEnabled) throw new InvalidOperationException("Target mice could not be selected.");
            ApplyLibraryTemplate(saved, targets, null);
            var loaded = _store.Load().Settings;
            if (loaded.Profiles.Count(p => p.CircleTemplateId == saved.TemplateId) != 2 ||
                System.Text.Json.JsonSerializer.Serialize(loaded.Profiles.Single(p => p.Id == source.ProfileId).Bindings) != assignments)
                throw new InvalidOperationException("Template persistence or button isolation failed.");
            EditLibrary_Click(this, new RoutedEventArgs());
            if (_circleEditor?.EditingTemplateId != saved.TemplateId || !TryCloseCircleEditor() || CirclesPage.Visibility != Visibility.Visible)
                throw new InvalidOperationException("Template editor navigation failed.");
            foreach (var preset in BuiltInPresets.Where(p => p.Executable is not null))
            {
                var row = LibraryList.Items.OfType<LibraryEntry>().Single(r => r.Preset == preset);
                LibraryList.SelectedItem = row;
                string path = Path.Combine(Path.GetTempPath(), preset.Title, preset.Executable!);
                if (!PresetsForApplication(path).Contains(preset))
                    throw new InvalidOperationException("The application picker did not offer " + preset.Title);
                if (preset.Kind == CircleTemplate.Teams)
                {
                    _libraryAppPath = @"C:\Other\firefox.exe";
                    foreach (var check in LibraryTargets.Children.OfType<CheckBox>()) check.IsChecked = true;
                    UpdateLibraryApplyState();
                    if (LibraryApply.IsEnabled) throw new InvalidOperationException("The meeting preset accepted another application.");
                    var unchanged = _settings;
                    ApplyLibraryTemplate(row, targets, _libraryAppPath);
                    if (!ReferenceEquals(_settings, unchanged)) throw new InvalidOperationException("A mismatched preset changed saved settings.");
                }
                ApplyLibraryTemplate(row, targets, path);
                if (_settings.Profiles.Count(p => p.ApplicationPath == path && targets.Any(m => m.Key == p.DeviceKey)) != 2)
                    throw new InvalidOperationException("Application template was not scoped to both selected mice.");
            }
            VerifyPresetScopes(targets[0].Key);
            Console.WriteLine("PASS central Circles: select, save template, apply to two mice, reload, open editor, preserve buttons and scope application profiles.");
        }
        finally
        {
            if (!CommitSettings(baseline, "Ready")) throw new InvalidOperationException("Could not restore the fixture.");
            RefreshCircleLibrary();
        }
    }

    private void VerifyPresetScopes(string deviceKey)
    {
        var previous = _editingProfileId;
        void CheckChoices(string? file, params CircleTemplate[] expected)
        {
            _editingProfileId = _settings.Profiles.First(p => p.DeviceKey == deviceKey &&
                string.Equals(Path.GetFileName(p.ApplicationPath), file, StringComparison.OrdinalIgnoreCase)).Id;
            UpdateProfileContext();
            var scoped = CircleTemplateList.Items.OfType<CirclePreset>().Where(p => p.RequiresApplication);
            if (!scoped.Select(p => p.Kind).SequenceEqual(expected))
                throw new InvalidOperationException("Device template choices escaped their application scope.");
        }
        try
        {
            CheckChoices(null);
            CheckChoices("ms-teams.exe", CircleTemplate.Teams);
            CheckChoices("firefox.exe", CircleTemplate.Firefox, CircleTemplate.Grok);
            CheckChoices(null);
            var grok = BuiltInPresets.Single(p => p.Kind == CircleTemplate.Grok);
            if (grok.CanApplyTo(null) || grok.CanApplyTo(@"C:\Other\app.exe") || !grok.CanApplyTo(@"C:\Firefox\firefox.exe"))
                throw new InvalidOperationException("Grok must target a supported browser.");
            Console.WriteLine("PASS preset scope: general, Teams, Firefox and Grok.");
        }
        finally { _editingProfileId = previous; UpdateProfileContext(); }
    }

    internal void PrepareDesignButtonEditor()
    {
        RefreshBindings(MouseControl.XButton1); OpenEditor();
        ActionCombo.SelectedValue = ActionKind.Shortcut;
        ShortcutChoice.SetShortcut(9, KeyModifiers.Alt);
    }

    internal void VerifyDesignWorkspace()
    {
        if (!_previewOnly || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CLICKLOOM_DATA_DIR")))
            throw new InvalidOperationException("Design checks require isolated data.");
        string original = ThemeManager.Current;
        DevicesNav.ApplyTemplate();
        DetailBackButton.ApplyTemplate();
        ThemeCombo.ApplyTemplate();
        if (DevicesNav.Template.FindName("Chrome", DevicesNav) is not Border navigationChrome || !FacetedBorder.GetIsFaceted(navigationChrome)
            || DetailBackButton.Template.FindName("Chrome", DetailBackButton) is not Border pageChrome || FacetedBorder.GetIsFaceted(pageChrome)
            || ThemeCombo.Template.FindName("PART_Popup", ThemeCombo) is not System.Windows.Controls.Primitives.Popup { Child: Border popupChrome }
            || FacetedBorder.GetIsFaceted(popupChrome))
            throw new InvalidOperationException("Only title bar controls should inherit the faceted shape.");
        var a = _deviceCards[0]; var b = _deviceCards[1];
        BackToGallery_Click(this, new RoutedEventArgs()); UpdateLayout();
        if (_selectedDevice is not null || DeviceInspector.Visibility != Visibility.Collapsed || InspectorSplitter.Visibility != Visibility.Collapsed
            || InspectorColumn.ActualWidth != 0 || InspectorSplitterColumn.ActualWidth != 0 || DevicesPage.Visibility != Visibility.Visible)
            throw new InvalidOperationException("The gallery reserved a settings panel without a selected mouse.");
        if (DashboardConnectionCount.Text != _deviceCards.Count.ToString() || !ReferenceEquals(DashboardBattery.DataContext, b))
            throw new InvalidOperationException("The dashboard summary did not reflect the available connections and battery reading.");
        DeviceCard_Click(new Button { Tag = b }, new RoutedEventArgs());
        UpdateLayout();
        if (DetailHeading.Text != b.Name || EditingProfile.DeviceKey != b.DeviceKey || DevicesPage.Visibility != Visibility.Collapsed
            || DeviceDetailPage.Visibility != Visibility.Visible || MappingPage.Visibility != Visibility.Visible || DeviceInspector.Visibility != Visibility.Visible)
            throw new InvalidOperationException("A card did not open only its mouse in the center with its settings on the right.");
        if (!ReferenceEquals(DetailBatteryInfo.Content, b) || b.BatteryLabel != "60%" || a.BatteryVisibility != Visibility.Collapsed || b.BatteryVisibility != Visibility.Visible)
            throw new InvalidOperationException("Battery information did not follow the selected device or invented a missing percentage.");
        b.BatteryPercent = null;
        UpdateDashboardOverview();
        if (DashboardBattery.Visibility != Visibility.Collapsed) throw new InvalidOperationException("Dashboard showed a battery gauge without a reading.");
        if (b.BatteryVisibility != Visibility.Collapsed || b.BatteryLabel.Length != 0) throw new InvalidOperationException("Missing battery left a badge or placeholder.");
        b.BatteryPercent = 0;
        if (b.BatteryVisibility != Visibility.Visible || b.BatteryLabel != "0%") throw new InvalidOperationException("An empty battery was hidden as unknown.");
        b.BatteryPercent = 60;
        LeftViewButton.IsChecked = true; UpdateLayout(); PlaceMarkers();
        if (HeroMouse.View != MouseDrawingView.Left || RightCallout.Visibility != Visibility.Collapsed || BackCallout.Visibility != Visibility.Visible)
            throw new InvalidOperationException("Side elevation did not show the accessible buttons.");
        if (HeroMouse.Anchor(MouseControl.XButton2).X >= HeroMouse.Anchor(MouseControl.XButton1).X)
            throw new InvalidOperationException("The side view placed the forward marker behind the back marker.");
        var sideAnchor = HeroMouse.NormalizedAnchor(.26, .61);
        if (!HeroMouse.TryNormalize(sideAnchor, out double sx, out double sy) || Math.Abs(sx - .26) > .0001 || Math.Abs(sy - .61) > .0001)
            throw new InvalidOperationException("Side-view position transforms changed the saved coordinate.");
        TopViewButton.IsChecked = true;
        if (HeroMouse.Anchor(MouseControl.XButton2).Y >= HeroMouse.Anchor(MouseControl.XButton1).Y)
            throw new InvalidOperationException("The top view placed the forward marker behind the back marker.");
        DeviceCard_Click(new Button { Tag = a }, new RoutedEventArgs());
        // Both fixture profiles now exist. Selecting / browsing / theming must be read-only.
        byte[] before = File.ReadAllBytes(_store.FilePath);
        Guid id = EditingProfile.Id;
        if (Math.Abs(DeviceDetailPage.TranslatePoint(new Point(), DevicesWorkspace).Y - DeviceInspector.TranslatePoint(new Point(), DevicesWorkspace).Y) > 1)
            throw new InvalidOperationException("Assignments must start at the top of the button map.");
        CustomizeCircleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); UpdateLayout();
        if (CircleWorkspaceHost.Visibility != Visibility.Visible || DevicesWorkspace.Visibility != Visibility.Collapsed || EditingProfile.Id != id || _circleEditor is null)
            throw new InvalidOperationException("Circle did not open in the central workspace for the selected mouse.");
        _circleEditor.VerifyHostedSurface();
        if (!TryCloseCircleEditor()) throw new InvalidOperationException("Unchanged Circle could not close.");
        if (CircleWorkspaceHost.Visibility != Visibility.Collapsed || DevicesWorkspace.Visibility != Visibility.Visible || EditingProfile.Id != id)
            throw new InvalidOperationException("Back from Customize Circle did not restore this mouse's assignments.");
        var preferences = _workspacePreferences;
        ToggleSidebar_Click(this, new RoutedEventArgs()); UpdateLayout();
        if ((Visibility)Resources["SidebarLabelVisibility"] != Visibility.Collapsed)
            throw new InvalidOperationException("Compact navigation did not hide the labels.");
        ToggleSidebar_Click(this, new RoutedEventArgs());
        RememberInspectorWidth(490); UpdateLayout();
        ApplyWorkspaceSizing();
        if (InspectorColumn.Width.Value != 490) throw new InvalidOperationException("Layout refresh reset the dragged inspector width.");
        var folder = Path.Combine(Path.GetDirectoryName(_store.FilePath)!, "layout-fixture");
        _workspacePreferences.Save(folder);
        if (WorkspacePreferences.Load(folder) != _workspacePreferences) throw new InvalidOperationException("Workspace layout did not survive reload.");
        foreach (bool on in new[] { true, false })
        {
            (_workspacePreferences with { MouseActionsEnabled = on }).Save(folder);
            var restored = WorkspacePreferences.Load(folder);
            if (restored.MouseActionsEnabled != on || restored.InspectorWidth != 490)
                throw new InvalidOperationException("Mouse actions or inspector width did not survive reload.");
        }
        _workspacePreferences = preferences; ApplyWorkspaceSizing();
        ShowButtonPositions(); UpdateLayout(); PlaceMarkers();
        if (DeviceDetailPage.Visibility != Visibility.Visible || DevicesPage.Visibility != Visibility.Collapsed || DiagramStage.ActualWidth < 300)
            throw new InvalidOperationException("Button positions did not open in the center.");
        BackToGallery_Click(this, new RoutedEventArgs());
        UpdateLayout();
        if (_selectedDevice is not null || DeviceInspector.Visibility != Visibility.Collapsed || InspectorColumn.ActualWidth != 0)
            throw new InvalidOperationException("Returning to All mice retained the selected mouse inspector.");
        foreach (string theme in new[] { "light", "dark" })
        {
            ThemeCombo.SelectedValue = theme;
            if (((System.Windows.Media.SolidColorBrush)ThemeManager.Brush("Accent")).CanFreeze)
                throw new InvalidOperationException("Theme brushes may freeze and strand dialog colors.");
            ThemeManager.Apply(theme, true); ThemeManager.Initialize(null);
            if (ThemeManager.Current != theme) throw new InvalidOperationException("Theme did not survive reload.");
            ThemeCombo.SelectedValue = theme;
        }
        DeviceCard_Click(new Button { Tag = b }, new RoutedEventArgs());
        DeviceCard_Click(new Button { Tag = a }, new RoutedEventArgs());
        if (!before.SequenceEqual(File.ReadAllBytes(_store.FilePath))) throw new InvalidOperationException("Browsing or appearance rewrote profile data.");
        RefreshBindings(MouseControl.XButton1); OpenEditor(); UpdateLayout();
        var size = HeroMouse.RenderSize;
        ActionCombo.SelectedValue = ActionKind.Shortcut; UpdateLayout();
        if (HeroMouse.RenderSize != size || DevicesPage.Visibility != Visibility.Collapsed)
            throw new InvalidOperationException("An action form resized the selected mouse or reopened the gallery.");
        CloseEditor(); ThemeCombo.SelectedValue = original; ThemeManager.Apply(original);
        if (MappingPage.ActualWidth < 300 || DeviceDetailPage.ActualWidth < 340 || CloseBindingButton.Style == FindResource("Quiet"))
            throw new InvalidOperationException("Inspector, gallery or explicit Close button lost its usable layout.");
        Console.WriteLine("PASS WPF design: gallery without inspector, single-click selected mouse detail, back navigation, resizable inspector, embedded Circle, scoped profiles and stable artwork.");
    }
}
