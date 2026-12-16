namespace Clickloom.Core;

public static class ProfileResolver
{
    public static bool SameApplication(string? first, string? second) => BrowserCircles.SameApplication(first, second)
        || (PackagedTeamsIdentity(first) is { } identity
            && string.Equals(identity, PackagedTeamsIdentity(second), StringComparison.OrdinalIgnoreCase));

    // A Teams MSIX update changes the version segment while retaining the store, architecture and publisher.
    private static string? PackagedTeamsIdentity(string? path)
    {
        if (path?.EndsWith(@"\ms-teams.exe", StringComparison.OrdinalIgnoreCase) != true) return null;
        var package = Path.GetDirectoryName(path);
        if (Path.GetFileName(package)?.Split('_') is not [var name, var version, var architecture, "", var publisher]
            || !string.Equals(name, "MSTeams", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(publisher, "8wekyb3d8bbwe", StringComparison.OrdinalIgnoreCase)
            || architecture.ToLowerInvariant() is not ("x86" or "x64" or "arm64" or "neutral")
            || !Version.TryParse(version, out var parsed) || parsed.Revision < 0) return null;

        var store = Path.GetDirectoryName(package);
        if (store is null || Path.GetPathRoot(store) is not { Length: 3 } drive) return null;
        if (!string.Equals(store, Path.Combine(drive, "Program Files", "WindowsApps"), StringComparison.OrdinalIgnoreCase)
            && !string.Equals(store, Path.Combine(drive, "WindowsApps"), StringComparison.OrdinalIgnoreCase)) return null;
        return Path.Combine(store, architecture);
    }

    public static MappingProfile? FindApplication(IEnumerable<MappingProfile> profiles, string? path)
    {
        if (path is null) return null;
        MappingProfile? matchingInstall = null;
        foreach (var profile in profiles)
        {
            if (string.Equals(profile.ApplicationPath, path, StringComparison.OrdinalIgnoreCase)) return profile;
            if (matchingInstall is null && SameApplication(profile.ApplicationPath, path)) matchingInstall = profile;
        }
        return matchingInstall;
    }

    public static MappingProfile? ResolveCircle(AppSettings settings, string? foregroundExecutable, string? deviceKey)
    {
        if (string.IsNullOrWhiteSpace(deviceKey)) return null;
        var profiles = settings.Profiles.Where(p => p.DeviceKey == deviceKey).ToArray();
        var general = profiles.FirstOrDefault(p => p.ApplicationPath is null);
        if (general is null) return null;
        if (general.CircleAutoSwitch ?? general.AutoSwitchApplications ?? settings.AutoSwitchProfiles)
            return FindApplication(profiles, foregroundExecutable) ?? general;
        return profiles.FirstOrDefault(p => p.Id == general.ManualCircleProfileId) ?? general;
    }

    public static InputAction ResolveDeviceBinding(AppSettings settings, MappingProfile profile, MouseControl control)
    {
        var action = profile.Bindings.FirstOrDefault(b => b.Input == control)?.Action ?? new();
        if (action.Kind == ActionKind.Passthrough && profile.ApplicationPath is not null && profile.InheritCircleTrigger)
        {
            var general = settings.Profiles.FirstOrDefault(p => p.DeviceKey == profile.DeviceKey && p.ApplicationPath is null);
            if (general?.Bindings.FirstOrDefault(b => b.Input == control)?.Action is { Kind: ActionKind.Ring } trigger)
                return trigger;
        }
        return action;
    }

    // Source identity is mandatory. Editor selection and shared legacy profiles never route device input.
    public static MappingProfile? ResolveDeviceInput(AppSettings settings, string? executable, string? deviceKey)
    {
        var mapping = ResolveDeviceOnly(settings, executable, deviceKey);
        if (mapping is null) return null;
        var effective = mapping.DeepClone();
        effective.Bindings = Enum.GetValues<MouseControl>().Select(c => new ButtonBinding { Input = c, Action = ResolveDeviceBinding(settings, mapping, c).DeepClone() }).ToList();
        var circle = ResolveCircle(settings, executable, deviceKey) ?? mapping;
        effective.RingSlots = circle.RingSlots.Select(s => s.DeepClone()).ToList();
        effective.DirectionalCircle = circle.DirectionalCircle;
        return effective;
    }
    public static MappingProfile? ResolveDeviceOnly(AppSettings settings, string? foregroundExecutable, string? deviceKey)
    {
        if (string.IsNullOrWhiteSpace(deviceKey)) return null;
        var profiles = settings.Profiles.Where(p => string.Equals(p.DeviceKey, deviceKey, StringComparison.Ordinal));
        var defaults = profiles.FirstOrDefault(p => p.ApplicationPath is null);
        if ((defaults?.AutoSwitchApplications ?? settings.AutoSwitchProfiles) && !string.IsNullOrWhiteSpace(foregroundExecutable))
        {
            var application = FindApplication(profiles, foregroundExecutable);
            if (application is not null) return application;
        }
        return defaults;
    }

    public static MappingProfile CreateDeviceDefault(string deviceKey, string deviceName, IEnumerable<RingSlot>? circle = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceKey);
        var profile = AppSettings.CreateDefault().Profiles[0];
        profile.Name = "Default"; profile.DeviceKey = deviceKey; profile.DeviceName = deviceName;
        profile.AutoSwitchApplications = true;
        if (circle is not null) profile.RingSlots = circle.Select(s => s.DeepClone()).ToList();
        return profile;
    }

    public static MappingProfile Resolve(AppSettings settings, string? foregroundExecutable, string? deviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var profiles = settings.Profiles ?? [];
        if (settings.AutoSwitchProfiles && !string.IsNullOrWhiteSpace(foregroundExecutable))
        {
            var deviceApplication = !string.IsNullOrWhiteSpace(deviceKey)
                ? FindApplication(profiles.Where(p => p is not null && p.DeviceKey == deviceKey), foregroundExecutable) : null;
            if (deviceApplication is not null) return deviceApplication;
            var application = FindApplication(profiles.Where(p => p is not null && p.DeviceKey is null), foregroundExecutable);
            if (application is not null) return application;
        }
        if (!string.IsNullOrWhiteSpace(deviceKey))
        {
            var deviceDefault = profiles.FirstOrDefault(profile => profile is not null && profile.ApplicationPath is null
                && string.Equals(profile.DeviceKey, deviceKey, StringComparison.Ordinal));
            if (deviceDefault is not null) return deviceDefault;
        }

        // An application-specific profile selected in the editor must not become a
        // system-wide fallback when a different executable has the foreground.
        return profiles.FirstOrDefault(profile => profile is not null
                   && profile.Id == settings.ActiveProfileId && profile.ApplicationPath is null && profile.DeviceKey is null)
               ?? profiles.FirstOrDefault(profile => profile is not null && profile.ApplicationPath is null && profile.DeviceKey is null)
               ?? AppSettings.CreateDefault().Profiles[0];
    }
}
