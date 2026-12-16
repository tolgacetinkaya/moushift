using Clickloom.Core;
using Clickloom.Windows;

if (args.Contains("--application-discovery"))
{
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
    var catalog = ApplicationCatalog.ScanAsync(timeout.Token).WaitAsync(timeout.Token).GetAwaiter().GetResult();
    Console.WriteLine($"Read-only app discovery: {catalog.Applications.Count} apps, {catalog.Applications.Count(a => a.CanSelect)} executable targets, partial={catalog.Partial}.");
    foreach (var group in catalog.Applications.GroupBy(a => a.Source)) Console.WriteLine($"{group.Key}: {group.Count()} ({group.Count(a => a.CanSelect)} selectable)");
    return catalog.Applications.Count > 0 ? 0 : 1;
}

if (args.Contains("--learning-registration-check"))
    return LearningRegistrationProbe.Run(args[Array.IndexOf(args, "--learning-registration-check") + 1]);

if (args.Contains("--hid-discovery"))
{
    var endpoints = HidInventory.Enumerate(out var diagnostics); var connections = MouseConnectionCatalog.Enumerate();
    foreach (string diagnostic in diagnostics) Console.WriteLine(diagnostic);
    Console.WriteLine($"Read-only HID discovery: {endpoints.Count} accessible collections across all vendors");
    foreach (var connection in connections.Where(c => !c.IsAuxiliary))
    { var matched = endpoints.Where(e => e.PhysicalKey.Equals(connection.Key, StringComparison.OrdinalIgnoreCase)).ToArray(); Console.WriteLine($"{connection.Name}: {matched.Length} associated collections, {matched.Sum(e => e.Buttons.Sum(c => c.Count))} declared usages"); }
    return 0;
}

if (args.Contains("--connections"))
{
    foreach (var device in MouseConnectionCatalog.Enumerate())
        Console.WriteLine($"{device.Name} | {device.Manufacturer} | {device.Transport} | {device.Status} | {device.DevicePaths.Length} interfaces | Battery: {(device.BatteryPercent is { } value ? value + "%" : "unavailable")}");
    return 0;
}

if (args.Contains("--validate-settings"))
{
    var loaded = new SettingsStore(args[Array.IndexOf(args, "--validate-settings") + 1]).Load();
    var errors = SettingsValidator.Validate(loaded.Settings);
    if (loaded.Warning is not null || errors.Count != 0) throw new InvalidOperationException(loaded.Warning ?? string.Join("; ", errors));
    Console.WriteLine("PASS recovered settings: " + loaded.Settings.Profiles.Count + " profiles, " + loaded.Settings.Profiles.Sum(p => p.Bindings.Count(b => b.Action.Kind != ActionKind.Passthrough)) + " assignments");
    return 0;
}

if (args.Contains("--trace-shortcuts")) return ShortcutTraceProbe.Run();

if (args.Contains("--native-shortcut")) return NativeShortcutProbe.Run();
if (args.Contains("--listen-mouse"))
{
    using var listener = new MouseRemappingService();
    listener.InputObserved += (_, input) =>
    {
        if (input is MouseControl.XButton1 or MouseControl.XButton2 or MouseControl.MiddleButton)
            Console.WriteLine($"MOUSE {input}: {listener.InputStatus}");
    };
    listener.Start();
    Console.WriteLine("READY: 45s read-only side/middle-button observation; remapping disabled; no ordinary keyboard text recorded.");
    Thread.Sleep(45000);
    Console.WriteLine("DONE"); return 0;
}

if (args.Contains("--hid-inventory"))
{
    foreach (var endpoint in HidInventory.Enumerate())
        Console.WriteLine($"{endpoint.Vendor:X4}:{endpoint.ProductId:X4} {endpoint.Product} usage={endpoint.UsagePage:X4}:{endpoint.Usage:X4} input={endpoint.InputLength} output={endpoint.OutputLength} feature={endpoint.FeatureLength}");
    return 0;
}

// These tests exercise the actual dispatch stamps and held-gesture ledger used
// by the native service, without starting hooks or injecting keyboard/mouse input.
var tests = new (string Name, Action Run)[]
{
    ("browser navigation launches only the active browser with its fixed destination", BrowserLaunchChecks),
    ("Grok uses the active browser without rewriting saved or custom links", GrokBrowserChecks),
    ("native Office commands reject unknown actions and stale targets", NativeOfficeGuards),
    ("application catalog rejects command lines and merges by executable identity", ApplicationCatalogChecks.Run),
    ("middle gate isolates Circle and native cycles for two mice", MiddleGateIsolation),
    ("middle gate preserves native holds across concurrent mice and pause", MiddleGateHolds),
    ("middle gate does not capture a cycle already in progress", MiddleGateActivation),
    ("middle gate cleans up disconnected sources and reset", MiddleGateCleanup),
    ("driverless button handoff blocks assigned edges, replays defaults and fails open per button", ButtonGateDelivery),
    ("only eligible side-button shortcuts replace native navigation", SideButtonReplacement),
    ("horizontal tilt resolves exact source, accumulates detents and coalesces repeats", RawCircleHorizontalWheel),
    ("driverless mouse actions resolve only for the assigned device and app", RawCircleIsolation),
    ("Apply starts idle assignments and respects pause", ApplyActivation),
    ("Mouse actions remembers intent across startup and route changes", RememberMouseActions),
    ("back and forward shortcuts resolve once per press for the assigned mouse and application", RawSideShortcuts),
    ("driverless Circle resolves application and manual Circle profiles", RawCircleProfiles),
    ("driverless Circle retains press ownership across pause and connection refresh", RawCircleLifecycle),
    ("Raw Input mouse packet ABI and unthrottled button transitions", RawCirclePackets),
    ("driverless availability cannot bypass startup and overlay owns only its own clicks", RawCircleAvailability),
    ("Raw Input before mouse hook cannot close its own Circle and reopening remains possible", RawCircleHookOrdering),
    ("generic descriptor parsing preserves vendor pages, report IDs and collections", GenericHidCapabilities),
    ("raw mouse learning decodes edges and horizontal wheel without movement", GenericRawLearning),
    ("keyboard learning excludes ordinary typing", KeyboardLearningPrivacy),
    ("learning survives registration arrivals and unrelated removals but stops on selected input removal", LearningNotifications),
    ("driver routes require one physical match and reject identical mouse ambiguity", PhysicalDeviceRoutes),
    ("connection inventory groups interfaces without claiming mouse power", ConnectionGrouping),
    ("Windows battery percentages validate ranges and never cross device identities", BatteryLevels),
    ("native INPUT ABI and event encoding", NativeLayout),
    ("service starts disarmed and cannot arm without hooks", DisarmedService),
    ("invalid settings cannot enable or reach native polling", InvalidSettings),
    ("disposal rejects subsequent service operations", Disposal),
    ("foreground and mapping generations reject pending actions", RoutingGeneration),
    ("routing identity tracks windows and settings without poll churn", RoutingIdentity),
    ("release survives profile switch but not emergency pause", ReleaseGeneration),
    ("newly enabled session cannot execute old work", EnableGeneration),
    ("passthrough down keeps passthrough up after a config change", PassthroughGesture),
    ("suppressed down keeps its action and up after pause", SuppressedGesture),
    ("repeated mouse down cannot replace held gesture", RepeatedMouseDown),
    ("unmatched up does not manufacture a gesture", UnknownRelease),
    ("unaccepted output prefix owns no keys", UnacceptedPrefix),
    ("Unicode odd prefix retains the matching release", UnicodePrefix),
    ("complete accepted key pairs retain no ownership", CompletePairs),
    ("partial shortcut releases only accepted keys in reverse order", ShortcutPrefix),
    ("partial cleanup retains unresolved output ownership", PartialCleanup),
    ("accepted mouse down retains matching button up", MousePrefix),
    ("emergency hotkey chooses F10 first and stops after success", EmergencyFirstAvailable),
    ("emergency hotkey falls back to the available key", EmergencyFallback),
    ("busy emergency hotkeys fail closed without a binding", EmergencyAllBusy),
    ("device packet rewrite preserves motion and unhandled edges", DevicePacket),
    ("device wheel suppression preserves the other axis", DeviceWheels),
    ("physical device gesture ownership is independent", DeviceGestures),
    ("missing optional driver library fails without installation", MissingDeviceLibrary),
    ("shortcut capture does not consume unrelated typing", CaptureIdle),
    ("focused Alt Tab capture consumes both modifier and key edges", CaptureAltTab),
    ("capture end retains only owned releases and repeats", CaptureEnd),
    ("preexisting modifiers are not adopted or released", CaptureExistingModifier),
    ("modifier changes update the currently held chord", CaptureModifierOrder),
    ("capture session replacement preserves physical ownership", CaptureReplace),
    ("escape cancels capture without leaking repeat or release", CaptureEscape),
    ("capture baseline releases and normalized modifier sides stay accurate", CaptureBaseline),
    ("side-button Alt Tab continues when focus returns to our app", OwnWindowSwitching),
    ("shortcut capture and ordinary editor buttons retain their protection", OwnWindowEditing),
    ("ring resolves commands and repeated adjustments without folder execution", RingActions),
    ("ring rejects changed foreground session and profile", RingDispatch),
    ("ring pointer consumption cannot leak a side-button click", RingPointer)
};
var failures = 0;
foreach (var (name, run) in tests)
{
    try { run(); Console.WriteLine($"PASS {name}"); }
    catch (Exception error) { failures++; Console.Error.WriteLine($"FAIL {name}: {error}"); }
}
Console.WriteLine($"{tests.Length - failures}/{tests.Length} passed; no hooks started or input injected.");
return failures == 0 ? 0 : 1;

