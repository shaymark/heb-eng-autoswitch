import Foundation

struct CoreAction: Decodable {
    let type: String
    let delete: Int?
    let insert: String?
    let layout: String?
    let original: String?
}

final class CoreBridge {
    private var engine: OpaquePointer?

    init() {
        engine = autoswitch_engine_new()
        applySettings()
    }

    deinit {
        if let engine {
            autoswitch_engine_free(engine)
        }
    }

    func applySettings() {
        guard let engine else { return }
        autoswitch_engine_set_enabled(engine, SettingsStore.shared.enabled ? 1 : 0)
        autoswitch_engine_set_sensitivity(engine, Int32(SettingsStore.shared.sensitivity))
    }

    func setLayout(_ layout: String) {
        guard let engine else { return }
        autoswitch_engine_set_layout(engine, layout == "he" ? 1 : 0)
    }

    func reset() {
        guard let engine else { return }
        autoswitch_engine_reset(engine)
    }

    func onChar(_ text: String) -> CoreAction {
        guard let engine else { return CoreAction(type: "none", delete: nil, insert: nil, layout: nil, original: nil) }
        return decode(text.withCString { autoswitch_engine_on_char(engine, $0) })
    }

    func onBackspace() -> CoreAction {
        guard let engine else { return CoreAction(type: "none", delete: nil, insert: nil, layout: nil, original: nil) }
        return decode(autoswitch_engine_on_backspace(engine))
    }

    func convertLast() -> CoreAction {
        guard let engine else { return CoreAction(type: "none", delete: nil, insert: nil, layout: nil, original: nil) }
        return decode(autoswitch_engine_convert_last(engine))
    }

    func convertSelection(_ text: String, layout: String) -> CoreAction {
        decode(text.withCString { autoswitch_convert_selection($0, layout == "he" ? 1 : 0) })
    }

    private func decode(_ ptr: UnsafeMutablePointer<CChar>?) -> CoreAction {
        guard let ptr else {
            return CoreAction(type: "none", delete: nil, insert: nil, layout: nil, original: nil)
        }
        defer { autoswitch_string_free(ptr) }
        let json = String(cString: ptr)
        let data = Data(json.utf8)
        return (try? JSONDecoder().decode(CoreAction.self, from: data))
            ?? CoreAction(type: "none", delete: nil, insert: nil, layout: nil, original: nil)
    }
}
