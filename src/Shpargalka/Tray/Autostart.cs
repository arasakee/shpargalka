using Microsoft.Win32;

namespace Shpargalka.Tray;

internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Shpargalka";

    public static void Apply(bool enabled, string exePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, $"\"{exePath}\" --tray");
        else if (key.GetValue(ValueName) is not null) key.DeleteValue(ValueName, false);
    }
}