static void ButtonGateDelivery()
{
    // Run the real Raw Input/hook handoff without starting the worker or injecting replay.
    using var service = new MouseRemappingService();
    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    var type = typeof(MouseRemappingService);
    var gates = (Dictionary<MouseControl, DriverlessButtonGate>)type.GetField("_buttonGates", flags)!.GetValue(service)!;
    var queue = (System.Collections.Concurrent.ConcurrentQueue<(MouseControl Control, bool Pressed, nint Target)>)
        type.GetField("_buttonReplays", flags)!.GetValue(service)!;
    var raw = type.GetMethod("RouteRawButton", flags)!;
    var hook = type.GetMethod("BlockNativeButton", flags)!;
    ButtonGateResult Raw(MouseControl control, string path, bool down, bool replace)
        => (ButtonGateResult)raw.Invoke(service, [control, path, down, replace, (nint)123])!;
    bool Hook(MouseControl control, bool down) => (bool)hook.Invoke(service, [control, down])!;
    foreach (var control in new[] { MouseControl.MiddleButton, MouseControl.XButton1, MouseControl.XButton2 })
    {
        gates[control].Request(true);
        Require(Raw(control, "mapped", true, true).Claimed && Hook(control, true), $"{control} leaked an assigned down.");
        Require(Raw(control, "default", true, false).NativePressed == true && Hook(control, true), $"{control} lost an unassigned down.");
        Require(Raw(control, "mapped", false, false).ReleasedClaim && Hook(control, false), $"{control} leaked the assigned up after focus changed.");
        Require(Raw(control, "default", false, true).NativePressed == false && Hook(control, false), $"{control} lost the unassigned up after a mapping change.");
        Require(queue.TryDequeue(out var down) && down == (control, true, (nint)123)
            && queue.TryDequeue(out var up) && up == (control, false, (nint)123) && queue.IsEmpty,
            $"{control} replayed assigned input or used the wrong native button.");
    }

    Raw(MouseControl.XButton2, "mapped", true, true);
    var elapsed = System.Diagnostics.Stopwatch.StartNew();
    Require(!Hook(MouseControl.XButton1, true), "A Forward edge or a stale Back edge was accepted as proof for a new Back press.");
    Require(!gates[MouseControl.XButton1].Capturing && service.LastError?.Contains("delivery is delayed") == true,
        "Missing source did not stop capture.");
    Require(elapsed.Elapsed < TimeSpan.FromSeconds(1), "Missing receiver blocked the hook indefinitely.");
}

static void SideButtonReplacement()
{
    var shortcut = new InputAction { Kind = ActionKind.Shortcut, Modifiers = KeyModifiers.Alt, KeyCode = 9 };
    foreach (var control in new[] { MouseControl.XButton1, MouseControl.XButton2 })
    {
        Require(RawCircleRouter.ReplacesNative(control, shortcut), $"{control} kept its original navigation alongside Alt+Tab.");
        Require(!RawCircleRouter.ReplacesNative(control, new InputAction())
            && !RawCircleRouter.ReplacesNative(control, new InputAction { Kind = ActionKind.Ring })
            && !RawCircleRouter.ReplacesNative(control, InputAction.CreateTaskViewAssignment()),
            $"{control} acquired native ownership for a previously pass-through assignment.");

        var gate = new DriverlessButtonGate();
        gate.Request(true);
        Require(gate.Hook(true) && gate.Raw("mouse", true, true).Claimed, $"{control} lost a hook-first press.");
        Require(gate.Hook(false) && gate.Raw("mouse", false, false).ReleasedClaim, $"{control} lost a hook-first release.");
    }
}

static void MiddleGateIsolation()
{
    var gate = new DriverlessButtonGate(); gate.Request(true);
    Require(gate.Capturing, "Neutral gate did not arm.");
    Require(gate.Raw("a", true, true) == new ButtonGateResult(true, null), "Assigned source did not choose Circle only.");
    Require(gate.Hook(true), "Assigned physical down leaked.");
    Require(gate.Raw("b", true, false) == new ButtonGateResult(false, true), "Other mouse lost native down.");
    Require(gate.Hook(true), "Replayed native down also passed through physically.");
    Require(gate.Raw("A", true, true) == default, "Repeated source down fired twice.");
    Require(gate.Raw("a", false, false) is { ReleasedClaim: true, Claimed: false, NativePressed: null } && gate.Hook(false),
        "Circle release leaked or released another mouse.");
    Require(gate.Raw("b", false, true) == new ButtonGateResult(false, false) && gate.Hook(false), "Native cycle changed with profile edits.");
    Require(gate.Raw("a", true, false).NativePressed == true && gate.Hook(true), "Changed assignment did not restore native input.");
    Require(gate.Raw("a", false, false).NativePressed == false && gate.Hook(false), "Restored native release lost.");
}

static void MiddleGateHolds()
{
    var gate = new DriverlessButtonGate(); gate.Request(true);
    Require(gate.Raw("a", true, false).NativePressed == true && gate.Hook(true), "First native hold lost.");
    Require(gate.Raw("b", true, false).NativePressed is null && gate.Hook(true), "Second owner duplicated native down.");
    gate.Request(false);
    Require(gate.Capturing, "Pause released ownership before physical release.");
    Require(gate.Raw("a", false, false).NativePressed is null && gate.Hook(false), "First owner released second owner.");
    Require(gate.Raw("b", false, false).NativePressed == false && gate.Hook(false), "Final owned up leaked.");
    Require(!gate.Capturing, "Pause did not stop after balanced release.");
    Require(gate.Raw("a", true, true) == default && !gate.Hook(true), "Paused Circle swallowed native input.");
    Require(gate.Raw("a", false, false) == default && !gate.Hook(false), "Paused up was captured.");
}

static void MiddleGateActivation()
{
    var gate = new DriverlessButtonGate();
    gate.Raw("a", true, false); Require(!gate.Hook(true), "Inactive down blocked.");
    gate.Request(true, true); Require(!gate.Capturing, "Armed halfway through a physical hold.");
    Require(gate.Raw("a", false, true) == default && !gate.Hook(false), "Bypass cycle was taken over.");
    gate.Request(true); Require(gate.Capturing, "Could not arm after release.");
    Require(gate.Hook(true), "Hook-before-raw down was not blocked while capturing.");
    Require(gate.Raw("a", true, false).NativePressed == true, "Late raw down was lost.");
    gate.Request(false); Require(gate.Hook(false), "Hook-before-raw up leaked.");
    Require(gate.Raw("a", false, false).NativePressed == false && !gate.Capturing, "Late raw release did not drain pause.");
}

static void MiddleGateCleanup()
{
    var gate = new DriverlessButtonGate(); gate.Request(true);
    gate.Raw("a", true, false); gate.Hook(true);
    gate.Raw("b", true, true); gate.Hook(true);
    Require(!gate.RemoveSources(new HashSet<string>(["a", "b", "c"], StringComparer.OrdinalIgnoreCase)), "Unrelated arrival released native hold.");
    Require(!gate.RemoveSources(new HashSet<string>(["a"], StringComparer.OrdinalIgnoreCase)), "Removing Circle owner released native mouse.");
    Require(gate.RemoveSources(new HashSet<string>()), "Disconnect did not request native release.");
    gate.Reset(); Require(!gate.Capturing && !gate.Hook(false), "Reset left suppression active.");
    gate.Request(true); Require(gate.Raw("a", true, true).Claimed && gate.Hook(true), "Reconnect retained old cycle.");
}

static void RawCircleHorizontalWheel()
{
    Require(RawMouseActivity.DecodeHorizontalWheel(0x800, 120) == 120, "Right delta lost.");
    Require(RawMouseActivity.DecodeHorizontalWheel(0x800, unchecked((ushort)-120)) == -120, "Signed left delta lost.");
    Require(RawMouseActivity.DecodeHorizontalWheel(0x400, 120) is null && RawMouseActivity.DecodeHorizontalWheel(0x800, 0) is null, "Vertical or zero packet became horizontal tilt.");
    var settings = AppSettings.CreateDefault();
    var profile = ProfileResolver.CreateDeviceDefault("a", "A");
    foreach (var input in new[] { MouseControl.WheelLeft, MouseControl.WheelRight })
        profile.Bindings.Single(b => b.Input == input).Action = new() { Kind = ActionKind.Ring };
    settings.Profiles.Add(profile);
    var app = profile.DeepClone(); app.Id = Guid.NewGuid(); app.ApplicationPath = @"C:\test\editor.exe";
    app.Bindings.Single(b => b.Input == MouseControl.WheelLeft).Action = new() { Kind = ActionKind.Disabled };
    settings.Profiles.Add(app);
    var router = new RawCircleRouter();
    var connection = new MouseConnection("a", "A", "TEST", "USB", true, false, ["path"]);
    router.Update([connection, connection with { Key = "b", DevicePaths = ["other"] }]);
    Require(router.Wheel(settings, "unknown", 120, true, null, 0) is null, "Unknown source triggered.");
    Require(router.Wheel(settings, "other", 120, true, null, 0) is null, "Another mouse inherited tilt assignment.");
    Require(router.Wheel(settings, "path", 60, true, null, 0) is null, "Fractional wheel packet triggered early.");
    Require(router.Wheel(settings, "PATH", 60, true, null, 10)?.Id == profile.Id, "Accumulated right tilt failed.");
    Require(router.Wheel(settings, "path", 120, true, null, 80) is null, "Held tilt repeated.");
    Require(router.Wheel(settings, "path", -120, true, null, 100)?.Id == profile.Id, "Opposite direction lost.");
    Require(router.Wheel(settings, "path", -120, true, app.ApplicationPath, 500) is null, "Disabled application override ignored.");
    Require(router.Wheel(settings, "path", 60, true, null, 900) is null, "Fractional input triggered.");
    Require(router.Wheel(settings, "path", 60, true, app.ApplicationPath, 910) is null, "Partial gesture crossed foreground scope.");
    Require(router.Wheel(settings, "path", 120, false, null, 1400) is null, "Paused input triggered.");
    Require(router.Wheel(settings, "path", 120, true, null, 1410) is null, "Enable mid-gesture triggered.");
    Require(router.Wheel(settings, "path", 120, true, null, 1800) is not null, "Fresh tilt did not reopen.");
    router.Update([connection, connection with { Key = "b", DevicePaths = ["other"] }, connection with { Key = "c", DevicePaths = ["third"] }]);
    Require(router.Wheel(settings, "path", 120, true, null, 1810) is null, "Unrelated device arrival reset held tilt.");
    router.Update([connection]);
    Require(router.Wheel(settings, "path", 120, true, null, 1820) is null, "Unrelated device removal reset held tilt.");
    router.Update([]);
    Require(router.Wheel(settings, "path", 120, true, null, 2200) is null, "Removed source triggered.");
    router.Update([connection]);
    Require(router.Wheel(settings, "path", 120, true, null, 2210) is not null, "Reconnect retained stale burst.");
    Require(RingActionSelection.ForwardOriginalWheel(true, true), "Tilt hook can close its own raw-triggered Circle.");
    Require(!RingActionSelection.ForwardOriginalWheel(true, false) && !RingActionSelection.ForwardOriginalWheel(false, true), "Wheel ownership changed outside driverless tilt.");
}

