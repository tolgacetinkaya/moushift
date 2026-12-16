using System.IO;
using Clickloom.Core;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Clickloom.App;

public partial class MainWindow
{
    private WorkspacePreferences _workspacePreferences = new();
    private RingEditorWindow? _circleEditor;
    private bool _circleReturnToDetail;
    private bool _circleReturnToLibrary;
    private bool _returnToProfiles;

    private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
    {
        _workspacePreferences = _workspacePreferences with { SidebarCollapsed = !_workspacePreferences.SidebarCollapsed };
        ApplyWorkspaceSizing(); SaveWorkspacePreferences();
    }

    private bool SaveWorkspacePreferences(WorkspacePreferences? proposed = null)
    {
        var workspace = proposed ?? _workspacePreferences;
        try
        {
            if (!_previewOnly) workspace.Save(Path.GetDirectoryName(_store.FilePath)!);
            _workspacePreferences = workspace;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { StatusText.Text = "Could not save workspace preferences: " + error.Message; return false; }
    }

    private void InspectorSplitter_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (e.Canceled) { ApplyWorkspaceSizing(); return; }
        RememberInspectorWidth(InspectorColumn.ActualWidth);
    }

    private void RememberInspectorWidth(double width)
    {
        _workspacePreferences = _workspacePreferences with { InspectorWidth = Math.Clamp(width, 320, 640) };
        ApplyWorkspaceSizing(); SaveWorkspacePreferences();
    }

    private void ShowButtonPositions()
    {
        if (_selectedDevice?.DeviceKey is null) return;
        DevicesPage.Visibility = Visibility.Collapsed;
        DeviceDetailPage.Visibility = Visibility.Visible;
        DetailHeading.Text = _selectedDevice.Name;
        CloseEditor(); ApplyWorkspaceSizing(); UpdateLayout(); PlaceMarkers();
    }

    private void BackToGallery_Click(object sender, RoutedEventArgs e)
    {
        if (_returnToProfiles) ProfilesNav_Click(sender, e);
        else ShowPage("devices");
    }

    private void OpenCircleWorkspace()
    {
        if (_circleEditor is not null || EditingProfile.DeviceKey is null) return;
        MountCircleEditor(new RingEditorWindow(_settings, _editingProfileId, _service, _selectedDevice?.Name ?? EditingProfile.DeviceName), false);
    }

    private void EditLibraryCircle(Guid profileId)
    {
        if (_circleEditor is not null || _settings.Profiles.Find(p => p.Id == profileId) is not { } profile) return;
        var caption = profile.DeviceKey is { } key ? MouseDisplayName(key, profile.DeviceName ?? "Mouse") : CircleProfileLabel(profile);
        MountCircleEditor(new RingEditorWindow(_settings, profileId, _service, caption, fromLibrary: true), true);
    }

    private void EditLibraryTemplate(Guid templateId)
    {
        if (_circleEditor is not null || !_settings.CircleTemplates.Any(t => t.Id == templateId)) return;
        MountCircleEditor(new RingEditorWindow(_settings, Guid.Empty, _service, null, fromLibrary: true, templateId: templateId), true);
    }

    private string CircleProfileLabel(MappingProfile profile)
    {
        string device = profile.DeviceKey is { } key ? MouseDisplayName(key, profile.DeviceName ?? "Mouse") : "Shared assignments";
        return $"{device} · {(profile.ApplicationPath is null ? "All applications" : profile.Name)}";
    }

    private void MountCircleEditor(RingEditorWindow editor, bool fromLibrary)
    {
        CloseInputTest();
        _circleReturnToDetail = DeviceDetailPage.Visibility == Visibility.Visible;
        _circleReturnToLibrary = fromLibrary;
        _circleEditor = editor;
        CircleWorkspaceHost.Content = editor.HostIn(this, SaveCircleWorkspace, () => TryCloseCircleEditor(),
            _workspacePreferences.InspectorWidth, RememberInspectorWidth);
        CircleWorkspaceHost.Visibility = Visibility.Visible;
        CirclesPage.Visibility = DevicesWorkspace.Visibility = Visibility.Collapsed;
    }

    private void SaveCircleWorkspace()
    {
        if (_circleEditor is null) return;
        var before = _settings;
        var next = before.DeepClone();
        try { _circleEditor.ApplyTo(next); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        { ShowCircleLayoutError("Could not save Circle", error.Message); return; }
        if (_circleEditor.TemplateLayoutChanged)
        {
            var linked = before.Profiles.Where(p => p.CircleTemplateId == _circleEditor.EditingTemplateId).Select(CircleProfileLabel).ToArray();
            if (linked.Length > 0 && !ConfirmLibrarySave("Update linked Circles?", linked, "Update Circles")) return;
        }
        else
        {
            var detached = before.Profiles.Where(p => p.CircleTemplateId.HasValue
                && next.Profiles.Any(n => n.Id == p.Id && n.CircleTemplateId is null)).Select(CircleProfileLabel).ToArray();
            if (detached.Length > 0 && !ConfirmLibrarySave("Save independent Circle layouts?", detached, "Save for these profiles")) return;
        }
        if (!ReferenceEquals(before, _settings))
        {
            StatusText.Text = "Settings changed while confirming. Review your changes and save again.";
            return;
        }
        if (!CommitSettings(next, _circleEditor.EditingTemplateId.HasValue ? "Circle template saved." : "Click Circle saved.")) return;
        if (!_circleReturnToLibrary) _editingProfileId = _circleEditor.EditingProfileId;
        ReleaseCircleWorkspace(); PopulateProfiles(); RefreshBindings();
    }

    private bool ConfirmLibrarySave(string heading, string[] profiles, string accept) =>
        new ConfirmActionWindow("Circles", heading, string.Join("\n", profiles), accept) { Owner = this }.ShowDialog() == true;

    private bool TryCloseCircleEditor()
    {
        if (_circleEditor is null) return true;
        if (!_circleEditor.CanDiscardHosted()) return false;
        ReleaseCircleWorkspace(); return true;
    }

    private void ReleaseCircleWorkspace()
    {
        if (_circleEditor is null) return;
        _circleEditor.ReleaseHosted(); _circleEditor = null;
        CircleWorkspaceHost.Content = null; CircleWorkspaceHost.Visibility = Visibility.Collapsed;
        if (_circleReturnToLibrary)
        {
            _circleReturnToLibrary = false;
            CirclesPage.Visibility = Visibility.Visible;
            RefreshCircleLibrary();
            return;
        }
        DevicesWorkspace.Visibility = Visibility.Visible;
        DevicesPage.Visibility = _circleReturnToDetail ? Visibility.Collapsed : Visibility.Visible;
        DeviceDetailPage.Visibility = _circleReturnToDetail ? Visibility.Visible : Visibility.Collapsed;
        CloseEditor(); ApplyWorkspaceSizing();
    }
}
