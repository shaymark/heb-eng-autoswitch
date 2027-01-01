namespace AutoSwitch;

internal static class Loc
{
    public static string Language
    {
        get => SettingsStore.Current.UiLanguage;
        set
        {
            SettingsStore.Current.UiLanguage = value;
            SettingsStore.Save();
        }
    }

    public static bool IsRtl => Language != "en";

    public static string T(string key)
    {
        var table = Language == "en" ? En : He;
        return table.TryGetValue(key, out var value) ? value : (En.TryGetValue(key, out var fallback) ? fallback : key);
    }

    private static readonly Dictionary<string, string> He = new()
    {
        ["appName"] = "מחליף שפה אוטומטי",
        ["enabled"] = "פעיל",
        ["convertLast"] = "המר את המילה האחרונה",
        ["settings"] = "הגדרות…",
        ["quit"] = "יציאה",
        ["settingsTitle"] = "הגדרות AutoSwitch",
        ["enableAuto"] = "הפעל תיקון אוטומטי",
        ["sensitivity"] = "רגישות",
        ["conservative"] = "שמרנית",
        ["aggressive"] = "רגישה",
        ["hotkey"] = "קיצור להמרה ידנית",
        ["excluded"] = "אפליקציות מוחרגות (שם תהליך, שורה לכל אחת)",
        ["launchAtLogin"] = "הפעל עם הכניסה למערכת",
        ["language"] = "שפת הממשק",
        ["hebrew"] = "עברית",
        ["english"] = "English",
        ["save"] = "שמור",
        ["close"] = "סגור",
        ["privacy"] = "הכול רץ מקומית. אין רשת. יומן ניפוי נשמר רק אם מפעילים אותו.",
        ["debugLog"] = "יומן ניפוי מקומי (debug.log)",
        ["statusOn"] = "AutoSwitch פעיל",
        ["statusOff"] = "AutoSwitch כבוי",
    };

    private static readonly Dictionary<string, string> En = new()
    {
        ["appName"] = "AutoSwitch",
        ["enabled"] = "Enabled",
        ["convertLast"] = "Convert last word",
        ["settings"] = "Settings…",
        ["quit"] = "Quit",
        ["settingsTitle"] = "AutoSwitch Settings",
        ["enableAuto"] = "Enable automatic correction",
        ["sensitivity"] = "Sensitivity",
        ["conservative"] = "Conservative",
        ["aggressive"] = "Aggressive",
        ["hotkey"] = "Manual convert shortcut",
        ["excluded"] = "Excluded apps (process name, one per line)",
        ["launchAtLogin"] = "Launch at login",
        ["language"] = "Interface language",
        ["hebrew"] = "עברית",
        ["english"] = "English",
        ["save"] = "Save",
        ["close"] = "Close",
        ["privacy"] = "Everything stays on this computer. No network. The debug log is written only if you turn it on.",
        ["debugLog"] = "Local debug log (debug.log)",
        ["statusOn"] = "AutoSwitch is on",
        ["statusOff"] = "AutoSwitch is off",
    };
}