static void RawCircleIsolation()
{
    var settings = AppSettings.CreateDefault();
    settings.Profiles[0].Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action = new() { Kind = ActionKind.Ring };
    var corsair = ProfileResolver.CreateDeviceDefault("corsair", "Corsair");
    corsair.Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action = new() { Kind = ActionKind.Ring };
    corsair.RingSlots[0].Name = "Corsair action";
    corsair.Bindings.Single(b => b.Input == MouseControl.LeftButton).Action = new() { Kind = ActionKind.Shortcut, KeyCode = 9, Modifiers = KeyModifiers.Alt };
    corsair.Bindings.Single(b => b.Input == MouseControl.RightButton).Action = new() { Kind = ActionKind.Shortcut, KeyCode = 9, Modifiers = KeyModifiers.Windows };
    var other = ProfileResolver.CreateDeviceDefault("other", "Other mouse");
    settings.Profiles.AddRange([corsair, other]);
    var app = ApplicationCircleProfiles.GetOrCreate(settings, "corsair", @"C:\Apps\editor.exe", "Editor");
    app.Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action = InputAction.CreateTaskViewAssignment();
    var router = new RawCircleRouter();
    router.Update([new("corsair", "Corsair", "TEST", "USB", true, false, ["path:a"]), new("other", "Same VID/PID mouse", "TEST", "USB", true, false, ["path:b"])]);
    Require(router.Press(settings, "path:b", MouseControl.MiddleButton, true, true, null) is null, "An unassigned mouse inherited another mouse/shared Circle.");
    Require(router.Press(settings, "unknown", MouseControl.MiddleButton, true, true, null) is null, "Unknown source used a last-active mouse.");
    Require(router.Press(settings, "path:a", MouseControl.LeftButton, true, true, null) is null, "A side-button shortcut was enabled for left clicks.");
    Require(router.Press(settings, "path:a", MouseControl.RightButton, true, true, null) is null, "A plain Win+Tab shortcut opted into driverless Task View on right click.");
    var result = router.Press(settings, "PATH:A", MouseControl.MiddleButton, true, true, null);
    Require(result?.DeviceKey == "corsair" && result.RingSlots[0].Name == "Corsair action", "Exact source did not resolve its Circle.");
    result!.RingSlots[0].Name = "Detached";
    Require(corsair.RingSlots[0].Name == "Corsair action", "Runtime modified stored Circle data.");

    router.Press(settings, "path:a", MouseControl.MiddleButton, false, true, null);
    var direct = router.Press(settings, "path:a", MouseControl.MiddleButton, true, true, app.ApplicationPath);
    Require(direct?.Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action.IsTaskViewAssignment == true,
        "The app-specific Task View assignment did not replace the default Circle trigger.");
    Require(router.Press(settings, "path:a", MouseControl.MiddleButton, true, true, app.ApplicationPath) is null,
        "A held button repeated Task View.");
    router.Press(settings, "path:b", MouseControl.MiddleButton, false, true, null);
    Require(router.Press(settings, "path:b", MouseControl.MiddleButton, true, true, app.ApplicationPath) is null,
        "Task View crossed mouse identities.");
}

static void ApplyActivation()
{
    var state = new AssignmentActivation();
    Require(!state.IsEnabled && state.Enable(onlyFromStartup: true), "Apply could not start idle assignments.");
    Require(state.Pause() && !state.Enable(onlyFromStartup: true) && !state.IsEnabled, "Apply overrode pause.");
    Require(state.Enable(onlyFromStartup: false) && state.IsEnabled, "Explicit resume did not rearm.");
    var stoppedBeforeFirstApply = new AssignmentActivation();
    stoppedBeforeFirstApply.Pause();
    Require(!stoppedBeforeFirstApply.Enable(onlyFromStartup: true), "Emergency pause while idle was lost.");
}

static void RememberMouseActions()
{
    var on = new AssignmentActivation(true);
    Require(on.IsWaiting && !on.IsEnabled && on.Preference == true, "Saved On ran before a source was ready.");
    Require(on.Enable(true) && on.Suspend() && on.IsWaiting && on.Preference == true, "Disconnect lost On.");
    Require(on.Enable(true) && on.IsEnabled, "Reconnect did not restore On.");
    on.Suspend();
    on.Pause();
    Require(!on.Enable(true) && on.Preference == false, "Delayed activation overrode emergency Off.");
    var off = new AssignmentActivation(on.Preference);
    Require(!off.Enable(true) && !off.IsWaiting, "Apply ignored saved Off.");
    off.RequestOn();
    Require(off.IsWaiting && off.Enable(true), "Switch could not reactivate saved Off.");
}

static void RawSideShortcuts()
{
    var settings = AppSettings.CreateDefault();
    var mouse = ProfileResolver.CreateDeviceDefault("a", "A");
    mouse.Bindings.Single(b => b.Input == MouseControl.XButton1).Action = new() { Kind = ActionKind.Shortcut, Modifiers = KeyModifiers.Alt, KeyCode = 9 };
    settings.Profiles.Add(mouse);
    settings.Profiles.Add(ProfileResolver.CreateDeviceDefault("b", "B"));
    var app = ApplicationCircleProfiles.GetOrCreate(settings, "a", @"C:\Apps\editor.exe", "Editor");
    app.Bindings.Single(b => b.Input == MouseControl.XButton2).Action = new() { Kind = ActionKind.Shortcut, Modifiers = KeyModifiers.Control, KeyCode = 0x46 };
    var router = new RawCircleRouter();
    router.Update([new("a", "A", "TEST", "USB", false, false, ["path:a"]), new("b", "B", "TEST", "USB", false, false, ["path:b"])]);
    InputAction? Edge(string path, MouseControl button, bool down = true, string? foreground = null, bool enabled = true)
        => router.Press(settings, path, button, down, enabled, foreground)?.Bindings.Single(b => b.Input == button).Action;

    var back = MouseControl.XButton1;
    var forward = MouseControl.XButton2;
    Require(Edge("path:b", back) is null && Edge("unknown", back) is null, "Another or unknown mouse acquired Alt+Tab.");
    Require(Edge("path:a", back) is { Kind: ActionKind.Shortcut, Modifiers: KeyModifiers.Alt, KeyCode: 9 }, "Back did not resolve to Alt+Tab.");
    Require(Edge("path:a", back, foreground: app.ApplicationPath) is null, "A focus change while holding Back repeated the shortcut.");
    Require(Edge("path:a", back, down: false) is null && Edge("path:a", back)?.Modifiers == KeyModifiers.Alt, "A release repeated the action or failed to rearm Back.");
    Require(Edge("path:a", forward) is null, "An application-only Forward assignment leaked into the default profile.");
    Edge("path:a", forward, down: false);
    Require(Edge("path:a", forward, foreground: app.ApplicationPath, enabled: false) is null, "Paused input executed Forward.");
    Require(Edge("path:a", forward, foreground: app.ApplicationPath) is null, "Re-enabling while held executed Forward.");
    Edge("path:a", forward, down: false);
    Require(Edge("path:a", forward, foreground: app.ApplicationPath) is { Kind: ActionKind.Shortcut, Modifiers: KeyModifiers.Control, KeyCode: 0x46 },
        "Forward did not use the foreground application's shortcut.");
}

static void RawCircleProfiles()
{
    var settings = AppSettings.CreateDefault(); var general = ProfileResolver.CreateDeviceDefault("a", "A");
    general.Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action = new() { Kind = ActionKind.Ring };
    var app = general.DeepClone(); app.Id = Guid.NewGuid(); app.ApplicationPath = @"C:\test\editor.exe";
    app.Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action = new(); app.RingSlots[0].Name = "App action";
    settings.Profiles.AddRange([general, app]);
    var router = new RawCircleRouter(); router.Update([new("a", "A", "TEST", "USB", false, false, ["path"])]);
    var resolved = router.Press(settings, "path", MouseControl.MiddleButton, true, true, app.ApplicationPath);
    Require(resolved?.Id == app.Id && resolved.RingSlots[0].Name == "App action", "App-specific Circle or inherited trigger failed.");
    router.Press(settings, "path", MouseControl.MiddleButton, false, true, null);
    general.CircleAutoSwitch = false; general.ManualCircleProfileId = app.Id;
    resolved = router.Press(settings, "path", MouseControl.MiddleButton, true, true, @"C:\test\other.exe");
    Require(resolved?.Id == general.Id && resolved.RingSlots[0].Name == "App action", "Manual Circle selection changed the device's button routing.");
    router.Press(settings, "path", MouseControl.MiddleButton, false, true, null);
    app.Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action = new() { Kind = ActionKind.Disabled };
    Require(router.Press(settings, "path", MouseControl.MiddleButton, true, true, app.ApplicationPath) is null, "An explicit application override was ignored.");
}

