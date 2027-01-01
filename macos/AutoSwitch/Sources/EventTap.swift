import AppKit
import Carbon
import Darwin
import Foundation

final class EventTap {
    private var tap: CFMachPort?
    private var source: CFRunLoopSource?
    private let core: CoreBridge
    private var injecting = false
    private var keysDown = Set<Int64>()
    private var pendingAction: CoreAction?
    private var swallowedKeys = Set<Int64>()

    init(core: CoreBridge) {
        self.core = core
    }

    func start() -> Bool {
        let mask: CGEventMask = (1 << CGEventType.keyDown.rawValue)
            | (1 << CGEventType.keyUp.rawValue)
            | (1 << CGEventType.flagsChanged.rawValue)
            | (1 << CGEventType.leftMouseDown.rawValue)
            | (1 << CGEventType.rightMouseDown.rawValue)
        let callback: CGEventTapCallBack = { _, type, event, refcon in
            guard let refcon else { return Unmanaged.passUnretained(event) }
            let tap = Unmanaged<EventTap>.fromOpaque(refcon).takeUnretainedValue()
            return tap.handle(type: type, event: event)
        }
        let refcon = Unmanaged.passUnretained(self).toOpaque()
        guard let tap = CGEvent.tapCreate(
            tap: .cgSessionEventTap,
            place: .headInsertEventTap,
            options: .defaultTap,
            eventsOfInterest: CGEventMask(mask),
            callback: callback,
            userInfo: refcon
        ) else {
            return false
        }
        self.tap = tap
        source = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, tap, 0)
        if let source {
            CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
        }
        CGEvent.tapEnable(tap: tap, enable: true)
        return true
    }

    func stop() {
        if let tap {
            CGEvent.tapEnable(tap: tap, enable: false)
        }
        if let source {
            CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes)
        }
        tap = nil
        source = nil
    }

    private func handle(type: CGEventType, event: CGEvent) -> Unmanaged<CGEvent>? {
        if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
            if let tap {
                CGEvent.tapEnable(tap: tap, enable: true)
            }
            return Unmanaged.passUnretained(event)
        }

        if event.getIntegerValueField(.eventSourceUserData) == TextInjector.magic {
            return Unmanaged.passUnretained(event)
        }

        if type == .leftMouseDown || type == .rightMouseDown {
            core.reset()
            return Unmanaged.passUnretained(event)
        }

        let keyCode = event.getIntegerValueField(.keyboardEventKeycode)
        if type == .keyUp {
            keysDown.remove(keyCode)
            if swallowedKeys.remove(keyCode) != nil {
                return nil
            }
            flushPendingIfReady()
            return Unmanaged.passUnretained(event)
        }

        if type == .keyDown {
            keysDown.insert(keyCode)
        }

        if pendingAction != nil && type == .keyDown {
            swallowedKeys.insert(keyCode)
            return nil
        }

        if type != .keyDown {
            return Unmanaged.passUnretained(event)
        }

        if matchesHotkey(event) {
            DispatchQueue.main.async { [weak self] in
                self?.performManualConvert()
            }
            return nil
        }

        let flags = event.flags
        if flags.contains(.maskCommand) || flags.contains(.maskControl) || flags.contains(.maskAlternate) {
            core.reset()
            return Unmanaged.passUnretained(event)
        }

        if FocusGuard.shouldIgnoreTyping() {
            core.reset()
            return Unmanaged.passUnretained(event)
        }

        if let layout = InputSource.currentLayout() {
            core.setLayout(layout)
        } else {
            return Unmanaged.passUnretained(event)
        }

        if keyCode == Int64(kVK_Delete) {
            let action = core.onBackspace()
            if action.type == "undo" {
                maybeApply(action)
                return nil
            }
            return Unmanaged.passUnretained(event)
        }

        if keyCode == Int64(kVK_ForwardDelete) || keyCode == Int64(kVK_LeftArrow)
            || keyCode == Int64(kVK_RightArrow) || keyCode == Int64(kVK_UpArrow)
            || keyCode == Int64(kVK_DownArrow) || keyCode == Int64(kVK_Escape)
            || keyCode == Int64(kVK_Home) || keyCode == Int64(kVK_End)
            || keyCode == Int64(kVK_Return) || keyCode == Int64(kVK_Tab)
        {
            if keyCode == Int64(kVK_Return) || keyCode == Int64(kVK_Tab) {
                let chars = unicodeString(from: event)
                if !chars.isEmpty {
                    let action = core.onChar(chars)
                    maybeApply(action)
                } else {
                    core.reset()
                }
            } else {
                core.reset()
            }
            return Unmanaged.passUnretained(event)
        }

        let chars = unicodeString(from: event)
        if chars.isEmpty {
            return Unmanaged.passUnretained(event)
        }

        let action = core.onChar(chars)
        maybeApply(action)
        return Unmanaged.passUnretained(event)
    }

    private func maybeApply(_ action: CoreAction) {
        guard action.type == "replace" || action.type == "undo" else { return }
        pendingAction = action
        injecting = true
        flushPendingIfReady()
    }

    private func flushPendingIfReady() {
        guard let action = pendingAction, keysDown.isEmpty else { return }
        pendingAction = nil
        DispatchQueue.main.async { [weak self] in
            TextInjector.apply(action)
            if let layout = action.layout {
                self?.core.setLayout(layout)
            }
            self?.injecting = false
        }
    }

    func performManualConvert() {
        if FocusGuard.shouldIgnoreTyping() { return }
        let layout = InputSource.currentLayout() ?? "en"
        core.setLayout(layout)
        if let selected = FocusGuard.selectedText(), selected.count > 1 {
            let action = core.convertSelection(selected, layout: layout)
            maybeApply(action)
            return
        }
        let action = core.convertLast()
        maybeApply(action)
    }

    private func unicodeString(from event: CGEvent) -> String {
        var length = 0
        event.keyboardGetUnicodeString(maxStringLength: 0, actualStringLength: &length, unicodeString: nil)
        if length == 0 { return "" }
        var chars = [UniChar](repeating: 0, count: length)
        event.keyboardGetUnicodeString(maxStringLength: length, actualStringLength: &length, unicodeString: &chars)
        return String(utf16CodeUnits: chars, count: length)
    }

    private func matchesHotkey(_ event: CGEvent) -> Bool {
        let spec = SettingsStore.shared.hotkey.lowercased()
        let flags = event.flags
        let needsCmd = spec.contains("cmd") || spec.contains("command")
        let needsShift = spec.contains("shift")
        let needsCtrl = spec.contains("ctrl") || spec.contains("control")
        let needsAlt = spec.contains("alt") || spec.contains("option")
        if needsCmd != flags.contains(.maskCommand) { return false }
        if needsShift != flags.contains(.maskShift) { return false }
        if needsCtrl != flags.contains(.maskControl) { return false }
        if needsAlt != flags.contains(.maskAlternate) { return false }
        let key = spec.split(separator: "+").last.map(String.init) ?? "l"
        guard let scalar = key.unicodeScalars.first, key.count == 1 else { return false }
        let chars = unicodeString(from: event).lowercased()
        if chars == key { return true }
        // When Hebrew layout is active the hotkey letter may arrive as a Hebrew character.
        _ = scalar
        let keyCode = event.getIntegerValueField(.keyboardEventKeycode)
        return keyCode == Int64(kVK_ANSI_L) && key == "l"
    }
}
