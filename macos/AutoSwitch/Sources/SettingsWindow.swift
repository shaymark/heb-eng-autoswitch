import AppKit
import Foundation

final class SettingsWindowController: NSWindowController {
    private let enabledBox = NSButton(checkboxWithTitle: "", target: nil, action: nil)
    private let launchBox = NSButton(checkboxWithTitle: "", target: nil, action: nil)
    private let sensitivity = NSSlider(value: 3, minValue: 1, maxValue: 5, target: nil, action: nil)
    private let hotkeyField = NSTextField(string: "")
    private let excludedView = NSTextView()
    private let languagePopup = NSPopUpButton()
    private let privacyLabel = NSTextField(labelWithString: "")
    var onSave: (() -> Void)?

    convenience init() {
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 520, height: 520),
            styleMask: [.titled, .closable],
            backing: .buffered,
            defer: false
        )
        self.init(window: window)
        window.center()
        buildUI()
        reload()
    }

    func reload() {
        window?.title = Loc.t("settingsTitle")
        window?.contentView?.userInterfaceLayoutDirection = Loc.isRTL ? .rightToLeft : .leftToRight
        enabledBox.title = Loc.t("enableAuto")
        launchBox.title = Loc.t("launchAtLogin")
        privacyLabel.stringValue = Loc.t("privacy")
        enabledBox.state = SettingsStore.shared.enabled ? .on : .off
        launchBox.state = SettingsStore.shared.launchAtLogin ? .on : .off
        sensitivity.doubleValue = Double(SettingsStore.shared.sensitivity)
        hotkeyField.stringValue = SettingsStore.shared.hotkey
        excludedView.string = SettingsStore.shared.excludedApps.joined(separator: "\n")
        languagePopup.removeAllItems()
        languagePopup.addItems(withTitles: [Loc.t("hebrew"), Loc.t("english")])
        languagePopup.selectItem(at: Loc.language == "en" ? 1 : 0)
    }

    private func buildUI() {
        guard let content = window?.contentView else { return }
        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 10
        stack.translatesAutoresizingMaskIntoConstraints = false
        content.addSubview(stack)
        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: content.leadingAnchor, constant: 20),
            stack.trailingAnchor.constraint(equalTo: content.trailingAnchor, constant: -20),
            stack.topAnchor.constraint(equalTo: content.topAnchor, constant: 20),
            stack.bottomAnchor.constraint(lessThanOrEqualTo: content.bottomAnchor, constant: -20),
        ])

        enabledBox.setButtonType(.switch)
        launchBox.setButtonType(.switch)
        sensitivity.numberOfTickMarks = 5
        sensitivity.allowsTickMarkValuesOnly = true

        let sensitivityRow = NSStackView(views: [
            NSTextField(labelWithString: Loc.t("conservative")),
            sensitivity,
            NSTextField(labelWithString: Loc.t("aggressive")),
        ])
        sensitivityRow.orientation = .horizontal

        excludedView.isRichText = false
        excludedView.font = NSFont.monospacedSystemFont(ofSize: 12, weight: .regular)
        let scroll = NSScrollView()
        scroll.hasVerticalScroller = true
        scroll.documentView = excludedView
        scroll.translatesAutoresizingMaskIntoConstraints = false
        scroll.heightAnchor.constraint(equalToConstant: 160).isActive = true
        scroll.widthAnchor.constraint(equalToConstant: 470).isActive = true

        languagePopup.target = self
        languagePopup.action = #selector(languageChanged)

        let save = NSButton(title: Loc.t("save"), target: self, action: #selector(saveClicked))
        save.bezelStyle = .rounded
        let close = NSButton(title: Loc.t("close"), target: self, action: #selector(closeClicked))
        close.bezelStyle = .rounded
        let buttons = NSStackView(views: [save, close])
        buttons.orientation = .horizontal

        privacyLabel.textColor = .secondaryLabelColor
        privacyLabel.maximumNumberOfLines = 3

        stack.addArrangedSubview(enabledBox)
        stack.addArrangedSubview(NSTextField(labelWithString: Loc.t("sensitivity")))
        stack.addArrangedSubview(sensitivityRow)
        stack.addArrangedSubview(NSTextField(labelWithString: Loc.t("hotkey")))
        stack.addArrangedSubview(hotkeyField)
        hotkeyField.widthAnchor.constraint(equalToConstant: 240).isActive = true
        stack.addArrangedSubview(NSTextField(labelWithString: Loc.t("excluded")))
        stack.addArrangedSubview(scroll)
        stack.addArrangedSubview(launchBox)
        stack.addArrangedSubview(NSTextField(labelWithString: Loc.t("language")))
        stack.addArrangedSubview(languagePopup)
        stack.addArrangedSubview(privacyLabel)
        stack.addArrangedSubview(buttons)
    }

    @objc private func languageChanged() {
        Loc.language = languagePopup.indexOfSelectedItem == 1 ? "en" : "he"
        reload()
        onSave?()
    }

    @objc private func saveClicked() {
        SettingsStore.shared.enabled = enabledBox.state == .on
        SettingsStore.shared.launchAtLogin = launchBox.state == .on
        SettingsStore.shared.sensitivity = Int(sensitivity.doubleValue.rounded())
        SettingsStore.shared.hotkey = hotkeyField.stringValue.trimmingCharacters(in: .whitespacesAndNewlines)
        let apps = excludedView.string
            .split(whereSeparator: \.isNewline)
            .map { $0.trimmingCharacters(in: .whitespaces) }
            .filter { !$0.isEmpty }
        SettingsStore.shared.excludedApps = apps
        onSave?()
        window?.close()
    }

    @objc private func closeClicked() {
        window?.close()
    }
}