static void RawCircleLifecycle()
{
    var settings = AppSettings.CreateDefault(); var profile = ProfileResolver.CreateDeviceDefault("a", "A");
    profile.Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action = new() { Kind = ActionKind.Ring }; settings.Profiles.Add(profile);
    var a = new MouseConnection("a", "A", "TEST", "USB", true, false, ["path"]);
    var router = new RawCircleRouter(); Require(router.Update([a]), "Initial route was not added.");
    Require(router.Press(settings, "path", MouseControl.MiddleButton, true, false, null) is null, "Paused Circle triggered.");
    Require(!router.Update([a]), "Unchanged polling reset input ownership.");
    Require(router.Press(settings, "path", MouseControl.MiddleButton, true, true, null) is null, "Enabling while held synthesized a new press.");
    router.Press(settings, "path", MouseControl.MiddleButton, false, true, null);
    Require(router.Press(settings, "path", MouseControl.MiddleButton, true, true, null) is not null, "Fresh press was lost.");
    Require(router.Press(settings, "path", MouseControl.MiddleButton, true, true, null) is null, "Held repeat opened another Circle.");
    router.Update([]); Require(router.Press(settings, "path", MouseControl.MiddleButton, true, true, null) is null, "Disconnected source triggered.");
    router.Update([a]); Require(router.Press(settings, "path", MouseControl.MiddleButton, true, true, null) is not null, "Reconnect retained a stale held press.");
    router.Update([a, a with { Key = "ambiguous" }]);
    Require(router.Count == 0 && router.Press(settings, "path", MouseControl.MiddleButton, true, true, null) is null, "Ambiguous source was guessed.");
    router.Update([a with { IsAuxiliary = true }]); Require(router.Count == 0, "A virtual/additional source became a mouse trigger.");
}

static void RawCirclePackets()
{
    Require(System.Runtime.InteropServices.Marshal.SizeOf<RawMouseActivity.RawMousePayload>() == 24
        && System.Runtime.InteropServices.Marshal.OffsetOf<RawMouseActivity.RawMousePayload>(nameof(RawMouseActivity.RawMousePayload.ButtonFlags)).ToInt32() == 4
        && System.Runtime.InteropServices.Marshal.OffsetOf<RawMouseActivity.RawMousePayload>(nameof(RawMouseActivity.RawMousePayload.ExtraInfo)).ToInt32() == 20
        && System.Runtime.InteropServices.Marshal.SizeOf<RawMouseActivity.RawMousePacket>() == 24 + 8 + 2 * IntPtr.Size, "Native Raw Input packet layout mismatch.");
    Require(RawMouseActivity.DecodeButtons(0).Count == 0 && RawMouseActivity.DecodeButtons(0xC00).Count == 0, "Movement/wheel became a button press.");
    var transitions = RawMouseActivity.DecodeButtons(0x10 | 0x20 | 0x40);
    Require(transitions.SequenceEqual(new[] { (MouseControl.MiddleButton, true), (MouseControl.MiddleButton, false), (MouseControl.XButton1, true) }), "Packet lost button edges or changed side-button names.");
    Require(RawMouseActivity.DecodeButtons(0x10).Count == 1 && RawMouseActivity.DecodeButtons(0x20).Count == 1, "Consecutive input packets were throttled.");
}

static void RawCircleAvailability()
{
    using var service = new MouseRemappingService();
    service.UpdateDeviceInventory([new("a", "A", "TEST", "USB", false, false, ["path"])]);
    Require(!service.CanEnable, "Inventory alone armed input without registration.");
    service.SetRawInputAvailable(true); Require(service.CanEnable && service.CanTriggerCircleForDevice("a") && !service.CanTriggerCircleForDevice("b"), "Registered source was not isolated.");
    Throws<InvalidOperationException>(() => service.SetEnabled(true), "Raw registration bypassed service startup/emergency protection.");
    service.ObserveRawMouseButton(new("path", MouseControl.MiddleButton, true));
    Require(!service.IsRingOpen && service.DriverlessCircleTriggerCount == 0, "Stopped service opened Circle.");
    service.SetRawInputAvailable(false); Require(!service.CanEnable, "Lost Raw Input still allowed activation.");
    Require(RingActionSelection.OwnPointer(MouseControl.LeftButton, true, true)
        && !RingActionSelection.OwnPointer(MouseControl.LeftButton, false, true)
        && !RingActionSelection.OwnPointer(MouseControl.MiddleButton, true, true)
        && !RingActionSelection.OwnPointer(MouseControl.XButton1, false, true), "Driverless overlay swallowed unrelated original buttons.");
}

static void RawCircleHookOrdering()
{
    var settings = AppSettings.CreateDefault(); var profile = ProfileResolver.CreateDeviceDefault("corsair", "Corsair");
    profile.Bindings.Single(b => b.Input == MouseControl.MiddleButton).Action = new() { Kind = ActionKind.Ring };
    settings.Profiles.Add(profile); var router = new RawCircleRouter();
    router.Update([new("corsair", "Corsair", "TEST", "USB", true, false, ["corsair:path"])]);
    // Replay the native trace: Raw DOWN, Circle opened, then the same WH_MOUSE_LL DOWN.
    var opened = router.Press(settings, "corsair:path", MouseControl.MiddleButton, true, true, null);
    Require(opened?.DeviceKey == "corsair", "Source-identified Circle did not open.");
    Require(RingActionSelection.ForwardOriginalButton(true, MouseControl.MiddleButton), "The opening middle-button hook event dismissed its own Circle.");
    router.Press(settings, "corsair:path", MouseControl.MiddleButton, false, true, null);
    // Already-open Circle does not queue another open, and its native trigger is still forwarded.
    Require(router.Press(settings, "corsair:path", MouseControl.MiddleButton, true, false, null) is null
        && RingActionSelection.ForwardOriginalButton(true, MouseControl.MiddleButton), "A second trigger consumed original input or reopened an existing Circle.");
    router.Press(settings, "corsair:path", MouseControl.MiddleButton, false, false, null);
    // After the user closes it with an outside left click, a new physical middle press must work.
    Require(!RingActionSelection.ForwardOriginalButton(true, MouseControl.LeftButton)
        && !RingActionSelection.OwnPointer(MouseControl.LeftButton, false, true), "Outside left-click dismissal was lost.");
    Require(router.Press(settings, "corsair:path", MouseControl.MiddleButton, true, true, null)?.DeviceKey == "corsair", "Circle could not reopen after closing.");
    Require(RingActionSelection.ForwardOriginalButton(true, MouseControl.XButton1)
        && !RingActionSelection.ForwardOriginalButton(false, MouseControl.MiddleButton), "Driverless fix changed exclusive behavior or swallowed another original button.");
}

static void LearningNotifications()
{
    var connection = new MouseConnection("mouse:a", "A", "Test", "USB", true, false, ["selected:mouse"]);
    var statuses = new List<string>();
    using var capture = new HidInputCapture(0, connection, [], _ => { }, statuses.Add);
    capture.DeviceChanged(1, 100, "selected:mouse");
    capture.DeviceChanged(1, 200, "extra:collection");
    capture.DeviceChanged(2, 200, "other:mouse");
    capture.DeviceChanged(2, 300, null);
    if (capture.IsDisposed || statuses.Count != 0) throw new Exception("Registration or unrelated notifications terminated learning.");
    capture.DeviceChanged(2, 100, "SELECTED:MOUSE");
    if (!capture.IsDisposed || capture.StopReason is null || statuses.Count != 1)
        throw new Exception("Removing the selected input did not stop capture with a useful retry message.");
    capture.DeviceChanged(2, 100, "selected:mouse");
    if (statuses.Count != 1) throw new Exception("Disposed capture reported the same removal again.");
}

static void BatteryLevels()
{
    if (MouseConnectionCatalog.DecodeBattery(3, [0]) != 0 || MouseConnectionCatalog.DecodeBattery(3, [100]) != 100
        || MouseConnectionCatalog.DecodeBattery(3, [101]) is not null || MouseConnectionCatalog.DecodeBattery(7, [60]) is not null
        || MouseConnectionCatalog.DecodeBattery(3, []) is not null || MouseConnectionCatalog.DecodeBattery(3, [60, 0]) is not null)
        throw new Exception("Unknown, malformed or differently typed battery values became a percentage.");
    var inputs = new[] { new MouseDeviceInfo("A", "a:1", "", "", 5), new MouseDeviceInfo("A", "a:2", "", "", 5), new MouseDeviceInfo("B", "b:1", "", "", 5) };
    var known = MouseConnectionCatalog.Build(inputs, d => d.DevicePath.StartsWith("a:") ? new("a", "A", "Bluetooth", false, 60) : new("b", "B", "USB", false));
    if (known.Single(d => d.Key == "a").BatteryPercent != 60 || known.Single(d => d.Key == "b").BatteryPercent is not null)
        throw new Exception("A battery reading was lost or copied to a different mouse.");
    var conflict = MouseConnectionCatalog.Build(inputs, d => d.DevicePath switch
    { "a:1" => new("a", "A", "Bluetooth", false, 60), "a:2" => new("a", "A", "Bluetooth", false, 70), _ => new("b", "B", "USB", false, 255) });
    if (conflict.Any(d => d.BatteryPercent is not null)) throw new Exception("Conflicting or invalid readings were displayed as known battery levels.");
}

