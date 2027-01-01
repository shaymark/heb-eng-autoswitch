import Foundation

enum Loc {
    static var language: String {
        get { UserDefaults.standard.string(forKey: "uiLanguage") ?? "he" }
        set { UserDefaults.standard.set(newValue, forKey: "uiLanguage") }
    }

    static var isRTL: Bool { language == "he" }

    static func t(_ key: String) -> String {
        let table = language == "en" ? en : he
        return table[key] ?? en[key] ?? key
    }

    private static let he: [String: String] = [
        "appName": "מחליף שפה אוטומטי",
        "enabled": "פעיל",
        "convertLast": "המר את המילה האחרונה",
        "settings": "הגדרות…",
        "quit": "יציאה",
        "settingsTitle": "הגדרות AutoSwitch",
        "enableAuto": "הפעל תיקון אוטומטי",
        "sensitivity": "רגישות",
        "conservative": "שמרנית",
        "aggressive": "רגישה",
        "hotkey": "קיצור להמרה ידנית",
        "excluded": "אפליקציות מוחרגות (מזהה חבילה או שם, שורה לכל אחת)",
        "launchAtLogin": "הפעל עם הכניסה למערכת",
        "language": "שפת הממשק",
        "hebrew": "עברית",
        "english": "English",
        "save": "שמור",
        "close": "סגור",
        "privacy": "הכול רץ מקומית. אין רשת ואין שמירת הקשות.",
        "permissionTitle": "נדרשת הרשאת נגישות",
        "permissionBody": "כדי לזהות הקלדה ולתקן פריסת מקלדת, יש לאשר את AutoSwitch תחת נגישות וגם תחת Input Monitoring בהגדרות המערכת.",
        "openSettings": "פתח הגדרות מערכת",
        "later": "אחר כך",
        "statusOn": "AutoSwitch פעיל",
        "statusOff": "AutoSwitch כבוי",
    ]

    private static let en: [String: String] = [
        "appName": "AutoSwitch",
        "enabled": "Enabled",
        "convertLast": "Convert last word",
        "settings": "Settings…",
        "quit": "Quit",
        "settingsTitle": "AutoSwitch Settings",
        "enableAuto": "Enable automatic correction",
        "sensitivity": "Sensitivity",
        "conservative": "Conservative",
        "aggressive": "Aggressive",
        "hotkey": "Manual convert shortcut",
        "excluded": "Excluded apps (bundle id or name, one per line)",
        "launchAtLogin": "Launch at login",
        "language": "Interface language",
        "hebrew": "עברית",
        "english": "English",
        "save": "Save",
        "close": "Close",
        "privacy": "Everything stays on this computer. No network and no keystroke logging.",
        "permissionTitle": "Accessibility permission required",
        "permissionBody": "To watch typing and fix keyboard layout, allow AutoSwitch under Accessibility and Input Monitoring in System Settings.",
        "openSettings": "Open System Settings",
        "later": "Later",
        "statusOn": "AutoSwitch is on",
        "statusOff": "AutoSwitch is off",
    ]
}
