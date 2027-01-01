import AppKit
import Carbon
import Foundation

enum TextInjector {
    static let magic: Int64 = 0x41535457 // 'ASTW'

    static func deleteBackward(_ count: Int) {
        guard count > 0 else { return }
        for _ in 0..<count {
            postKey(CGKeyCode(kVK_Delete), down: true)
            postKey(CGKeyCode(kVK_Delete), down: false)
        }
    }

    static func typeText(_ text: String) {
        guard !text.isEmpty else { return }
        let utf16 = Array(text.utf16)
        var index = 0
        while index < utf16.count {
            let chunk = Array(utf16[index..<min(index + 20, utf16.count)])
            if let down = CGEvent(keyboardEventSource: source(), virtualKey: 0, keyDown: true) {
                down.keyboardSetUnicodeString(stringLength: chunk.count, unicodeString: chunk)
                down.setIntegerValueField(.eventSourceUserData, value: magic)
                down.post(tap: .cghidEventTap)
            }
            if let up = CGEvent(keyboardEventSource: source(), virtualKey: 0, keyDown: false) {
                up.keyboardSetUnicodeString(stringLength: chunk.count, unicodeString: chunk)
                up.setIntegerValueField(.eventSourceUserData, value: magic)
                up.post(tap: .cghidEventTap)
            }
            index += 20
        }
    }

    static func apply(_ action: CoreAction) {
        guard action.type == "replace" || action.type == "undo" else { return }
        let deleteCount = action.delete ?? 0
        let insert = action.insert ?? ""
        deleteBackward(deleteCount)
        typeText(insert)
        if let layout = action.layout {
            InputSource.select(layout)
        }
    }

    private static func source() -> CGEventSource? {
        CGEventSource(stateID: .hidSystemState)
    }

    private static func postKey(_ key: CGKeyCode, down: Bool) {
        if let event = CGEvent(keyboardEventSource: source(), virtualKey: key, keyDown: down) {
            event.setIntegerValueField(.eventSourceUserData, value: magic)
            event.post(tap: .cghidEventTap)
        }
    }
}