static void ConnectionGrouping()
{
    var inputs = new[] {
        new MouseDeviceInfo("generic", "razer-one", "1532", "00A4", 5),
        new MouseDeviceInfo("generic", "razer-two", "1532", "00A4", 5),
        new MouseDeviceInfo("generic", "virtual", "", "", 5),
        new MouseDeviceInfo("generic", "other-mouse", "1B1C", "2B0E", 5) };
    var devices = MouseConnectionCatalog.Build(inputs, d => d.DevicePath switch {
        "virtual" => new("virtual", "Virtual mouse", "Windows", true),
        "other-mouse" => new("corsair", "Corsair mouse", "USB", false),
        _ => new("razer", "Razer Mouse Dock Pro", "USB", false) });
    if (devices.Count != 3 || devices.Single(d => d.Key == "razer").DevicePaths.Length != 2)
        throw new Exception("Multiple interfaces were counted as multiple physical devices.");
    var receiver = devices.Single(d => d.Key == "razer");
    if (!receiver.IsReceiver || !receiver.Status.Contains("receiver connected") || !receiver.Status.Contains("unconfirmed") || devices[^1].Key != "virtual"
        || devices.Single(d => d.Key == "corsair").IsReceiver)
        throw new Exception("Receiver presence was confused with mouse power or a physical input.");
    Require(receiver.Name == "Razer Mouse Dock Pro" && receiver.DisplayName == "Razer mouse"
        && (receiver with { Name = "CORSAIR DARK CORE RGB PRO Gaming Dongle", Manufacturer = "Corsair" }).DisplayName == "CORSAIR DARK CORE RGB PRO"
        && devices.Single(d => d.Key == "corsair").DisplayName == "Corsair mouse"
        && devices.Single(d => d.Key == "virtual").DisplayName == "Virtual mouse",
        "Mouse cards should distinguish a receiver from a directly reported mouse.");
    var mouseInterfaces = inputs.Take(2).ToArray();
    var named = MouseConnectionCatalog.Build(mouseInterfaces, d => new("razer", "Razer Mouse Dock Pro", "USB", false,
        MouseModelName: d.DevicePath == "razer-one" ? "Razer Test Model" : null)).Single();
    Require(named.Key == receiver.Key && named.Name == receiver.Name && named.DisplayName == "Razer Test Model",
        "A reported mouse model should label the existing receiver connection without changing its identity.");
    var ambiguous = MouseConnectionCatalog.Build(mouseInterfaces, d => new("razer", "Razer Mouse Dock Pro", "USB", false,
        MouseModelName: d.DevicePath)).Single();
    Require(ambiguous.DisplayName == receiver.DisplayName, "Conflicting interface names should keep the generic mouse label.");
    if (MouseConnectionCatalog.Build([], _ => throw new Exception()).Count != 0)
        throw new Exception("An unplugged mouse remained in the inventory.");
}

static void PhysicalDeviceRoutes()
{
    var a = new MouseConnection("a", "Razer", "Razer", "USB", true, false, [@"\\?\HID#VID_1532&PID_00A4&MI_00#a", @"\\?\HID#VID_1532&PID_00A4&MI_01#a"]);
    var b = new MouseConnection("b", "Corsair", "Corsair", "USB", true, false, [@"\\?\HID#VID_1B1C&PID_1B81&MI_00#b"]);
    var sources = new[] { new DeviceSourceInfo("source-a", "A", @"HID\VID_1532&PID_00A4&REV_0100&MI_00", false), new DeviceSourceInfo("source-a2", "A extra", @"HID\VID_1532&PID_00A4&MI_01", false), new DeviceSourceInfo("source-b", "B", @"HID\VID_1B1C&PID_1B81&MI_00", false), new DeviceSourceInfo("missing", "Missing", @"HID\VID_1532&PID_00A4&MI_02", false) };
    var routes = DeviceRouteTable.Build(sources, [a, b]);
    Require(routes.Count == 3 && routes.PhysicalKey("source-a") == "a" && routes.PhysicalKey("source-a2") == "a" && routes.PhysicalKey("source-b") == "b" && routes.PhysicalKey("missing") is null, "Physical routes crossed mice or ignored interfaces.");
    var identical = a with { Key = "another-a", DevicePaths = [@"\\?\HID#VID_1532&PID_00A4&MI_00#other"] };
    var ambiguous = DeviceRouteTable.Build(sources, [a, identical, b]);
    Require(ambiguous.PhysicalKey("source-a") is null && ambiguous.PhysicalKey("source-b") == "b", "Identical device ambiguity selected a random mouse.");
    Require(DeviceRouteTable.Build(sources, []).Count == 0 && routes.SameAs(DeviceRouteTable.Build(sources, [b, a])), "Refresh order changed routing or removed devices kept routes.");
}

static void NativeLayout()
{
    var errors = NativeDiagnostics.SelfCheck();
    Require(errors.Count == 0, string.Join(Environment.NewLine, errors));
}

static void DisarmedService()
{
    using var service = new MouseRemappingService();
    Require(!service.IsRunning && !service.IsEnabled, "Construction must never remap input.");
    Throws<InvalidOperationException>(() => service.SetEnabled(true), "Arming succeeded without the hook/emergency hotkey.");
    Require(!service.IsEnabled, "Failed arming enabled the service.");
}

static void InvalidSettings()
{
    using var service = new MouseRemappingService();
    var invalid = AppSettings.CreateDefault();
    invalid.Profiles[0].AuxiliaryKeys.Add(new AuxiliaryKeyBinding { VirtualKey = 0x7B });
    Throws<ArgumentException>(() => service.ApplySettings(invalid), "Unsupported auxiliary input reached runtime.");
    Throws<ArgumentNullException>(() => service.ApplySettings(null!), "Null settings accepted.");
    Require(!service.IsRunning && !service.IsEnabled, "Rejected settings changed runtime state.");
}

static void Disposal()
{
    var service = new MouseRemappingService();
    service.Dispose();
    service.Dispose();
    Throws<ObjectDisposedException>(() => service.SetEnabled(false), "Disposed service accepted enable-state changes.");
    Throws<ObjectDisposedException>(() => service.ApplySettings(AppSettings.CreateDefault()), "Disposed service accepted settings.");
    Require(!service.IsRunning && !service.IsEnabled, "Disposed service remained active.");
}

static void RoutingGeneration()
{
    var state = new InputDispatchState();
    var queued = state.Current;
    Require(InputDispatchState.CanExecute(queued, state.Current, enabled: true, isRelease: false), "Current action rejected.");
    state.AdvanceRouting(); // Foreground changed from app A to app B.
    Require(!InputDispatchState.CanExecute(queued, state.Current, true, false), "App A action could execute in app B.");
    var secondWindow = state.Current;
    state.AdvanceRouting(); // A second document/window may belong to the same process.
    Require(!InputDispatchState.CanExecute(secondWindow, state.Current, true, false), "Old-window work survived foreground window change.");
    Require(InputDispatchState.CanExecute(state.Current, state.Current, true, false), "Fresh work rejected after routing update.");
}

static void ReleaseGeneration()
{
    var state = new InputDispatchState();
    var held = state.Current;
    state.AdvanceRouting();
    Require(InputDispatchState.CanExecute(held, state.Current, true, true), "Profile switch lost the old held output's UP.");
    Require(!InputDispatchState.CanExecute(held, state.Current, true, false), "Profile switch allowed old press work.");
    state.AdvanceEnableEpoch();
    Require(!InputDispatchState.CanExecute(held, state.Current, true, true), "Old release could affect new-session output; pause cleanup owns it.");
    Require(!InputDispatchState.CanExecute(state.Current, state.Current, false, true), "Disabled service executed an action.");
}

static void RoutingIdentity()
{
    var state = new InputDispatchState();
    var profile = Guid.NewGuid();
    var first = new InputRoutingIdentity((nint)123, 42, @"C:\Apps\Editor.exe", profile, 1);
    var stamp = state.UpdateRouting(first);
    Require(state.UpdateRouting(first) == stamp, "Unchanged foreground poll invalidated current work.");
    var newWindow = state.UpdateRouting(first with { WindowHandle = (nint)124 });
    Require(newWindow.RoutingGeneration != stamp.RoutingGeneration, "Another window in same process/profile did not invalidate queued action.");
    var settingsEdit = state.UpdateRouting(first with { WindowHandle = (nint)124, SettingsRevision = 2 });
    Require(settingsEdit.RoutingGeneration != newWindow.RoutingGeneration, "Settings update kept stale action generation.");
    var newProfile = state.UpdateRouting(first with { WindowHandle = (nint)124, SettingsRevision = 2, ProfileId = Guid.NewGuid() });
    Require(newProfile.RoutingGeneration != settingsEdit.RoutingGeneration, "Profile switch kept stale action generation.");
    Require(newProfile.EnableEpoch == stamp.EnableEpoch, "Routing update must preserve held-output enable ownership.");
}

static void EnableGeneration()
{
    var state = new InputDispatchState();
    var beforePause = state.Current;
    state.AdvanceEnableEpoch();
    state.AdvanceEnableEpoch(); // Pause, then re-enable.
    Require(!InputDispatchState.CanExecute(beforePause, state.Current, true, false), "Re-enable revived stale queued work.");
    Require(!InputDispatchState.CanExecute(state.Current, state.Current, false, false), "Disabled service accepted current work.");
}

