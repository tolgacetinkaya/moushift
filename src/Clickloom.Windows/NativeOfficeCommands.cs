using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Clickloom.Windows;

internal static class NativeOfficeCommands
{
    private const uint NativeObjectModel = 0xFFFFFFF0;
    private const string TargetChanged = "Office action cancelled: the target window changed.";

    internal static string Execute(string command, nint target, Func<bool> isCurrent)
    {
        bool excel = command == "excel.pasteValues";
        if (!excel && command is not ("word.comment" or "word.copyFormat" or "word.pasteFormat"))
            return "Unknown Office command.";
        if (target == 0 || !isCurrent()) return TargetChanged;

        NativeMethods.GetWindowThreadProcessId(target, out var pid);
        using var process = Process.GetProcessById(checked((int)pid));
        if (!process.ProcessName.Equals(excel ? "EXCEL" : "WINWORD", StringComparison.OrdinalIgnoreCase))
            return excel ? "Open a worksheet in Excel to use this action." : "Open a document in Word to use this action.";

        nint pane = 0;
        var name = new StringBuilder(64);
        EnumChildWindows(target, (child, _) =>
        {
            GetClassName(child, name, name.Capacity);
            if (name.ToString() != (excel ? "EXCEL7" : "_WwG")) return true;
            pane = child;
            return false;
        }, 0);
        if (pane == 0) return "Office document window unavailable.";
        // OBJID_NATIVEOM resolves the document in this HWND even with multiple Office instances.
        var dispatch = new Guid("00020400-0000-0000-C000-000000000046");
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(pane, NativeObjectModel, ref dispatch, out object window));
        object? application = null, activeWindow = null, context = null;
        try
        {
            application = ((dynamic)window).Application;
            activeWindow = ((dynamic)application).ActiveWindow;
            int targetHandle = unchecked((int)target);
            if ((int)((dynamic)activeWindow).Hwnd != targetHandle || (int)((dynamic)window).Hwnd != targetHandle)
                return TargetChanged;

            if (command is "word.copyFormat" or "word.pasteFormat")
            {
                context = ((dynamic)window).Selection;
                if (!isCurrent()) return TargetChanged;
                if (command == "word.copyFormat") ((dynamic)context).CopyFormat();
                else ((dynamic)context).PasteFormat();
            }
            else
            {
                context = ((dynamic)application).CommandBars;
                string ribbonCommand = excel ? "PasteValues" : "ReviewNewComment";
                if (!(bool)((dynamic)context).GetEnabledMso(ribbonCommand))
                    return excel ? "Copy cells in Excel before choosing Paste values." : "New Comment is unavailable in this Word document.";
                if (!isCurrent()) return TargetChanged;
                ((dynamic)context).ExecuteMso(ribbonCommand);
            }
            return "Office command sent: " + command;
        }
        finally
        {
            if (context is not null) Marshal.ReleaseComObject(context);
            if (activeWindow is not null) Marshal.ReleaseComObject(activeWindow);
            if (application is not null) Marshal.ReleaseComObject(application);
            Marshal.ReleaseComObject(window);
        }
    }

    private delegate bool WindowCallback(nint window, nint data);
    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint parent, WindowCallback callback, nint data);
    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, StringBuilder name, int capacity);
    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(nint window, uint objectId, ref Guid interfaceId,
        [MarshalAs(UnmanagedType.IDispatch)] out object result);
}
