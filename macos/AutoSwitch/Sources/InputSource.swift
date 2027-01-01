import Carbon
import Foundation

enum InputSource {
    static func currentLayout() -> String? {
        guard let source = TISCopyCurrentKeyboardInputSource()?.takeRetainedValue() else {
            return nil
        }
        return layout(of: source)
    }

    static func select(_ layout: String) {
        guard let list = TISCreateInputSourceList(nil, false)?.takeRetainedValue() as? [TISInputSource] else {
            return
        }
        for source in list {
            if Self.layout(of: source) == layout {
                TISSelectInputSource(source)
                return
            }
        }
    }

    private static func layout(of source: TISInputSource) -> String? {
        guard let raw = TISGetInputSourceProperty(source, kTISPropertyInputSourceLanguages) else {
            return nil
        }
        let languages = Unmanaged<CFArray>.fromOpaque(raw).takeUnretainedValue() as? [String] ?? []
        if languages.contains(where: { $0.hasPrefix("he") || $0.hasPrefix("iw") }) {
            return "he"
        }
        if languages.contains(where: { $0.hasPrefix("en") }) {
            return "en"
        }
        if let idRaw = TISGetInputSourceProperty(source, kTISPropertyInputSourceID) {
            let ident = Unmanaged<CFString>.fromOpaque(idRaw).takeUnretainedValue() as String
            let lower = ident.lowercased()
            if lower.contains("hebrew") || lower.contains("israeli") {
                return "he"
            }
            if lower.contains("abc") || lower.contains("us") || lower.contains("british") {
                return "en"
            }
        }
        return nil
    }
}