static void PassthroughGesture()
{
    var ledger = new InputGestureLedger<MouseControl>();
    ledger.Begin(MouseControl.LeftButton, new InputGesture(false, null, 1, 0));
    // A new profile now disables left click; release must use the original DOWN.
    Require(ledger.Release(MouseControl.LeftButton, out var gesture), "Held passthrough gesture lost.");
    Require(!gesture.Suppressed && gesture.Action is null, "UP was reinterpreted through a new mapping.");
    Require(!ledger.TryGet(MouseControl.LeftButton, out _), "Released gesture remained latched.");
}

static void SuppressedGesture()
{
    var ledger = new InputGestureLedger<MouseControl>();
    var action = new InputAction { Kind = ActionKind.MouseButton, MouseOutput = MouseControl.RightButton };
    ledger.Begin(MouseControl.XButton1, new InputGesture(true, action, 7, 42));
    // Pausing must release synthetic outputs without clearing physical suppression
    // latches: the matching physical UP is still consumed when it arrives.
    Require(ledger.Release(MouseControl.XButton1, out var gesture), "Suppressed gesture disappeared.");
    Require(gesture.Suppressed && gesture.Epoch == 7 && gesture.Token == 42
        && ReferenceEquals(gesture.Action, action), "Captured action/token was replaced before UP.");
}

static void RepeatedMouseDown()
{
    var ledger = new InputGestureLedger<MouseControl>();
    var original = new InputGesture(true, new InputAction { Kind = ActionKind.Shortcut, KeyCode = 67 }, 5, 100);
    ledger.Begin(MouseControl.XButton1, original);
    Require(ledger.TryGet(MouseControl.XButton1, out var repeated) && ReferenceEquals(repeated, original), "Repeated button down cannot recover original suppression.");
    Throws<InvalidOperationException>(() => ledger.Begin(MouseControl.XButton1, new InputGesture(false, null, 6, 200)), "Repeated down replaced a held action.");
    Require(ledger.Release(MouseControl.XButton1, out var released) && ReferenceEquals(released, original), "Button UP did not release the original gesture.");
    ledger.Begin(MouseControl.XButton1, new InputGesture(false, null, 6, 201));
    Require(ledger.Release(MouseControl.XButton1, out var next) && !next.Suppressed, "A subsequent physical press did not start a new gesture.");
}

static void UnknownRelease()
{
    var ledger = new InputGestureLedger<MouseControl>();
    Require(!ledger.Release(MouseControl.XButton1, out _), "Unmatched button UP manufactured a captured action.");
    ledger.Begin(MouseControl.XButton1, new InputGesture(false, null, 0, 0));
    Require(!ledger.Release(MouseControl.XButton2, out _), "Another button's UP released the held gesture.");
    Require(ledger.TryGet(MouseControl.XButton1, out _), "Unknown UP discarded another gesture.");
}

static void UnacceptedPrefix()
{
    var tracker = new OwnedInputTracker();
    tracker.AcceptPrefix([Key(17, false), Key(65, false)], 0);
    Require(tracker.Count == 0 && tracker.PendingReleases.Length == 0, "A rejected SendInput batch must not grant ownership of planned keys.");
}

static void UnicodePrefix()
{
    var tracker = new OwnedInputTracker();
    tracker.AcceptPrefix([Unicode('\u015f', false), Unicode('\u015f', true)], 1);
    var release = tracker.PendingReleases;
    Require(release.Length == 1 && release[0].Type == 1
        && release[0].Data.Keyboard.VirtualKey == 0 && release[0].Data.Keyboard.Scan == '\u015f'
        && release[0].Data.Keyboard.Flags == (NativeMethods.Unicode | NativeMethods.KeyUp), "Odd Unicode prefix lost the exact matching UP.");
    tracker.AcceptPrefix(release, 1);
    Require(tracker.Count == 0, "Accepted Unicode UP did not settle ownership.");
}

static void CompletePairs()
{
    var tracker = new OwnedInputTracker();
    NativeMethods.Input[] sequence = [Key(17, false), Key(65, false), Key(65, true), Key(17, true), Unicode('x', false), Unicode('x', true)];
    tracker.AcceptPrefix(sequence, sequence.Length);
    Require(tracker.Count == 0, "Successful complete chord/text batch left phantom ownership.");
}

static void ShortcutPrefix()
{
    var tracker = new OwnedInputTracker();
    NativeMethods.Input[] chord = [Key(17, false), Key(16, false), Key(65, false), Key(65, true), Key(16, true), Key(17, true)];
    tracker.AcceptPrefix(chord, 2); // Windows accepted only Ctrl and Shift DOWN.
    var releases = tracker.PendingReleases;
    Require(releases.Length == 2 && releases[0].Data.Keyboard.VirtualKey == 16
        && releases[1].Data.Keyboard.VirtualKey == 17, "Partial chord cleanup must reverse accepted modifiers, excluding unaccepted A.");
    Require(releases.All(input => (input.Data.Keyboard.Flags & NativeMethods.KeyUp) != 0), "Cleanup includes a DOWN event.");
}

static void PartialCleanup()
{
    var tracker = new OwnedInputTracker();
    tracker.AcceptPrefix([Key(17, false), Key(16, false)], 2);
    var cleanup = tracker.PendingReleases;
    tracker.AcceptPrefix(cleanup, 1);
    Require(tracker.Count == 1 && tracker.PendingReleases[0].Data.Keyboard.VirtualKey == 17,
        "Partial cleanup forgot the unreleased Ctrl key.");
    tracker.AcceptPrefix(tracker.PendingReleases, 1);
    Require(tracker.Count == 0, "Cleanup retry failed to settle the remaining key.");
}

static void MousePrefix()
{
    var tracker = new OwnedInputTracker();
    NativeMethods.Input down = new() { Data = new() { Mouse = new() { Flags = 0x80, MouseData = 2, ExtraInfo = NativeMethods.InjectionMarker } } };
    tracker.AcceptPrefix([down], 1);
    var releases = tracker.PendingReleases;
    Require(releases.Length == 1 && releases[0].Type == 0 && releases[0].Data.Mouse.Flags == 0x100
        && releases[0].Data.Mouse.MouseData == 2 && releases[0].Data.Mouse.ExtraInfo == NativeMethods.InjectionMarker,
        "XBUTTON2 DOWN lost its matching tagged UP.");
    tracker.AcceptPrefix(releases, 1);
    Require(tracker.Count == 0, "Mouse UP failed to settle owned output.");
}

static void EmergencyFirstAvailable()
{
    var attempts = new List<uint>();
    var registered = EmergencyHotkeySelector.TryRegister(key => { attempts.Add(key); return true; }, out var selected);
    Require(registered && selected == 0x79, "Available F10 was not selected.");
    Require(attempts.SequenceEqual(new uint[] { 0x79 }), "Registration continued after first success.");
    Require(EmergencyHotkeySelector.DisplayName(selected) == "Ctrl+Alt+F10", "Displayed hotkey differs from registered key.");
}

static void EmergencyFallback()
{
    var attempts = new List<uint>();
    var registered = EmergencyHotkeySelector.TryRegister(key => { attempts.Add(key); return key == 0x78; }, out var selected);
    Require(registered && selected == 0x78 && attempts.SequenceEqual(new uint[] { 0x79, 0x78 }), "F10 conflict did not choose F9 and stop.");
    Require(EmergencyHotkeySelector.DisplayName(selected) == "Ctrl+Alt+F9", "F9 fallback display is misleading.");
    attempts.Clear();
    registered = EmergencyHotkeySelector.TryRegister(key => { attempts.Add(key); return key == 0x77; }, out selected);
    Require(registered && selected == 0x77 && attempts.SequenceEqual(new uint[] { 0x79, 0x78, 0x77 }), "F10/F9 conflicts did not choose F8.");
    Require(EmergencyHotkeySelector.DisplayName(selected) == "Ctrl+Alt+F8", "F8 fallback display is misleading.");
}

static void EmergencyAllBusy()
{
    var attempts = new List<uint>();
    var registered = EmergencyHotkeySelector.TryRegister(key => { attempts.Add(key); return false; }, out var selected);
    Require(!registered && selected == 0, "All-busy registration claimed an emergency binding.");
    Require(attempts.SequenceEqual(new uint[] { 0x79, 0x78, 0x77 }), "Fallback order changed or unsupported keys were attempted.");
    Require(!attempts.Contains(0x7B), "Debugger-reserved F12 must not be attempted.");
    Require(EmergencyHotkeySelector.DisplayName(selected) == "Not registered"
        && EmergencyHotkeySelector.DisplayName(0x7B) == "Not registered", "Unavailable/reserved binding was displayed as registered.");
}

static NativeMethods.Input Key(ushort key, bool up) => new()
{
    Type = 1,
    Data = new() { Keyboard = new() { VirtualKey = key, Flags = up ? NativeMethods.KeyUp : 0, ExtraInfo = NativeMethods.InjectionMarker } }
};

static NativeMethods.Input Unicode(char value, bool up) => new()
{
    Type = 1,
    Data = new() { Keyboard = new() { Scan = value, Flags = NativeMethods.Unicode | (up ? NativeMethods.KeyUp : 0), ExtraInfo = NativeMethods.InjectionMarker } }
};

