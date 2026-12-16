using Clickloom.Core;
using System.Text.Json;

internal static class ApplicationProfileChecks
{
    internal static void Run()
    {
        var saved = AppSettings.CreateDefault();
        var a = ProfileResolver.CreateDeviceDefault("mouse:a", "Mouse A");
        var b = ProfileResolver.CreateDeviceDefault("mouse:b", "Mouse B"); saved.Profiles.AddRange([a, b]);
        a.Bindings.Single(x => x.Input == MouseControl.MiddleButton).Action.Kind = ActionKind.Ring;
        a.CircleAutoSwitch = true; string before = JsonSerializer.Serialize(saved);
        var draft = saved.DeepClone(); const string appPath = @"C:\Apps\editor.exe";
        var app = ApplicationCircleProfiles.GetOrCreate(draft, a.DeviceKey!, appPath, "Editor");
        app.RingSlots[0].Name = "Only in Editor";
        Require(JsonSerializer.Serialize(saved) == before, "Creating/editing the draft mutated saved settings.");
        Require(draft.Profiles.Single(p => p.Id == a.Id).RingSlots[0].Name != "Only in Editor", "App Circle shared mutable slots with default.");
        Require(ApplicationCircleProfiles.GetOrCreate(draft, a.DeviceKey!, appPath.ToUpperInvariant(), "Duplicate").Id == app.Id, "Duplicate app profile was created.");
        var other = ApplicationCircleProfiles.GetOrCreate(draft, b.DeviceKey!, appPath, "Editor");
        Require(other.Id != app.Id && other.RingSlots[0].Name != "Only in Editor", "App Circle crossed mouse identities.");
        Require(ProfileResolver.ResolveCircle(draft, appPath, a.DeviceKey)?.Id == app.Id, "Foreground app did not select its Circle.");
        Require(ProfileResolver.ResolveCircle(draft, @"C:\Other.exe", a.DeviceKey)?.Id == a.Id, "Unmatched app did not use default Circle.");
        Require(ProfileResolver.ResolveDeviceInput(draft, appPath, a.DeviceKey)?.Bindings.Single(x => x.Input == MouseControl.MiddleButton).Action.Kind == ActionKind.Ring, "App lost the mouse's Circle trigger.");
        Require(SettingsValidator.Validate(draft).Count == 0, "Generated application profile is invalid.");
        var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(draft))!;
        Require(ProfileResolver.ResolveCircle(restored, appPath, a.DeviceKey)?.RingSlots[0].Name == "Only in Editor", "Application Circle did not survive persistence.");
        CheckTeamsPackageUpdate(draft, a, b);
        // Reopening an existing app must work even when there is no room for another profile.
        while (draft.Profiles.Count < SettingsValidator.MaximumProfiles) draft.Profiles.Add(ProfileResolver.CreateDeviceDefault(Guid.NewGuid().ToString(), "Other"));
        Require(ApplicationCircleProfiles.GetOrCreate(draft, a.DeviceKey!, appPath, "Editor").Id == app.Id, "Limit blocked an existing app.");
        int count = draft.Profiles.Count; bool rejected = false;
        try { ApplicationCircleProfiles.GetOrCreate(draft, a.DeviceKey!, @"C:\New.exe", "New"); } catch (InvalidOperationException) { rejected = true; }
        Require(rejected && draft.Profiles.Count == count, "Limit allowed a partial profile mutation.");
    }

    private static void CheckTeamsPackageUpdate(AppSettings settings, MappingProfile mouse, MappingProfile otherMouse)
    {
        const string first = @"C:\Program Files\WindowsApps\MSTeams_25100.1000.1000.1_x64__8wekyb3d8bbwe\ms-teams.exe";
        var updated = first.Replace("25100.1000.1000.1", "26260.1717.5229.7049", StringComparison.Ordinal);
        var existing = ApplicationCircleProfiles.GetOrCreate(settings, mouse.DeviceKey!, first, "Microsoft Teams");
        Require(ProfileResolver.ResolveCircle(settings, updated, mouse.DeviceKey)?.Id == existing.Id, "Updated Teams lost its Circle.");
        Require(ProfileResolver.ResolveCircle(settings, updated, otherMouse.DeviceKey)?.Id == otherMouse.Id, "Teams matched the wrong mouse.");
        Require(ApplicationCircleProfiles.GetOrCreate(settings, mouse.DeviceKey!, updated.ToUpperInvariant(), "Teams").Id == existing.Id,
            "Selecting the updated Teams installation duplicated its Circle.");
        var exact = new MappingProfile { ApplicationPath = updated };
        Require(ProfileResolver.FindApplication([existing, exact], updated) == exact, "An earlier Teams installation alias masked an exact path match.");
        foreach (var unrelated in new[] { updated.Replace("MSTeams_", "Other_"), updated.Replace("8wekyb3d8bbwe", "othercompany"),
            updated.Replace("_x64_", "_arm64_"), updated.Replace("26260.1717.5229.7049", "beta"), updated.Replace("C:", "D:"),
            updated.Replace("ms-teams.exe", "helper.exe"), @"C:\Apps\Teams\ms-teams.exe" })
            Require(!ProfileResolver.SameApplication(first, unrelated), "Unrelated Teams-like application matched: " + unrelated);
        Require(!ProfileResolver.SameApplication(first.Replace("Program Files", "Temp"), updated.Replace("Program Files", "Temp")),
            "A WindowsApps look-alike outside the package store matched a different executable.");
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
