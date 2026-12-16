using System.Windows.Automation;

namespace Clickloom.Windows;

internal static class BrowserPanels
{
    internal static string OpenGXControl(nint window, Func<bool> targetActive)
    {
        const string missing = "Show GX Control in Opera GX's sidebar, then try again.";
        if (window == 0 || !targetActive()) return "GX Control cancelled: target changed.";
        var root = AutomationElement.FromHandle(window);
        var sidebar = root.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ClassNameProperty, "SidebarViewViewsGx"),
            new PropertyCondition(AutomationElement.ProcessIdProperty, root.Current.ProcessId)));
        if (sidebar is null || !IsBrowserChrome(sidebar, root)) return missing;

        // GX 140 exposes the same native sidebar IDs in its localized Windows UI.
        var control = sidebar.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
            new PropertyCondition(AutomationElement.ClassNameProperty, "ItemWithContent"),
            new PropertyCondition(AutomationElement.AutomationIdProperty, "view_1075")));
        if (control is null || control.Current.IsOffscreen || !control.Current.IsEnabled
            || !IsBrowserChrome(control, sidebar) || !control.TryGetCurrentPattern(InvokePattern.Pattern, out var invoke))
            return missing;
        if (!targetActive()) return "GX Control cancelled: target changed.";
        ((InvokePattern)invoke).Invoke();
        return "GX Control sidebar activated.";
    }

    internal static string OpenBraveShields(nint window, Func<bool> targetActive)
    {
        const string cancelled = "Shields cancelled: target changed.";
        if (window == 0 || !targetActive()) return cancelled;
        var root = AutomationElement.FromHandle(window);
        if (ShieldsReportVisible(root)) return "Shields report is open.";

        var toolbar = root.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ToolBar),
            new PropertyCondition(AutomationElement.ClassNameProperty, "BraveToolbarView"),
            new PropertyCondition(AutomationElement.ProcessIdProperty, root.Current.ProcessId)));
        if (toolbar is null || !IsBrowserChrome(toolbar, root)) return "The Brave toolbar is unavailable.";
        var button = toolbar.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
            new PropertyCondition(AutomationElement.ClassNameProperty, "BraveShieldsActionView")));
        if (button is null || button.Current.IsOffscreen || !button.Current.IsEnabled || !IsBrowserChrome(button, toolbar))
            return "Show the Shields button in Brave's address bar on a website, then try again.";
        if (!targetActive()) return cancelled;
        button.SetFocus();
        if (!Automation.Compare(button, AutomationElement.FocusedElement) || !targetActive()) return cancelled;

        // Brave exposes ExpandCollapse but rejects Expand; activate its focused toolbar button in this window only.
        if (!NativeMethods.PostMessage(window, 0x0100, 0x0D, 0x001C0001)
            || !NativeMethods.PostMessage(window, 0x0101, 0x0D, unchecked((int)0xC01C0001)))
            return "Brave could not activate Shields.";
        return "Shields report requested.";
    }

    private static bool ShieldsReportVisible(AutomationElement root)
    {
        foreach (AutomationElement bubble in root.FindAll(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ClassNameProperty, "WebUIBubbleDialogView"),
            new PropertyCondition(AutomationElement.ProcessIdProperty, root.Current.ProcessId))))
        {
            if (!IsBrowserChrome(bubble, root) || bubble.Current.IsOffscreen) continue;
            var document = bubble.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
            if (document?.TryGetCurrentPattern(ValuePattern.Pattern, out var value) == true
                && ((ValuePattern)value).Current.Value == "chrome://brave-shields.top-chrome/") return true;
        }
        return false;
    }

    private static bool IsBrowserChrome(AutomationElement element, AutomationElement ancestor)
    {
        // A web document in the window or an open sidebar panel must never supply the target button.
        for (AutomationElement? current = element; current is not null; current = TreeWalker.RawViewWalker.GetParent(current))
        {
            if (current.Current.ControlType == ControlType.Document) return false;
            if (Automation.Compare(current, ancestor)) return true;
        }
        return false;
    }
}