static void RingActions()
{
    var slots = RingDefaults.Create(); slots[0] = new() { Name = "Klasör", Kind = RingSlotKind.Folder, Children = RingNavigation.EmptyFolder() };
    slots[0].Children[1] = new() { Name = "Ses", Kind = RingSlotKind.Adjustment,
        IncreaseAction = new() { Kind = ActionKind.Shortcut, KeyCode = 0xAF }, DecreaseAction = new() { Kind = ActionKind.Shortcut, KeyCode = 0xAE } };
    var request = new RingRequest(Guid.NewGuid(), 123, 2, 3, slots);
    Require(!RingActionSelection.TryResolve(request, new(new[] { 0 }), out _, out _), "Folder executed as command.");
    Require(RingActionSelection.TryResolve(request, new(new[] { 0, 1 }, 1), out var up, out var close) && up.KeyCode == 0xAF && !close, "Increase closed ring or selected wrong action.");
    Require(RingActionSelection.TryResolve(request, new(new[] { 0, 1 }, -1), out var down, out close) && down.KeyCode == 0xAE && !close, "Decrease selected wrong action.");
    Require(!RingActionSelection.TryResolve(request, new(new[] { 0, 1 }), out _, out _), "Click fired adjustment without scrolling.");
    Require(!RingActionSelection.TryResolve(request, new(new[] { 1 }, 1), out _, out _), "Scroll fired ordinary command.");
    Require(RingActionSelection.TryResolve(request, new(new[] { 1 }), out _, out close) && close, "Ordinary command did not close.");
}
static void RingDispatch()
{
    var request = new RingRequest(Guid.NewGuid(), 123, 2, 3, RingDefaults.Create());
    Require(RingActionSelection.CanDispatch(request, new(2, 3), true, 123), "Current ring rejected.");
    Require(!RingActionSelection.CanDispatch(request, new(2, 3), false, 123), "Paused ring executed.");
    Require(!RingActionSelection.CanDispatch(request, new(3, 3), true, 123), "Old enable epoch executed.");
    Require(!RingActionSelection.CanDispatch(request, new(2, 4), true, 123), "Changed profile executed.");
    Require(!RingActionSelection.CanDispatch(request, new(2, 3), true, 456), "Changed target received ring action.");
}
static void RingPointer()
{
    Require(RingActionSelection.OwnPointer(MouseControl.LeftButton, true), "Overlay click leaked to underlying app.");
    Require(RingActionSelection.OwnPointer(MouseControl.XButton1, false), "Back click leaked while ring open.");
    Require(RingActionSelection.OwnPointer(MouseControl.XButton2, false), "Forward click leaked while ring open.");
    Require(!RingActionSelection.OwnPointer(MouseControl.LeftButton, false), "Outside click lost ordinary behavior.");
    var ringId = Guid.NewGuid(); var ledger = new InputGestureLedger<MouseControl>();
    ledger.Begin(MouseControl.LeftButton, new(true, null, 1, 0, ringId));
    Require(ledger.Release(MouseControl.LeftButton, out var held) && held.Suppressed && held.RingClickId == ringId, "Ring click lost matching swallowed release.");
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

static void GenericHidCapabilities()
{
    var bytes = new byte[144];
    BitConverter.GetBytes((ushort)0xFF42).CopyTo(bytes, 0); bytes[2] = 7; BitConverter.GetBytes((ushort)3).CopyTo(bytes, 6); bytes[12] = 1;
    BitConverter.GetBytes((ushort)8).CopyTo(bytes, 56); BitConverter.GetBytes((ushort)12).CopyTo(bytes, 58);
    BitConverter.GetBytes((ushort)9).CopyTo(bytes, 72); BitConverter.GetBytes((ushort)20).CopyTo(bytes, 72 + 56);
    var caps = HidCapabilities.ParseButtonCaps(bytes);
    Require(caps.Count == 2 && caps[0].UsagePage == 0xFF42 && caps[0].ReportId == 7 && caps[0].Collection == 3 && caps[0].Count == 5 && caps[1].Minimum == 20 && caps[1].Maximum == 20, "Descriptor decoding assumed a brand or fixed button count.");
    bool rejected = false; try { HidCapabilities.ParseButtonCaps(new byte[71]); } catch (ArgumentException) { rejected = true; } Require(rejected, "Truncated native capability accepted.");
    Require(HidCapabilities.EndpointId("path:a") == HidCapabilities.EndpointId("PATH:A") && HidCapabilities.EndpointId("path:a") != HidCapabilities.EndpointId("path:b"), "Endpoint IDs collide or depend on case.");
}
static void GenericRawLearning()
{
    var packet = new byte[24]; BitConverter.GetBytes((ushort)(0x10 | 0x20 | 0x800)).CopyTo(packet, 4); BitConverter.GetBytes((short)-120).CopyTo(packet, 6);
    BitConverter.GetBytes(1234).CopyTo(packet, 12); BitConverter.GetBytes(-456).CopyTo(packet, 16);
    var signals = RawInputDecoder.Mouse("mouse:a", new string('A', 64), packet);
    Require(signals.Count == 3 && signals[0].Identity.StandardControl == MouseControl.MiddleButton && signals[0].Pressed && !signals[1].Pressed && signals[2].Identity.StandardControl == MouseControl.WheelLeft, "Mouse edges/wheel direction decoded incorrectly.");
    Require(signals.All(s => s.DeviceKey == "mouse:a") && RawInputDecoder.Mouse("a", "endpoint", new byte[23]).Count == 0, "Source identity or packet bound was lost.");
    Require(RawInputDecoder.Mouse("a", "endpoint", new byte[24]).Count == 0, "Pointer motion created a learned button.");
}
static void KeyboardLearningPrivacy()
{
    var packet = new byte[16]; BitConverter.GetBytes((ushort)0x41).CopyTo(packet, 6);
    Require(RawInputDecoder.Keyboard("a", "endpoint", packet) is null, "Ordinary typing entered button learning.");
    BitConverter.GetBytes((ushort)0x7C).CopyTo(packet, 6); var down = RawInputDecoder.Keyboard("a", "endpoint", packet);
    BitConverter.GetBytes((ushort)1).CopyTo(packet, 2); var up = RawInputDecoder.Keyboard("a", "endpoint", packet);
    Require(down is { Pressed: true } && up is { Pressed: false } && down.Identity.Kind == LearnedInputKind.KeyboardKey, "F13 transitions were not preserved.");
}
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void DevicePacket()
{
    var packet = new InterceptionBackend.MouseStroke { State = 0x81, Flags = 4, X = 17, Y = -5, Information = 123 };
    var seen = new List<(MouseControl, bool)>();
    var result = InterceptionBackend.Rewrite(packet, (input, release, delta) => { seen.Add((input, release)); return input == MouseControl.LeftButton; });
    Require(result.State == 0x80 && result.X == 17 && result.Y == -5 && result.Flags == 4 && result.Information == 123, "Mapped button damaged motion or another button.");
    Require(seen.Contains((MouseControl.XButton1, true)) && seen.Contains((MouseControl.LeftButton, false)), "Packet edge decode failed.");
}
static void DeviceWheels()
{
    var packet = new InterceptionBackend.MouseStroke { State = 0xC00, Rolling = -30, X = 3 };
    var seen = new List<MouseControl>();
    var result = InterceptionBackend.Rewrite(packet, (input, up, delta) => { seen.Add(input); Require(delta == -30, "Signed delta changed."); return input == MouseControl.WheelDown; });
    Require(result.State == 0x800 && result.Rolling == -30 && result.X == 3, "One axis consumed the other axis or motion.");
    Require(seen.Contains(MouseControl.WheelLeft), "Horizontal wheel was not routed.");
    result = InterceptionBackend.Rewrite(result, (_, _, _) => true);
    Require(result.State == 0 && result.Rolling == 0 && result.X == 3, "Consumed wheel did not preserve motion.");
}
static void DeviceGestures()
{
    var ledger = new InputGestureLedger<(string, MouseControl)>();
    ledger.Begin(("A", MouseControl.LeftButton), new(true, new InputAction { Kind = ActionKind.Ring }, 1, 2));
    ledger.Begin(("B", MouseControl.LeftButton), new(false, null, 1, 3));
    Require(ledger.Release(("B", MouseControl.LeftButton), out var second) && !second.Suppressed, "Source B inherited A suppression.");
    Require(ledger.Release(("A", MouseControl.LeftButton), out var first) && first.Suppressed && first.Action!.Kind == ActionKind.Ring, "Source A lost its physical release.");
}
static void MissingDeviceLibrary()
{
    Throws<FileNotFoundException>(() => new InterceptionBackend(""), "Implicit native library search was allowed.");
}

static void CaptureIdle()
{
    var state = new ShortcutCaptureTracker();
    foreach (int key in new[] { 65, 0x7C, 0x87 })
    {
        Require(!state.Process(0, key, false, false, false, 0).Suppress, "Idle capture consumed a key down.");
        Require(!state.Process(0, key, true, false, true, 0).Suppress && !state.HasOwnedKeys, "Idle capture owned a key release.");
    }
}
static void CaptureAltTab()
{
    var state = new ShortcutCaptureTracker();
    var modifier = state.Process(1, 0xA4, false, true, false, 0);
    Require(modifier.Suppress && modifier.Publish && modifier.KeyCode == 0 && modifier.Modifiers == KeyModifiers.Alt, "Alt was not reflected immediately.");
    var tab = state.Process(1, 9, false, true, false, 0);
    Require(tab.Suppress && tab.Publish && tab.KeyCode == 9 && tab.Modifiers == KeyModifiers.Alt, "Alt+Tab was not captured before OS dispatch.");
    Require(state.Process(1, 9, true, true, false, 0).Suppress && state.Process(1, 0xA4, true, true, false, 0).Suppress && !state.HasOwnedKeys, "Chord releases leaked.");
}
static void CaptureEnd()
{
    var state = new ShortcutCaptureTracker();
    state.Process(1, 0xA2, false, true, false, 0); state.Process(1, 67, false, true, false, 0);
    Require(state.Process(0, 0xA2, false, false, true, 0).Suppress, "Owned repeat leaked after focus loss.");
    Require(state.Process(0, 67, true, false, false, 0).Suppress && state.Process(0, 0xA2, true, false, false, 0).Suppress, "Focus loss lost owned UP.");
    Require(!state.Process(0, 68, false, false, false, 0).Suppress, "Another field's typing was captured.");
}
static void CaptureExistingModifier()
{
    var state = new ShortcutCaptureTracker();
    Require(!state.Process(1, 0xA2, false, true, true, KeyModifiers.Control).Suppress, "An already delivered modifier was adopted.");
    var captured = state.Process(1, 67, false, true, false, KeyModifiers.Control);
    Require(captured.Modifiers == KeyModifiers.Control && captured.KeyCode == 67, "Preexisting modifier was not represented.");
    Require(state.Process(1, 67, true, true, false, 0).Suppress && !state.Process(1, 0xA2, true, true, false, 0).Suppress, "Preexisting modifier release was swallowed.");
}
static void CaptureModifierOrder()
{
    var state = new ShortcutCaptureTracker(); state.Process(1, 65, false, true, false, 0);
    var shifted = state.Process(1, 0xA0, false, true, false, 0);
    Require(shifted.KeyCode == 65 && shifted.Modifiers == KeyModifiers.Shift, "Modifier pressed after a held primary was lost.");
    state.Process(1, 65, true, true, false, 0);
    var next = state.Process(1, 0xA2, false, true, false, 0);
    Require(next.KeyCode == 0, "A released primary incorrectly became a new chord.");
}
static void CaptureReplace()
{
    var state = new ShortcutCaptureTracker(); state.Process(1, 0xA4, false, true, false, 0);
    var next = state.Process(2, 9, false, true, false, 0);
    Require(next.KeyCode == 9 && next.Modifiers == KeyModifiers.Alt, "Replacement field lost a physically held captured modifier.");
    Require(state.Process(2, 0xA4, true, false, false, 0).Suppress, "Replacement field leaked the old field's release.");
}
static void CaptureEscape()
{
    var state = new ShortcutCaptureTracker(); var cancel = state.Process(1, 27, false, true, false, 0);
    Require(cancel.Suppress && cancel.Cancelled, "Escape did not cancel the focused capture.");
    Require(state.Process(0, 27, false, false, true, 0).Suppress && state.Process(0, 27, true, false, false, 0).Suppress && !state.HasOwnedKeys, "Cancelled capture leaked Escape repeat/up.");
}

static void CaptureBaseline()
{
    var state = new ShortcutCaptureTracker(); state.SetBaseline(1, new[] { 0xA2 });
    Require(state.ExistingModifiers == KeyModifiers.Control && state.WasDownAtStart(0xA2), "Pre-focus modifier snapshot missing.");
    Require(!state.Process(1, 0xA2, true, true, true, state.ExistingModifiers).Suppress, "Already-delivered release was swallowed.");
    Require(state.ExistingModifiers == KeyModifiers.None && !state.WasDownAtStart(0xA2), "Released baseline modifier remained active.");
    Require(ShortcutCaptureTracker.NormalizeModifier(0x11, 0x1D, 0) == 0xA2 && ShortcutCaptureTracker.NormalizeModifier(0x11, 0x1D, 1) == 0xA3, "Control sides were not normalized.");
    Require(ShortcutCaptureTracker.NormalizeModifier(0x10, 0x36, 0) == 0xA1 && ShortcutCaptureTracker.NormalizeModifier(0x12, 0x38, 1) == 0xA5, "Shift/Alt sides were not normalized.");
}

static void OwnWindowSwitching()
{
    var action = new InputAction { Kind = ActionKind.Shortcut, KeyCode = 9, Modifiers = KeyModifiers.Alt };
    foreach (var button in new[] { MouseControl.XButton1, MouseControl.XButton2 })
    {
        Require(!OwnWindowPolicy.ShouldBypass(false, button, action, false), "External window switching was bypassed.");
        Require(!OwnWindowPolicy.ShouldBypass(true, button, action, false), "Returning to Clickloom changed the mapped button into passthrough.");
        action.Modifiers = KeyModifiers.Alt | KeyModifiers.Shift;
        Require(!OwnWindowPolicy.ShouldBypass(true, button, action, false), "Reverse window switching was bypassed.");
        action.Modifiers = KeyModifiers.Alt;
    }
}
static void OwnWindowEditing()
{
    var action = new InputAction { Kind = ActionKind.Shortcut, KeyCode = 9, Modifiers = KeyModifiers.Alt };
    Require(OwnWindowPolicy.ShouldBypass(true, MouseControl.XButton1, action, true), "A shortcut field could be switched away by a mapped side button.");
    Require(OwnWindowPolicy.ShouldBypass(true, MouseControl.LeftButton, action, false), "Editor left-click was remapped.");
    Require(OwnWindowPolicy.ShouldBypass(true, MouseControl.XButton1, new InputAction { Kind = ActionKind.Disabled }, false), "Editor safety bypass was lost.");
    action.Modifiers = KeyModifiers.Control;
    Require(OwnWindowPolicy.ShouldBypass(true, MouseControl.XButton1, action, false), "A regular editing shortcut gained an unintended exception.");
    Require(OwnWindowPolicy.ShouldBypass(true, MouseControl.XButton1, null, false), "An unassigned side button gained an exception.");
}

static void BrowserLaunchChecks()
{
    const string youtube = "https://www.youtube.com/";
    string[] browsers = [@"C:\Opera GX\140.0.6074.48\opera.exe", @"C:\Opera\opera.exe", @"C:\Firefox\firefox.exe",
        @"C:\Chrome\chrome.exe", @"C:\Edge\msedge.exe", @"C:\Brave\brave.exe"];
    foreach (string path in browsers)
    {
        var launch = MouseRemappingService.BrowserLaunch(path, youtube);
        string[] args = path.EndsWith("firefox.exe") ? ["-new-tab", youtube] : [youtube];
        if (launch is null || launch.UseShellExecute || launch.FileName != path || !launch.ArgumentList.SequenceEqual(args))
            throw new InvalidOperationException("Incorrect browser or native navigation arguments.");
    }
    if (MouseRemappingService.BrowserLaunch(browsers[0], BrowserCircles.GXControl) is not null
        || MouseRemappingService.BrowserLaunch(browsers[1], BrowserCircles.GXControl) is not null
        || MouseRemappingService.BrowserLaunch(browsers[0], BrowserCircles.OperaShortcuts) is not null
        || MouseRemappingService.BrowserLaunch(browsers[0], "--new-window") is not null
        || MouseRemappingService.BrowserLaunch("opera.exe", youtube) is not null
        || MouseRemappingService.BrowserLaunch(@"C:\Other\app.exe", youtube) is not null)
        throw new InvalidOperationException("Browser route escaped its allowed destination or executable.");
    Require(MouseRemappingService.BrowserLaunch(browsers[5], BrowserCircles.BraveShields) is null, "Tried to navigate to a native Shields panel.");
    Require(BrowserPanels.OpenBraveShields(0, () => true).Contains("cancelled")
        && BrowserPanels.OpenBraveShields(123, () => false).Contains("cancelled"), "Missing or stale Brave target was accepted.");
    Require(BrowserPanels.OpenGXControl(0, () => true).Contains("cancelled"), "Missing GX target was accepted.");
    Require(BrowserPanels.OpenGXControl(123, () => false).Contains("cancelled"), "Stale GX target was accepted.");
}

static void GrokBrowserChecks()
{
    var slots = CircleLayoutTransfer.CreateTemplate(CircleTemplate.Grok);
    var request = new RingRequest(Guid.NewGuid(), 123, 2, 3, slots);
    var invocation = new RingInvocation([2]);
    var stored = slots[2].Action;
    Require(RingActionSelection.TryResolve(request, invocation, out var action, out var close)
        && close && action.Kind == ActionKind.OpenBrowserSite && action.ApplicationPath == "https://grok.com/"
        && stored.Kind == ActionKind.OpenResource, "The built-in Grok slot did not resolve to a browser action.");
    foreach (var path in new[] { @"C:\Firefox\firefox.exe", @"C:\Chrome\chrome.exe", @"C:\Edge\msedge.exe",
        @"C:\Brave\brave.exe", @"C:\Opera\opera.exe", @"C:\Opera GX\opera.exe" })
    {
        var launch = MouseRemappingService.BrowserLaunch(path, action.ApplicationPath);
        Require(launch?.FileName == path && !launch.UseShellExecute && launch.ArgumentList.Last() == "https://grok.com/",
            "Grok did not use its browser executable.");
    }
    Require(MouseRemappingService.BrowserLaunch(@"C:\Other\app.exe", action.ApplicationPath) is null,
        "An unrelated application accepted Grok.");
    stored.ApplicationPath = "https://example.org/";
    Require(RingActionSelection.TryResolve(request, invocation, out action, out _) && action.Kind == ActionKind.OpenResource,
        "A custom destination was redirected.");
    stored.ApplicationPath = "https://grok.com/";
    slots[2].DefinitionId = "open.url";
    Require(RingActionSelection.TryResolve(request, invocation, out action, out _) && action.Kind == ActionKind.OpenResource,
        "A manually entered link was redirected.");
}

static void NativeOfficeGuards()
{
    foreach (var command in new[] { "word.comment", "word.copyFormat", "word.pasteFormat", "excel.pasteValues" })
    {
        Require(NativeOfficeCommands.Execute(command, 0, () => true).Contains("cancelled"), "Missing Office target was accepted.");
        Require(NativeOfficeCommands.Execute(command, 123, () => false).Contains("cancelled"), "Stale Office target was accepted.");
    }
    Require(NativeOfficeCommands.Execute("arbitrary", 123, () => true).StartsWith("Unknown"), "Unknown Office command was accepted.");
}
