import AppKit
import ApplicationServices
import Carbon
import Foundation

enum FocusGuard {
    static func shouldIgnoreTyping() -> Bool {
        if IsSecureEventInputEnabled() {
            return true
        }
        if isSecureFieldFocused() {
            return true
        }
        if isExcludedApp() {
            return true
        }
        return false
    }

    static func isExcludedApp() -> Bool {
        guard let app = NSWorkspace.shared.frontmostApplication else { return false }
        let bundle = app.bundleIdentifier ?? ""
        let name = app.localizedName ?? ""
        let excluded = SettingsStore.shared.excludedApps.map { $0.lowercased() }
        if excluded.contains(bundle.lowercased()) {
            return true
        }
        if excluded.contains(name.lowercased()) {
            return true
        }
        return false
    }

    static func isSecureFieldFocused() -> Bool {
        let system = AXUIElementCreateSystemWide()
        var focused: AnyObject?
        let err = AXUIElementCopyAttributeValue(system, kAXFocusedUIElementAttribute as CFString, &focused)
        guard err == .success, let element = focused else { return false }
        let ax = element as! AXUIElement
        var role: AnyObject?
        AXUIElementCopyAttributeValue(ax, kAXRoleAttribute as CFString, &role)
        if let role = role as? String, role == "AXSecureTextField" {
            return true
        }
        var subrole: AnyObject?
        AXUIElementCopyAttributeValue(ax, kAXSubroleAttribute as CFString, &subrole)
        if let subrole = subrole as? String, subrole == "AXSecureTextField" {
            return true
        }
        return false
    }

    static func selectedText() -> String? {
        let system = AXUIElementCreateSystemWide()
        var focused: AnyObject?
        let err = AXUIElementCopyAttributeValue(system, kAXFocusedUIElementAttribute as CFString, &focused)
        guard err == .success, let element = focused else { return nil }
        let ax = element as! AXUIElement
        var value: AnyObject?
        let selErr = AXUIElementCopyAttributeValue(ax, kAXSelectedTextAttribute as CFString, &value)
        guard selErr == .success, let text = value as? String, !text.isEmpty else { return nil }
        return text
    }
}
