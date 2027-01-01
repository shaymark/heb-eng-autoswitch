import Foundation
import ServiceManagement

final class SettingsStore {
    static let shared = SettingsStore()

    private let defaults = UserDefaults.standard

    var enabled: Bool {
        get { defaults.object(forKey: "enabled") as? Bool ?? true }
        set { defaults.set(newValue, forKey: "enabled") }
    }

    var sensitivity: Int {
        get {
            let value = defaults.object(forKey: "sensitivity") as? Int ?? 3
            return min(5, max(1, value))
        }
        set { defaults.set(min(5, max(1, newValue)), forKey: "sensitivity") }
    }

    var hotkey: String {
        get { defaults.string(forKey: "hotkey") ?? "cmd+shift+l" }
        set { defaults.set(newValue, forKey: "hotkey") }
    }

    var excludedApps: [String] {
        get {
            if let stored = defaults.array(forKey: "excludedApps") as? [String], !stored.isEmpty {
                return stored
            }
            return SettingsStore.defaultExcluded
        }
        set { defaults.set(newValue, forKey: "excludedApps") }
    }

    var launchAtLogin: Bool {
        get { defaults.bool(forKey: "launchAtLogin") }
        set {
            defaults.set(newValue, forKey: "launchAtLogin")
            applyLaunchAtLogin(newValue)
        }
    }

    static let defaultExcluded: [String] = [
        "com.apple.Terminal",
        "com.googlecode.iterm2",
        "dev.warp.Warp-Stable",
        "com.apple.dt.Xcode",
        "com.microsoft.VSCode",
        "com.todesktop.230313mzl4w4u92",
        "com.1password.1password",
        "com.agilebits.onepassword7",
        "com.bitwarden.desktop",
        "com.apple.keychainaccess",
        "com.apple.SecurityAgent",
    ]

    func applyLaunchAtLogin(_ enabled: Bool) {
        do {
            if enabled {
                try SMAppService.mainApp.register()
            } else {
                try SMAppService.mainApp.unregister()
            }
        } catch {
            NSLog("AutoSwitch launch-at-login update failed")
        }
    }
}
