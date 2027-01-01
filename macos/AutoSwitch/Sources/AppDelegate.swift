import AppKit
import ApplicationServices
import Foundation

final class AppDelegate: NSObject, NSApplicationDelegate {
    private var statusItem: NSStatusItem?
    private let core = CoreBridge()
    private var tap: EventTap?
    private var settingsController: SettingsWindowController?
    private var permissionTimer: Timer?

    func applicationDidFinishLaunching(_ notification: Notification) {
        NSApp.setActivationPolicy(.accessory)
        setupStatusItem()
        requestPermissionsIfNeeded()
        startTapIfPossible()
        NSWorkspace.shared.notificationCenter.addObserver(
            self,
            selector: #selector(appChanged),
            name: NSWorkspace.didActivateApplicationNotification,
            object: nil
        )
    }

    private func setupStatusItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let button = item.button {
            button.image = NSImage(systemSymbolName: "globe", accessibilityDescription: Loc.t("appName"))
            button.image?.isTemplate = true
        }
        item.menu = buildMenu()
        statusItem = item
    }

    private func buildMenu() -> NSMenu {
        let menu = NSMenu()
        let enabled = NSMenuItem(title: Loc.t("enabled"), action: #selector(toggleEnabled), keyEquivalent: "")
        enabled.state = SettingsStore.shared.enabled ? .on : .off
        enabled.target = self
        menu.addItem(enabled)
        let convert = NSMenuItem(title: Loc.t("convertLast"), action: #selector(convertLast), keyEquivalent: "")
        convert.target = self
        menu.addItem(convert)
        menu.addItem(.separator())
        let settings = NSMenuItem(title: Loc.t("settings"), action: #selector(openSettings), keyEquivalent: ",")
        settings.target = self
        menu.addItem(settings)
        menu.addItem(.separator())
        let quit = NSMenuItem(title: Loc.t("quit"), action: #selector(quit), keyEquivalent: "q")
        quit.target = self
        menu.addItem(quit)
        return menu
    }

    private func refreshMenu() {
        statusItem?.menu = buildMenu()
        statusItem?.button?.toolTip = SettingsStore.shared.enabled ? Loc.t("statusOn") : Loc.t("statusOff")
        core.applySettings()
    }

    private func requestPermissionsIfNeeded() {
        let opts = [kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String: true] as CFDictionary
        let trusted = AXIsProcessTrustedWithOptions(opts)
        if !trusted {
            let alert = NSAlert()
            alert.messageText = Loc.t("permissionTitle")
            alert.informativeText = Loc.t("permissionBody")
            alert.addButton(withTitle: Loc.t("openSettings"))
            alert.addButton(withTitle: Loc.t("later"))
            if alert.runModal() == .alertFirstButtonReturn {
                if let url = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility") {
                    NSWorkspace.shared.open(url)
                }
            }
        }
        permissionTimer = Timer.scheduledTimer(withTimeInterval: 2.0, repeats: true) { [weak self] _ in
            self?.startTapIfPossible()
        }
    }

    private func startTapIfPossible() {
        guard tap == nil else { return }
        guard AXIsProcessTrusted() else { return }
        let eventTap = EventTap(core: core)
        if eventTap.start() {
            tap = eventTap
            permissionTimer?.invalidate()
            permissionTimer = nil
        }
    }

    @objc private func toggleEnabled() {
        SettingsStore.shared.enabled.toggle()
        refreshMenu()
    }

    @objc private func convertLast() {
        tap?.performManualConvert()
    }

    @objc private func openSettings() {
        if settingsController == nil {
            let controller = SettingsWindowController()
            controller.onSave = { [weak self] in
                self?.refreshMenu()
            }
            settingsController = controller
        }
        settingsController?.reload()
        settingsController?.showWindow(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    @objc private func appChanged() {
        core.reset()
    }

    @objc private func quit() {
        tap?.stop()
        NSApp.terminate(nil)
    }
}
