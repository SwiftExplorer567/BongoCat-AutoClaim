using System.Globalization;
using Microsoft.Win32;

namespace BongoCatAutoClaim.Core;

/// <summary>User preferences stored under HKCU\Software\BongoCatAutoClaim (same keys as earlier versions).</summary>
public sealed class Settings
{
    private const string KeyPath = @"Software\BongoCatAutoClaim";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "BongoCatAutoClaim";
    private const string LegacyRunValueName = "BongoCatAutoPatcher";

    public bool IsTurkish { get; set; }
    public bool AutoPatch { get; set; } = true;
    public string? GameDirectory { get; set; }
    public string? AccentColor { get; set; }
    public int ShowShortcut { get; set; }
    public int ToggleShortcut { get; set; }
    public bool StartPaused { get; set; }
    public GameAutomationOptions GameAutomation { get; set; }

    public static Settings Load()
    {
        var s = new Settings
        {
            IsTurkish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("tr", StringComparison.OrdinalIgnoreCase)
        };

        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(KeyPath, false);
            if (key != null)
            {
                if (key.GetValue("Language") is string lang)
                {
                    s.IsTurkish = string.Equals(lang, "tr", StringComparison.OrdinalIgnoreCase);
                }
                if (key.GetValue("AutoPatch") is object auto)
                {
                    s.AutoPatch = Convert.ToInt32(auto) != 0;
                }
                if (key.GetValue("GameDirectory") is string dir && SteamLocator.IsValidBongoCatDirectory(dir))
                {
                    s.GameDirectory = dir;
                }

                s.AccentColor = NormalizeAccent(key.GetValue("AccentColor") as string);
                s.ShowShortcut = ReadShortcut(key, "ShowShortcut");
                s.ToggleShortcut = ReadShortcut(key, "ToggleShortcut");
                s.StartPaused = key.GetValue("StartPaused") is int paused && paused != 0;
                if (key.GetValue("GameAutomation") is int options &&
                    options >= 0 && options <= (int)GameAutomationOptions.All)
                    s.GameAutomation = (GameAutomationOptions)options;
            }
        }
        catch { }

        return s;
    }

    public void Save()
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath);
            key.SetValue("Language", IsTurkish ? "tr" : "en");
            key.SetValue("AutoPatch", AutoPatch ? 1 : 0);
            key.SetValue("AccentColor", AccentColor ?? "");
            key.SetValue("ShowShortcut", ShowShortcut);
            key.SetValue("ToggleShortcut", ToggleShortcut);
            key.SetValue("StartPaused", StartPaused ? 1 : 0);
            key.SetValue("GameAutomation", (int)GameAutomation);
            if (!string.IsNullOrEmpty(GameDirectory))
            {
                key.SetValue("GameDirectory", GameDirectory);
            }
        }
        catch { }
    }

    internal static string? NormalizeAccent(string? value)
    {
        if (value is not { Length: 7 } || value[0] != '#' ||
            !uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint color))
        {
            return null;
        }
        return "#" + color.ToString("X6", CultureInfo.InvariantCulture);
    }

    private static int ReadShortcut(RegistryKey key, string name) =>
        key.GetValue(name) is int shortcut && WindowHotkeys.IsSupportedKey(shortcut) ? shortcut : 0;

    public static bool IsStartupRegistered()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false);
            return !string.IsNullOrEmpty(key?.GetValue(RunValueName) as string);
        }
        catch
        {
            return false;
        }
    }

    public static void SetStartupRegistration(bool enable)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
            if (key == null) return;
            if (enable)
            {
                string exe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "BongoCatAutoClaim.exe");
                key.SetValue(RunValueName, "\"" + exe + "\" --minimized");
                if (key.GetValue(LegacyRunValueName) != null)
                {
                    key.DeleteValue(LegacyRunValueName, false);
                }
            }
            else
            {
                key.DeleteValue(RunValueName, false);
            }
        }
        catch { }
    }
}
