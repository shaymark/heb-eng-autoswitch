import AppKit
import Carbon
import Foundation

enum TextInjector {
    static let magic: Int64 = 0x41535457 // 'ASTW'

    @discardableResult
    static func deleteBackward(_ count: Int) -> Bool {
        guard count > 0 else { return true }
        var ok = true
        for _ in 0..<count {
            ok = postKey(CGKeyCode(kVK_Delete), down: true) && ok
            ok = postKey(CGKeyCode(kVK_Delete), down: false) && ok
        }
        return ok
    }

    @discardableResult
    static func typeText(_ text: String) -> Bool {
        guard !text.isEmpty else { return true }
        let utf16 = Array(text.utf16)
        var index = 0
        var ok = true
        while index < utf16.count {
            let chunk = Array(utf16[index..<min(index + 20, utf16.count)])
            if let down = CGEvent(keyboardEventSource: source(), virtualKey: 0, keyDown: true) {
                down.keyboardSetUnicodeString(stringLength: chunk.count, unicodeString: chunk)
                down.setIntegerValueField(.eventSourceUserData, value: magic)
                down.post(tap: .cghidEventTap)
            } else {
                ok = false
            }
            if let up = CGEvent(keyboardEventSource: source(), virtualKey: 0, keyDown: false) {
                up.keyboardSetUnicodeString(stringLength: chunk.count, unicodeString: chunk)
                up.setIntegerValueField(.eventSourceUserData, value: magic)
                up.post(tap: .cghidEventTap)
            } else {
                ok = false
            }
            index += 20
        }
        return ok
    }

    @discardableResult
    static func apply(_ action: CoreAction) -> Bool {
        guard action.type == "replace" || action.type == "undo" else { return false }
        let deleteCount = action.delete ?? 0
        let insert = action.insert ?? ""
        let deleted = deleteBackward(deleteCount)
        let typed = typeText(insert)
        if let layout = action.layout {
            InputSource.select(layout)
        }
        return deleted && typed
    }

    private static func source() -> CGEventSource? {
        CGEventSource(stateID: .hidSystemState)
    }

    private static func postKey(_ key: CGKeyCode, down: Bool) -> Bool {
        guard let event = CGEvent(keyboardEventSource: source(), virtualKey: key, keyDown: down) else {
            return false
        }
        event.setIntegerValueField(.eventSourceUserData, value: magic)
        event.post(tap: .cghidEventTap)
        return true
    }
}
