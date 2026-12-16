namespace Clickloom.Core;

public sealed class SavedCircleTemplate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string? ApplicationPath { get; set; }
    public List<RingSlot> RingSlots { get; set; } = [];

    public SavedCircleTemplate DeepClone() => new()
    {
        Id = Id, Name = Name, ApplicationPath = ApplicationPath, RingSlots = RingSlots.Select(slot => slot.DeepClone()).ToList()
    };
}

public static class CircleLibrary
{
    public const int MaximumTemplates = 64;

    public static SavedCircleTemplate SaveTemplate(AppSettings draft, string name, Guid sourceProfileId)
    {
        var source = draft.Profiles.FirstOrDefault(p => p.Id == sourceProfileId && p.DeviceKey is not null)
            ?? throw new InvalidOperationException("Select a saved mouse Circle.");
        if (draft.CircleTemplates.Count >= MaximumTemplates)
            throw new InvalidOperationException($"Save up to {MaximumTemplates} Circle templates.");
        name = name.Trim();
        if (name.Length is 0 or > 80) throw new ArgumentException("Enter a template name of 1–80 characters.");
        if (draft.CircleTemplates.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("A template already uses this name.");
        ValidateSlots(source.RingSlots);
        var template = new SavedCircleTemplate
        {
            Name = name, ApplicationPath = source.ApplicationPath, RingSlots = source.RingSlots.Select(s => s.DeepClone()).ToList()
        };
        draft.CircleTemplates.Add(template);
        return template;
    }

    public static void UpdateTemplate(AppSettings draft, Guid templateId, IReadOnlyList<RingSlot> slots)
    {
        var template = FindTemplate(draft, templateId);
        ValidateSlots(slots);
        var replacements = draft.Profiles.Where(p => p.CircleTemplateId == templateId)
            .Select(p => (Profile: p, Slots: ForMouse(draft, slots, p.DeviceKey!))).ToArray();
        template.RingSlots = slots.Select(s => s.DeepClone()).ToList();
        foreach (var replacement in replacements) replacement.Profile.RingSlots = replacement.Slots;
    }

    public static void Apply(AppSettings draft, IReadOnlyList<RingSlot> slots, Guid? templateId,
        IReadOnlyList<(string DeviceKey, string DeviceName)> targets, string? applicationPath)
    {
        if (targets.Count == 0) throw new ArgumentException("Select at least one mouse.");
        if (templateId is { } id) slots = FindTemplate(draft, id).RingSlots;
        ValidateSlots(slots);
        // Stage the whole selection so an invalid destination leaves every mouse untouched.
        var next = draft.DeepClone();
        foreach (var (key, name) in targets.DistinctBy(t => t.DeviceKey, StringComparer.Ordinal))
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            var general = next.Profiles.FirstOrDefault(p => p.DeviceKey == key && p.ApplicationPath is null);
            if (general is null)
            {
                general = ProfileResolver.CreateDeviceDefault(key, name, next.Profiles.First(p => p.DeviceKey is null && p.ApplicationPath is null).RingSlots);
                next.Profiles.Add(general);
            }
            var profile = general;
            if (applicationPath is not null)
            {
                profile = ApplicationCircleProfiles.GetOrCreate(next, key, applicationPath, Path.GetFileNameWithoutExtension(applicationPath));
            }
            profile.RingSlots = ForMouse(next, slots, key);
            profile.CircleTemplateId = templateId;
        }
        var errors = SettingsValidator.Validate(next);
        if (errors.Count != 0) throw new ArgumentException(string.Join(" ", errors));
        draft.Profiles = next.Profiles;
    }

    private static SavedCircleTemplate FindTemplate(AppSettings settings, Guid id) =>
        settings.CircleTemplates.FirstOrDefault(t => t.Id == id) ?? throw new InvalidOperationException("The saved template no longer exists.");

    private static void ValidateSlots(IReadOnlyList<RingSlot> slots)
    {
        var errors = new List<string>();
        SettingsValidator.ValidateLayout(slots, errors);
        if (errors.Count > 0) throw new ArgumentException(string.Join(" ", errors));
    }

    private static List<RingSlot> ForMouse(AppSettings settings, IReadOnlyList<RingSlot> slots, string key)
    {
        var copy = slots.Select(s => s.DeepClone()).ToList();
        RemapProfileLinks(copy);
        return copy;

        void RemapProfileLinks(IEnumerable<RingSlot> page)
        {
            foreach (var slot in page)
            {
                foreach (var action in new[] { slot.Action, slot.DecreaseAction, slot.IncreaseAction })
                {
                    if (action.Kind != ActionKind.SelectCircleProfile) continue;
                    var source = settings.Profiles.FirstOrDefault(p => p.Id == Guid.Parse(action.Arguments) && p.DeviceKey is not null)
                        ?? throw new InvalidOperationException($"Choose a valid profile for “{slot.Name}” before applying this Circle.");
                    var destination = settings.Profiles.FirstOrDefault(p => p.DeviceKey == key
                        && ProfileResolver.SameApplication(p.ApplicationPath, source.ApplicationPath))
                        ?? throw new InvalidOperationException($"Create the “{source.Name}” Circle on the destination mouse before applying this template.");
                    action.Arguments = destination.Id.ToString();
                }
                if (slot.Children.Count > 0) RemapProfileLinks(slot.Children);
            }
        }
    }
}
