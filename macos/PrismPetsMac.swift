/*
 * Prism Pets — Zero-Injection Standalone macOS Desktop Pets
 * Copyright (C) 2026 Ming12727 (https://github.com/Ming12727)
 * SPDX-License-Identifier: GPL-3.0-only
 * Derived from RMvdesi/obsidian-prism (https://github.com/RMvdesi/obsidian-prism).
 */

import Cocoa
import WebKit
import Carbon
import CoreGraphics
import IOKit.ps

private let wakeNotificationName = Notification.Name("io.github.ming12727.prismpets.wake")
private let launchAgentLabel = "io.github.ming12727.prismpets"
private let defaultStripHeight: CGFloat = 340
private let minStageWidth: CGFloat = 300
private let minStageHeight: CGFloat = 160
private let afkDozeSeconds: TimeInterval = 15 * 60

struct AppConfig: Codable {
    var mascot: String = "crab"
    var camp: String = "gemini"
    var winter: Bool = false
    var habitat: String = "auto"
    var theme: String = "dark"
    var autoDoze: Bool = true
    var clickSound: Bool = true
    var streaming: Bool = false
    var topMost: Bool = true
    var clickThroughLocked: Bool = false
    var bottomOffset: Int = 0
    var customPosition: Bool = false
    var windowX: Int = 0
    var windowY: Int = 0
    var windowWidth: Int = 0
    var windowHeight: Int = 340
    var keyboardSync: Bool = false
    var slashAutoRotate: Bool = true
    var windowPerch: Bool = false
    var autoHideFullscreen: Bool = true
    var batteryMood: Bool = true
    var musicSync: Bool = false
    var breakReminderMinutes: Int = 0
    var focusSign: String = ""
    var focusSignPinned: Bool = false

    init() {}

    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        mascot = (try? c.decode(String.self, forKey: .mascot)) ?? "crab"
        camp = (try? c.decode(String.self, forKey: .camp)) ?? "gemini"
        winter = (try? c.decode(Bool.self, forKey: .winter)) ?? false
        habitat = (try? c.decode(String.self, forKey: .habitat)) ?? "auto"
        theme = (try? c.decode(String.self, forKey: .theme)) ?? "dark"
        autoDoze = (try? c.decode(Bool.self, forKey: .autoDoze)) ?? true
        clickSound = (try? c.decode(Bool.self, forKey: .clickSound)) ?? true
        streaming = (try? c.decode(Bool.self, forKey: .streaming)) ?? false
        topMost = (try? c.decode(Bool.self, forKey: .topMost)) ?? true
        clickThroughLocked = (try? c.decode(Bool.self, forKey: .clickThroughLocked)) ?? false
        bottomOffset = (try? c.decode(Int.self, forKey: .bottomOffset)) ?? 0
        customPosition = (try? c.decode(Bool.self, forKey: .customPosition)) ?? false
        windowX = (try? c.decode(Int.self, forKey: .windowX)) ?? 0
        windowY = (try? c.decode(Int.self, forKey: .windowY)) ?? 0
        windowWidth = (try? c.decode(Int.self, forKey: .windowWidth)) ?? 0
        windowHeight = (try? c.decode(Int.self, forKey: .windowHeight)) ?? 340
        keyboardSync = (try? c.decode(Bool.self, forKey: .keyboardSync)) ?? false
        slashAutoRotate = (try? c.decode(Bool.self, forKey: .slashAutoRotate)) ?? true
        windowPerch = (try? c.decode(Bool.self, forKey: .windowPerch)) ?? false
        autoHideFullscreen = (try? c.decode(Bool.self, forKey: .autoHideFullscreen)) ?? true
        batteryMood = (try? c.decode(Bool.self, forKey: .batteryMood)) ?? true
        musicSync = false
        breakReminderMinutes = (try? c.decode(Int.self, forKey: .breakReminderMinutes)) ?? 0
        focusSign = (try? c.decode(String.self, forKey: .focusSign)) ?? ""
        focusSignPinned = (try? c.decode(Bool.self, forKey: .focusSignPinned)) ?? false
    }

    func toDictionary() -> [String: Any] {
        return [
            "mascot": mascot,
            "camp": camp,
            "winter": winter,
            "habitat": habitat,
            "theme": theme,
            "autoDoze": autoDoze,
            "clickSound": clickSound,
            "streaming": streaming,
            "topMost": topMost,
            "clickThroughLocked": clickThroughLocked,
            "bottomOffset": bottomOffset,
            "customPosition": customPosition,
            "windowX": windowX,
            "windowY": windowY,
            "windowWidth": windowWidth,
            "windowHeight": windowHeight,
            "keyboardSync": keyboardSync,
            "slashAutoRotate": slashAutoRotate,
            "windowPerch": windowPerch,
            "autoHideFullscreen": autoHideFullscreen,
            "batteryMood": batteryMood,
            "musicSync": false,
            "breakReminderMinutes": breakReminderMinutes,
            "focusSign": focusSign,
            "focusSignPinned": focusSignPinned,
        ]
    }
}

final class PetOverlayPanel: NSPanel {
    override var canBecomeKey: Bool { return true }
    override var canBecomeMain: Bool { return false }
}

private enum ResizeEdge {
    case none, left, right, top, bottom, topLeft, topRight, bottomLeft, bottomRight
}

final class AppDelegate: NSObject, NSApplicationDelegate, WKScriptMessageHandler, WKNavigationDelegate, NSMenuDelegate {
    private let supportDir: URL
    private let configUrl: URL
    private let bondUrl: URL
    private var cfg = AppConfig()

    private var panel: PetOverlayPanel!
    private var webView: WKWebView!
    private var statusItem: NSStatusItem!
    private var statusMenu: NSMenu!
    private var quickMenu: NSMenu?

    private var hitRects: [[Double]] = []
    private var jsViewportW: Double = 1
    private var jsViewportH: Double = 1
    private var jsDragging = false
    private var jsAirborne = false
    private var modalOpen = false
    private var moveMode = false
    private var isReady = false
    private var quickMenuOpen = false

    private var bossHidden = false
    private var fullscreenHidden = false
    private var effectiveHidden = false
    private var isPerchedOnWindow = false
    private var afkDozing = false
    private var resumeDozing = false
    private var resumeGraceUntil = Date.distantPast
    private var resumeBaselineIdle: TimeInterval = 0
    private var resumeBaselineCaptured = false

    private var powerInitialized = false
    private var lastOnAC = true
    private var lowBatteryNotified = false

    private var activeWorkSeconds = 0
    private var breakPromptActive = false

    private var hitTimer: Timer?
    private var idleTimer: Timer?
    private var perchTimer: Timer?
    private var globalKeyMonitor: Any?
    private var localMouseMonitor: Any?
    private var lastLeftDownEvent: NSEvent?
    private var lastTypeSignalAt: TimeInterval = 0
    private var lastPunctSignalAt: TimeInterval = 0

    private var resizeEdge: ResizeEdge = .none
    private var resizeStartMouse: NSPoint = .zero
    private var resizeStartFrame: NSRect = .zero

    private var hotKeyRef: EventHotKeyRef?
    private var eventHandlerRef: EventHandlerRef?

    override init() {
        let fm = FileManager.default
        let appSup = fm.urls(for: .applicationSupportDirectory, in: .userDomainMask).first!
        supportDir = appSup.appendingPathComponent("PrismPets", isDirectory: true)
        configUrl = supportDir.appendingPathComponent("config.json")
        bondUrl = supportDir.appendingPathComponent("bond.json")
        super.init()
        try? fm.createDirectory(at: supportDir, withIntermediateDirectories: true)
        cfg = loadConfig()
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        if checkAndWakeExistingInstance() {
            NSApp.terminate(nil)
            return
        }

        DistributedNotificationCenter.default().addObserver(
            self,
            selector: #selector(handleExternalWake),
            name: wakeNotificationName,
            object: nil
        )

        setupPanelAndWebView()
        setupStatusBar()
        setupLocalMouseMonitor()
        registerBossHotKey()
        registerSleepWakeNotifications()

        if cfg.keyboardSync {
            setKeyboardSyncEnabled(true, promptPermission: false)
        }

        hitTimer = Timer.scheduledTimer(withTimeInterval: 1.0 / 30.0, repeats: true) { [weak self] _ in
            self?.updateClickThrough()
        }
        idleTimer = Timer.scheduledTimer(withTimeInterval: 1.0, repeats: true) { [weak self] _ in
            self?.onIdleTimerTick()
        }
        syncPerchTimerState()
    }

    func applicationWillTerminate(_ notification: Notification) {
        hitTimer?.invalidate()
        idleTimer?.invalidate()
        perchTimer?.invalidate()
        if let m = globalKeyMonitor { NSEvent.removeMonitor(m) }
        if let m = localMouseMonitor { NSEvent.removeMonitor(m) }
        if let hk = hotKeyRef { UnregisterEventHotKey(hk) }
        if let eh = eventHandlerRef { RemoveEventHandler(eh) }
        DistributedNotificationCenter.default().removeObserver(self)
        NSWorkspace.shared.notificationCenter.removeObserver(self)
    }

    private func checkAndWakeExistingInstance() -> Bool {
        guard let bundleId = Bundle.main.bundleIdentifier else { return false }
        let myPid = ProcessInfo.processInfo.processIdentifier
        let others = NSRunningApplication.runningApplications(withBundleIdentifier: bundleId)
            .filter { $0.processIdentifier != myPid }
        if !others.isEmpty {
            DistributedNotificationCenter.default().postNotificationName(
                wakeNotificationName,
                object: nil,
                userInfo: nil,
                deliverImmediately: true
            )
            return true
        }
        return false
    }

    @objc private func handleExternalWake() {
        if bossHidden { setBossHidden(false) }
        sendDemo("wake")
        sendDemo("theater")
    }

    private func setupPanelAndWebView() {
        let initialFrame = computeTargetWindowFrame()
        panel = PetOverlayPanel(
            contentRect: initialFrame,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = false
        panel.level = cfg.topMost ? .floating : .normal
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
        panel.isMovableByWindowBackground = false
        panel.ignoresMouseEvents = false
        panel.hidesOnDeactivate = false
        panel.acceptsMouseMovedEvents = true

        let contentController = WKUserContentController()
        contentController.add(self, name: "prismPets")

        let wkCfg = WKWebViewConfiguration()
        wkCfg.userContentController = contentController
        wkCfg.preferences.setValue(true, forKey: "allowFileAccessFromFileURLs")

        webView = WKWebView(frame: NSRect(origin: .zero, size: initialFrame.size), configuration: wkCfg)
        webView.autoresizingMask = [.width, .height]
        webView.navigationDelegate = self
        webView.setValue(false, forKey: "drawsBackground")
        webView.allowsMagnification = false
        webView.allowsBackForwardNavigationGestures = false

        panel.contentView = webView
        panel.orderFrontRegardless()

        if let webDir = Bundle.main.resourceURL?.appendingPathComponent("web", isDirectory: true) {
            let indexUrl = webDir.appendingPathComponent("index.html")
            webView.loadFileURL(indexUrl, allowingReadAccessTo: webDir)
        }
    }

    private func primaryVisibleFrame() -> NSRect {
        return (NSScreen.main ?? NSScreen.screens.first)?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1280, height: 800)
    }

    private func computeTargetWindowFrame() -> NSRect {
        let wa = primaryVisibleFrame()
        if modalOpen {
            let cur = panel?.screen?.visibleFrame ?? wa
            return cur
        }
        let h: CGFloat = cfg.windowHeight >= Int(minStageHeight)
            ? min(CGFloat(cfg.windowHeight), wa.height)
            : min(defaultStripHeight, wa.height)
        let w: CGFloat = cfg.windowWidth >= Int(minStageWidth)
            ? min(CGFloat(cfg.windowWidth), NSScreen.screens.reduce(0) { $0 + $1.frame.width })
            : wa.width

        if cfg.customPosition {
            var x = CGFloat(cfg.windowX)
            var y = CGFloat(cfg.windowY)
            let union = NSScreen.screens.reduce(wa) { $0.union($1.frame) }
            if x + w < union.minX + 120 { x = union.minX + 120 - w }
            if x > union.maxX - 120 { x = union.maxX - 120 }
            if y < union.minY - h + 80 { y = union.minY }
            if y > union.maxY - 80 { y = union.maxY - 80 }
            return NSRect(x: x, y: y, width: w, height: h)
        }
        let x = wa.minX + (wa.width - w) * 0.5
        let y = max(wa.minY, wa.minY + CGFloat(cfg.bottomOffset))
        return NSRect(x: x, y: y, width: w, height: h)
    }

    private func applyWindowBounds() {
        guard panel != nil else { return }
        let frame = computeTargetWindowFrame()
        panel.setFrame(frame, display: true)
        sendBoundsUpdated()
    }

    private func updateClickThrough() {
        guard panel != nil, !effectiveHidden else { return }
        if moveMode || modalOpen || quickMenuOpen {
            if panel.ignoresMouseEvents { panel.ignoresMouseEvents = false }
            return
        }
        if cfg.clickThroughLocked {
            if !panel.ignoresMouseEvents { panel.ignoresMouseEvents = true }
            return
        }
        if jsDragging || jsAirborne || resizeEdge != .none {
            if panel.ignoresMouseEvents { panel.ignoresMouseEvents = false }
            return
        }

        let mouse = NSEvent.mouseLocation
        let pf = panel.frame
        guard pf.contains(mouse), !hitRects.isEmpty else {
            if !panel.ignoresMouseEvents { panel.ignoresMouseEvents = true }
            return
        }

        let localX = mouse.x - pf.minX
        let localYFromTop = pf.maxY - mouse.y
        let sx = max(1, jsViewportW) / max(1, Double(pf.width))
        let sy = max(1, jsViewportH) / max(1, Double(pf.height))
        let cssX = Double(localX) * sx
        let cssY = Double(localYFromTop) * sy

        var hit = false
        for r in hitRects where r.count >= 4 {
            if cssX >= r[0] && cssX <= r[2] && cssY >= r[1] && cssY <= r[3] {
                hit = true
                break
            }
        }
        if panel.ignoresMouseEvents == hit {
            panel.ignoresMouseEvents = !hit
        }
    }

    private func detectResizeEdge(at localPt: NSPoint, size: NSSize) -> ResizeEdge {
        let edge: CGFloat = 10
        let corner: CGFloat = 16
        let leftC = localPt.x <= corner
        let rightC = localPt.x >= size.width - corner
        let bottomC = localPt.y <= corner
        let topC = localPt.y >= size.height - corner
        if topC && leftC { return .topLeft }
        if topC && rightC { return .topRight }
        if bottomC && leftC { return .bottomLeft }
        if bottomC && rightC { return .bottomRight }
        if localPt.x <= edge { return .left }
        if localPt.x >= size.width - edge { return .right }
        if localPt.y >= size.height - edge { return .top }
        if localPt.y <= edge { return .bottom }
        return .none
    }

    private func cursorForEdge(_ edge: ResizeEdge) -> NSCursor? {
        switch edge {
        case .left, .right: return .resizeLeftRight
        case .top, .bottom: return .resizeUpDown
        case .topLeft, .bottomRight, .topRight, .bottomLeft: return .crosshair
        case .none: return nil
        }
    }

    private func setupLocalMouseMonitor() {
        localMouseMonitor = NSEvent.addLocalMonitorForEvents(
            matching: [.leftMouseDown, .leftMouseDragged, .leftMouseUp, .mouseMoved]
        ) { [weak self] event in
            guard let self = self, self.panel != nil, event.window === self.panel else { return event }
            if event.type == .leftMouseDown {
                self.lastLeftDownEvent = event
                if self.moveMode && !self.modalOpen {
                    let edge = self.detectResizeEdge(at: event.locationInWindow, size: self.panel.frame.size)
                    if edge != .none {
                        self.resizeEdge = edge
                        self.resizeStartMouse = NSEvent.mouseLocation
                        self.resizeStartFrame = self.panel.frame
                        return nil
                    }
                }
            } else if event.type == .mouseMoved && self.moveMode && !self.modalOpen {
                let edge = self.detectResizeEdge(at: event.locationInWindow, size: self.panel.frame.size)
                if let c = self.cursorForEdge(edge) {
                    c.set()
                }
            } else if event.type == .leftMouseDragged && self.resizeEdge != .none {
                let cur = NSEvent.mouseLocation
                let dx = cur.x - self.resizeStartMouse.x
                let dy = cur.y - self.resizeStartMouse.y
                var f = self.resizeStartFrame

                switch self.resizeEdge {
                case .left, .topLeft, .bottomLeft:
                    let newW = max(minStageWidth, f.width - dx)
                    f.origin.x = f.maxX - newW
                    f.size.width = newW
                case .right, .topRight, .bottomRight:
                    f.size.width = max(minStageWidth, f.width + dx)
                default:
                    break
                }

                switch self.resizeEdge {
                case .bottom, .bottomLeft, .bottomRight:
                    let newH = max(minStageHeight, f.height - dy)
                    f.origin.y = f.maxY - newH
                    f.size.height = newH
                case .top, .topLeft, .topRight:
                    f.size.height = max(minStageHeight, f.height + dy)
                default:
                    break
                }

                self.panel.setFrame(f, display: true)
                self.sendBoundsUpdated()
                return nil
            } else if event.type == .leftMouseUp && self.resizeEdge != .none {
                self.resizeEdge = .none
                self.persistCurrentPanelBounds()
                self.sendBoundsUpdated()
                return nil
            }
            return event
        }
    }

    private func persistCurrentPanelBounds() {
        let f = panel.frame
        cfg.customPosition = true
        cfg.windowX = Int(round(f.origin.x))
        cfg.windowY = Int(round(f.origin.y))
        cfg.windowWidth = Int(round(f.size.width))
        cfg.windowHeight = Int(round(f.size.height))
        saveConfig()
    }

    // MARK: - WKNavigationDelegate & WKScriptMessageHandler

    func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) {
        sendConfigToWeb()
    }

    func userContentController(_ userContentController: WKUserContentController, didReceive message: WKScriptMessage) {
        guard message.name == "prismPets", let msg = message.body as? [String: Any] else { return }
        let type = (msg["type"] as? String) ?? ""

        switch type {
        case "hitboxes":
            jsViewportW = max(1, (msg["vw"] as? Double) ?? Double((msg["vw"] as? Int) ?? 1))
            jsViewportH = max(1, (msg["vh"] as? Double) ?? Double((msg["vh"] as? Int) ?? 1))
            jsDragging = (msg["dragging"] as? Bool) ?? false
            jsAirborne = (msg["airborne"] as? Bool) ?? false
            let mOpen = (msg["modalOpen"] as? Bool) ?? false
            if let rawRects = msg["rects"] as? [[Any]] {
                hitRects = rawRects.compactMap { arr in
                    guard arr.count >= 4 else { return nil }
                    return arr.prefix(4).map { v in
                        if let d = v as? Double { return d }
                        if let i = v as? Int { return Double(i) }
                        return 0
                    }
                }
            }
            if mOpen != modalOpen {
                setModalOpen(mOpen)
            }
            updateClickThrough()

        case "ready":
            isReady = true
            sendConfigToWeb()
            updateClickThrough()

        case "modal":
            setModalOpen((msg["open"] as? Bool) ?? false)

        case "setMoveMode":
            setMoveMode((msg["enabled"] as? Bool) ?? false)

        case "startWindowDrag":
            if let evt = lastLeftDownEvent {
                panel.performDrag(with: evt)
                persistCurrentPanelBounds()
                sendBoundsUpdated()
            }

        case "setWindowWidth":
            let w = (msg["width"] as? Int) ?? 0
            setStageWidth(w)

        case "snapPosition":
            snapWindowPosition((msg["preset"] as? String) ?? "reset")

        case "configPatch":
            if let patch = msg["patch"] as? [String: Any] {
                applyConfigPatch(patch)
            }

        case "bridge":
            handleBridgeCall(msg)

        case "breakAck":
            breakPromptActive = false
            activeWorkSeconds = 0

        case "editFocusSign":
            showFocusSignDialog()

        case "openQuickMenu":
            let hasTower = (msg["hasTower"] as? Bool) ?? false
            showQuickContextMenu(hasTower: hasTower)

        default:
            break
        }
    }

    private func postToWeb(_ obj: [String: Any]) {
        guard let webView = webView,
              let data = try? JSONSerialization.data(withJSONObject: obj, options: []),
              let jsonStr = String(data: data, encoding: .utf8) else { return }
        DispatchQueue.main.async {
            webView.evaluateJavaScript("window.__prismPetsHostMessage && window.__prismPetsHostMessage(\(jsonStr));", completionHandler: nil)
        }
    }

    private func sendConfigToWeb() {
        postToWeb(["type": "applyConfig", "config": cfg.toDictionary()])
    }

    private func sendDemo(_ cmd: String) {
        postToWeb(["type": "demo", "cmd": cmd])
    }

    private func sendSystemDoze(_ active: Bool, mode: String) {
        postToWeb(["type": "systemDoze", "active": active, "mode": mode])
    }

    private func sendOpenCodex() {
        if moveMode { setMoveMode(false) }
        postToWeb(["type": "openCodex"])
    }

    private func sendBoundsUpdated() {
        let f = panel.frame
        postToWeb([
            "type": "boundsUpdated",
            "x": Int(round(f.origin.x)),
            "y": Int(round(f.origin.y)),
            "width": Int(round(f.size.width)),
            "height": Int(round(f.size.height)),
            "fullWidth": cfg.windowWidth == 0,
        ])
    }

    private func setModalOpen(_ open: Bool) {
        guard modalOpen != open else { return }
        modalOpen = open
        applyWindowBounds()
        updateEffectiveHidden()
        if modalOpen {
            panel.makeKeyAndOrderFront(nil)
            NSApp.activate(ignoringOtherApps: true)
        }
        updateClickThrough()
    }

    private func setMoveMode(_ on: Bool) {
        moveMode = on
        if on && cfg.windowPerch {
            cfg.windowPerch = false
            isPerchedOnWindow = false
            syncPerchTimerState()
            saveConfig()
        }
        if on && cfg.clickThroughLocked {
            cfg.clickThroughLocked = false
            saveConfig()
        }
        updateEffectiveHidden()
        updateClickThrough()
        let f = panel.frame
        postToWeb([
            "type": "moveMode",
            "enabled": on,
            "x": Int(round(f.origin.x)),
            "y": Int(round(f.origin.y)),
            "width": Int(round(f.size.width)),
            "height": Int(round(f.size.height)),
            "fullWidth": cfg.windowWidth == 0,
        ])
        if on {
            panel.makeKeyAndOrderFront(nil)
            NSApp.activate(ignoringOtherApps: true)
        }
    }

    private func setStageWidth(_ targetWidth: Int) {
        let newW = targetWidth >= Int(minStageWidth) ? targetWidth : 0
        if cfg.customPosition {
            let oldCenterX = panel.frame.midX
            let actualNewW = newW > 0 ? CGFloat(newW) : primaryVisibleFrame().width
            cfg.windowX = Int(round(oldCenterX - actualNewW * 0.5))
            cfg.windowY = Int(round(panel.frame.origin.y))
        }
        cfg.windowWidth = newW
        saveConfig()
        applyWindowBounds()
    }

    private func snapWindowPosition(_ preset: String) {
        let wa = primaryVisibleFrame()
        switch preset {
        case "taskbar":
            cfg.customPosition = false
            cfg.bottomOffset = 0
        case "offset60":
            cfg.customPosition = false
            cfg.bottomOffset = 60
        case "offset150":
            cfg.customPosition = false
            cfg.bottomOffset = 150
        case "center":
            let w = cfg.windowWidth >= Int(minStageWidth) ? min(CGFloat(cfg.windowWidth), wa.width) : wa.width
            let h = cfg.windowHeight >= Int(minStageHeight) ? min(CGFloat(cfg.windowHeight), wa.height) : min(defaultStripHeight, wa.height)
            cfg.customPosition = true
            cfg.windowX = Int(round(wa.minX + (wa.width - w) * 0.5))
            cfg.windowY = Int(round(wa.minY + (wa.height - h) * 0.5))
        default:
            cfg.customPosition = false
            cfg.bottomOffset = 0
            cfg.windowWidth = 0
            cfg.windowHeight = Int(defaultStripHeight)
        }
        saveConfig()
        applyWindowBounds()
    }

    private func applyConfigPatch(_ patch: [String: Any]) {
        if let v = patch["mascot"] as? String { cfg.mascot = v }
        if let v = patch["camp"] as? String { cfg.camp = v }
        if let v = patch["winter"] as? Bool { cfg.winter = v }
        if let v = patch["habitat"] as? String { cfg.habitat = v }
        if let v = patch["theme"] as? String { cfg.theme = v }
        if let v = patch["autoDoze"] as? Bool {
            cfg.autoDoze = v
            if !v && (afkDozing || resumeDozing) {
                let prevMode = resumeDozing ? "resume" : "afk"
                afkDozing = false
                resumeDozing = false
                resumeBaselineCaptured = false
                sendSystemDoze(false, mode: prevMode)
            }
        }
        if let v = patch["clickSound"] as? Bool { cfg.clickSound = v }
        if let v = patch["streaming"] as? Bool { cfg.streaming = v }
        if let v = patch["clickThroughLocked"] as? Bool { cfg.clickThroughLocked = v }
        if let v = patch["keyboardSync"] as? Bool {
            cfg.keyboardSync = v
            setKeyboardSyncEnabled(v, promptPermission: v)
        }
        if let v = patch["slashAutoRotate"] as? Bool { cfg.slashAutoRotate = v }
        if let v = patch["windowPerch"] as? Bool {
            cfg.windowPerch = v
            if v && moveMode { setMoveMode(false) }
            syncPerchTimerState()
        }
        if let v = patch["autoHideFullscreen"] as? Bool {
            cfg.autoHideFullscreen = v
            updateEffectiveHidden()
        }
        if let v = patch["batteryMood"] as? Bool { cfg.batteryMood = v }
        if let v = patch["breakReminderMinutes"] as? Int {
            cfg.breakReminderMinutes = max(0, v)
            activeWorkSeconds = 0
            breakPromptActive = false
        }
        if let v = patch["focusSign"] as? String { cfg.focusSign = v }
        if let v = patch["focusSignPinned"] as? Bool { cfg.focusSignPinned = v }
        saveConfig()
        updateClickThrough()
    }

    private func handleBridgeCall(_ msg: [String: Any]) {
        let id = (msg["id"] as? String) ?? ""
        let action = (msg["action"] as? String) ?? ""
        let payload = msg["payload"] as? [String: Any]
        var result: [String: Any] = ["ok": false]

        if action == "mascot-bond-load" {
            if let data = try? Data(contentsOf: bondUrl),
               let snap = try? JSONSerialization.jsonObject(with: data, options: []) {
                result = ["ok": true, "exists": true, "snapshot": snap]
            } else {
                result = ["ok": true, "exists": false, "snapshot": [String: Any]()]
            }
        } else if action == "mascot-bond-sync" {
            if let snap = payload?["snapshot"],
               let data = try? JSONSerialization.data(withJSONObject: snap, options: []) {
                try? data.write(to: bondUrl, options: .atomic)
                result = ["ok": true]
            }
        }

        postToWeb(["type": "bridgeReply", "id": id, "result": result])
    }

    // MARK: - Boss Key, Fullscreen Avoidance, Perch, Sleep/Wake, AFK, Battery

    private func registerBossHotKey() {
        var spec = EventTypeSpec(eventClass: OSType(kEventClassKeyboard), eventKind: UInt32(kEventHotKeyPressed))
        let callback: EventHandlerUPP = { _, _, userData in
            guard let ptr = userData else { return noErr }
            let me = Unmanaged<AppDelegate>.fromOpaque(ptr).takeUnretainedValue()
            DispatchQueue.main.async {
                me.setBossHidden(!me.bossHidden)
            }
            return noErr
        }
        InstallEventHandler(
            GetApplicationEventTarget(),
            callback,
            1,
            &spec,
            Unmanaged.passUnretained(self).toOpaque(),
            &eventHandlerRef
        )
        let hotKeyId = EventHotKeyID(signature: OSType(0x50504554), id: 1) // "PPET"
        RegisterEventHotKey(
            UInt32(kVK_ANSI_P),
            UInt32(cmdKey | optionKey),
            hotKeyId,
            GetApplicationEventTarget(),
            0,
            &hotKeyRef
        )
    }

    private func setBossHidden(_ hide: Bool) {
        bossHidden = hide
        updateEffectiveHidden()
    }

    private func updateEffectiveHidden() {
        let nextHidden = bossHidden || (cfg.autoHideFullscreen && fullscreenHidden && !moveMode && !modalOpen)
        guard nextHidden != effectiveHidden else { return }
        effectiveHidden = nextHidden
        if nextHidden {
            panel.orderOut(nil)
            postToWeb(["type": "hostVisibility", "hidden": true])
        } else {
            panel.orderFrontRegardless()
            postToWeb(["type": "hostVisibility", "hidden": false])
            updateClickThrough()
        }
    }

    private func frontmostNormalWindowRectCG() -> (rect: CGRect, owner: String)? {
        let myPid = ProcessInfo.processInfo.processIdentifier
        guard let list = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements], kCGNullWindowID) as? [[String: Any]] else {
            return nil
        }
        for info in list {
            let layer = (info[kCGWindowLayer as String] as? Int) ?? -1
            if layer != 0 { continue }
            let pid = (info[kCGWindowOwnerPID as String] as? Int32) ?? 0
            if pid == myPid { continue }
            let alpha = (info[kCGWindowAlpha as String] as? Double) ?? 1.0
            if alpha <= 0.05 { continue }
            let owner = (info[kCGWindowOwnerName as String] as? String) ?? ""
            if owner == "Window Server" || owner == "Dock" || owner == "Control Center" { continue }
            guard let boundsDict = info[kCGWindowBounds as String] as? [String: Any],
                  let rect = CGRect(dictionaryRepresentation: boundsDict as CFDictionary) else { continue }
            if rect.width < 220 || rect.height < 120 { continue }
            return (rect, owner)
        }
        return nil
    }

    private func cgToAppKitRect(_ cg: CGRect) -> NSRect {
        let primaryTop = NSScreen.screens.first?.frame.maxY ?? 800
        return NSRect(x: cg.origin.x, y: primaryTop - cg.maxY, width: cg.width, height: cg.height)
    }

    private func isFullscreenAppActive() -> Bool {
        guard let hit = frontmostNormalWindowRectCG() else { return false }
        let appKitRect = cgToAppKitRect(hit.rect)
        for scr in NSScreen.screens {
            let sf = scr.frame
            if appKitRect.minX <= sf.minX + 2 &&
               appKitRect.minY <= sf.minY + 2 &&
               appKitRect.maxX >= sf.maxX - 2 &&
               appKitRect.maxY >= sf.maxY - 2 {
                return true
            }
        }
        return false
    }

    private func syncPerchTimerState() {
        if cfg.windowPerch {
            if perchTimer == nil {
                perchTimer = Timer.scheduledTimer(withTimeInterval: 0.14, repeats: true) { [weak self] _ in
                    self?.onPerchTimerTick()
                }
            }
        } else {
            perchTimer?.invalidate()
            perchTimer = nil
            if isPerchedOnWindow {
                isPerchedOnWindow = false
                applyWindowBounds()
            }
        }
    }

    private func onPerchTimerTick() {
        guard cfg.windowPerch, !moveMode, !modalOpen, !quickMenuOpen, !effectiveHidden, !jsDragging else { return }
        guard let hit = frontmostNormalWindowRectCG() else {
            if isPerchedOnWindow {
                isPerchedOnWindow = false
                applyWindowBounds()
            }
            return
        }
        let targetAppKit = cgToAppKitRect(hit.rect)
        let center = NSPoint(x: targetAppKit.midX, y: targetAppKit.midY)
        guard let scr = NSScreen.screens.first(where: { $0.frame.contains(center) }) ?? NSScreen.main else { return }
        let wa = scr.visibleFrame
        let availAbove = wa.maxY - targetAppKit.maxY
        let isZoomed = targetAppKit.width >= wa.width - 6 && targetAppKit.height >= wa.height - 6

        guard targetAppKit.width >= 320, targetAppKit.height >= 140, availAbove >= 78, !isZoomed else {
            if isPerchedOnWindow {
                isPerchedOnWindow = false
                applyWindowBounds()
            }
            return
        }

        let targetW = max(minStageWidth, min(targetAppKit.width, 760))
        let targetX = max(wa.minX, min(wa.maxX - targetW, targetAppKit.minX + (targetAppKit.width - targetW) * 0.5))
        let targetH = min(260, max(110, availAbove + 8))
        let targetY = targetAppKit.maxY - 6

        let nextFrame = NSRect(x: targetX, y: targetY, width: targetW, height: targetH)
        let cur = panel.frame
        if !isPerchedOnWindow ||
           abs(cur.minX - nextFrame.minX) >= 2 ||
           abs(cur.minY - nextFrame.minY) >= 2 ||
           abs(cur.width - nextFrame.width) >= 2 ||
           abs(cur.height - nextFrame.height) >= 2 {
            isPerchedOnWindow = true
            panel.setFrame(nextFrame, display: true)
            sendBoundsUpdated()
        }
    }

    private func registerSleepWakeNotifications() {
        let nc = NSWorkspace.shared.notificationCenter
        nc.addObserver(self, selector: #selector(handleWillSleep), name: NSWorkspace.willSleepNotification, object: nil)
        nc.addObserver(self, selector: #selector(handleDidWake), name: NSWorkspace.didWakeNotification, object: nil)
    }

    @objc private func handleWillSleep() {
        guard cfg.autoDoze else { return }
        resumeDozing = true
        resumeBaselineCaptured = false
        afkDozing = false
        sendSystemDoze(true, mode: "resume")
    }

    @objc private func handleDidWake() {
        guard cfg.autoDoze else { return }
        resumeDozing = true
        resumeBaselineCaptured = false
        afkDozing = false
        resumeGraceUntil = Date().addingTimeInterval(2.5)
        sendSystemDoze(true, mode: "resume")
    }

    private func currentSystemIdleSeconds() -> TimeInterval {
        return CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: CGEventType(rawValue: UInt32.max)!)
    }

    private func checkBatteryStatus() {
        guard cfg.batteryMood, !effectiveHidden else { return }
        guard let blob = IOPSCopyPowerSourcesInfo()?.takeRetainedValue(),
              let list = IOPSCopyPowerSourcesList(blob)?.takeRetainedValue() as? [CFTypeRef] else { return }
        for ps in list {
            guard let desc = IOPSGetPowerSourceDescription(blob, ps)?.takeUnretainedValue() as? [String: Any],
                  (desc[kIOPSTypeKey as String] as? String) == kIOPSInternalBatteryType else { continue }
            let state = (desc[kIOPSPowerSourceStateKey as String] as? String) ?? ""
            let onAC = (state == kIOPSACPowerValue)
            let cur = Double((desc[kIOPSCurrentCapacityKey as String] as? Int) ?? 0)
            let maxCap = Double((desc[kIOPSMaxCapacityKey as String] as? Int) ?? 100)
            let pct = max(0, min(100, Int(round((cur / max(1, maxCap)) * 100))))

            if !powerInitialized {
                powerInitialized = true
                lastOnAC = onAC
                if !onAC && pct <= 20 {
                    lowBatteryNotified = true
                    postToWeb(["type": "powerEvent", "kind": "lowBattery", "percent": pct])
                }
            } else {
                if !lastOnAC && onAC {
                    lowBatteryNotified = false
                    postToWeb(["type": "powerEvent", "kind": "pluggedIn", "percent": pct])
                } else if !onAC && pct <= 20 && !lowBatteryNotified {
                    lowBatteryNotified = true
                    postToWeb(["type": "powerEvent", "kind": "lowBattery", "percent": pct])
                } else if pct > 25 {
                    lowBatteryNotified = false
                }
                lastOnAC = onAC
            }
            break
        }
    }

    private func onIdleTimerTick() {
        guard isReady else { return }

        let fsNow = cfg.autoHideFullscreen && isFullscreenAppActive()
        if fsNow != fullscreenHidden {
            fullscreenHidden = fsNow
            updateEffectiveHidden()
        }

        checkBatteryStatus()

        let idleSec = currentSystemIdleSeconds()
        if cfg.autoDoze {
            if resumeDozing {
                if Date() < resumeGraceUntil {
                    resumeBaselineCaptured = false
                } else if !resumeBaselineCaptured {
                    resumeBaselineIdle = idleSec
                    resumeBaselineCaptured = true
                } else if idleSec < resumeBaselineIdle - 0.1 || idleSec < 1.5 {
                    resumeDozing = false
                    resumeBaselineCaptured = false
                    afkDozing = false
                    sendSystemDoze(false, mode: "resume")
                }
            } else {
                if !afkDozing && idleSec >= afkDozeSeconds {
                    afkDozing = true
                    sendSystemDoze(true, mode: "afk")
                } else if afkDozing && idleSec < 2.0 {
                    afkDozing = false
                    sendSystemDoze(false, mode: "afk")
                }
            }
        }

        if cfg.breakReminderMinutes > 0 {
            if afkDozing || resumeDozing || idleSec >= 300 {
                activeWorkSeconds = 0
                if breakPromptActive {
                    breakPromptActive = false
                    postToWeb(["type": "companion", "kind": "breakReset"])
                }
            } else if !effectiveHidden && !breakPromptActive && idleSec < 60 {
                activeWorkSeconds += 1
                if activeWorkSeconds >= cfg.breakReminderMinutes * 60 {
                    breakPromptActive = true
                    postToWeb(["type": "companion", "kind": "breakRemind", "minutes": cfg.breakReminderMinutes])
                }
            }
        }
    }

    // MARK: - Opt-in Privacy-Safe Typing Sync

    private func setKeyboardSyncEnabled(_ enable: Bool, promptPermission: Bool) {
        if let m = globalKeyMonitor {
            NSEvent.removeMonitor(m)
            globalKeyMonitor = nil
        }
        guard enable else { return }
        if !CGPreflightListenEventAccess() {
            if promptPermission {
                _ = CGRequestListenEventAccess()
                let alert = NSAlert()
                alert.messageText = "需要「输入监控」权限"
                alert.informativeText = "「跟随打字」仅将按键映射为匿名的敲键盘 / ? / ! 动作信号，不记录任何按键内容。\n\n请在「系统设置 → 隐私与安全性 → 输入监控」中勾选 Prism Pets 后重新开关此选项。"
                alert.addButton(withTitle: "知道了")
                alert.runModal()
            }
            cfg.keyboardSync = false
            saveConfig()
            sendConfigToWeb()
            return
        }

        globalKeyMonitor = NSEvent.addGlobalMonitorForEvents(matching: .keyDown) { [weak self] event in
            guard let self = self, self.cfg.keyboardSync, self.isReady else { return }
            let mods = event.modifierFlags.intersection([.command, .control, .option])
            if !mods.isEmpty { return }
            let now = Date().timeIntervalSince1970
            let chars = event.characters ?? ""
            var signal: String? = nil
            if chars == "?" || chars == "？" {
                if now - self.lastPunctSignalAt >= 0.25 {
                    self.lastPunctSignalAt = now
                    signal = "?"
                }
            } else if chars == "!" || chars == "！" {
                if now - self.lastPunctSignalAt >= 0.25 {
                    self.lastPunctSignalAt = now
                    signal = "!"
                }
            } else if !chars.isEmpty || event.keyCode == 36 || event.keyCode == 49 || event.keyCode == 51 {
                if now - self.lastTypeSignalAt >= 0.14 {
                    self.lastTypeSignalAt = now
                    signal = "type"
                }
            }
            if let s = signal {
                self.postToWeb(["type": "userType", "signal": s])
            }
        }
    }

    // MARK: - Focus Signboard Dialog & Launch at Login

    private func showFocusSignDialog() {
        let alert = NSAlert()
        alert.messageText = "自定义专注小招牌"
        alert.informativeText = "输入一句简短目标（最多 24 字，留空则隐藏）："
        alert.addButton(withTitle: "确定")
        alert.addButton(withTitle: "清除")
        alert.addButton(withTitle: "取消")

        let stack = NSStackView(frame: NSRect(x: 0, y: 0, width: 280, height: 56))
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 8

        let input = NSTextField(frame: NSRect(x: 0, y: 0, width: 280, height: 24))
        input.stringValue = cfg.focusSign
        let pin = NSButton(checkboxWithTitle: "常驻显示（取消勾选则每 2 分钟浮现 8 秒）", target: nil, action: nil)
        pin.state = cfg.focusSignPinned ? .on : .off

        stack.addArrangedSubview(input)
        stack.addArrangedSubview(pin)
        alert.accessoryView = stack

        NSApp.activate(ignoringOtherApps: true)
        let resp = alert.runModal()
        if resp == .alertFirstButtonReturn {
            cfg.focusSign = String(input.stringValue.trimmingCharacters(in: .whitespacesAndNewlines).prefix(24))
            cfg.focusSignPinned = (pin.state == .on)
            saveConfig()
            sendConfigToWeb()
        } else if resp == .alertSecondButtonReturn {
            cfg.focusSign = ""
            cfg.focusSignPinned = false
            saveConfig()
            sendConfigToWeb()
        }
    }

    private func launchAgentUrl() -> URL {
        return FileManager.default.homeDirectoryForCurrentUser
            .appendingPathComponent("Library/LaunchAgents/\(launchAgentLabel).plist")
    }

    private func isLaunchAtLoginEnabled() -> Bool {
        return FileManager.default.fileExists(atPath: launchAgentUrl().path)
    }

    private func toggleLaunchAtLogin() {
        let url = launchAgentUrl()
        let fm = FileManager.default
        if fm.fileExists(atPath: url.path) {
            try? fm.removeItem(at: url)
            return
        }
        guard let execPath = Bundle.main.executablePath else { return }
        let plist: [String: Any] = [
            "Label": launchAgentLabel,
            "ProgramArguments": [execPath],
            "RunAtLoad": true,
            "KeepAlive": false,
        ]
        try? fm.createDirectory(at: url.deletingLastPathComponent(), withIntermediateDirectories: true)
        if let data = try? PropertyListSerialization.data(fromPropertyList: plist, format: .xml, options: 0) {
            try? data.write(to: url, options: .atomic)
        }
    }

    // MARK: - Status Bar & Native Quick Context Menu

    private func setupStatusBar() {
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if let btn = statusItem.button {
            if let iconUrl = Bundle.main.url(forResource: "menubar", withExtension: "png"),
               let img = NSImage(contentsOf: iconUrl) {
                img.isTemplate = true
                img.size = NSSize(width: 18, height: 18)
                btn.image = img
            } else {
                btn.title = "🐾"
            }
            btn.toolTip = "Prism Pets"
        }
        statusMenu = NSMenu()
        statusMenu.delegate = self
        statusItem.menu = statusMenu
    }

    func menuNeedsUpdate(_ menu: NSMenu) {
        if menu === statusMenu {
            rebuildStatusMenu()
        }
    }

    func menuDidClose(_ menu: NSMenu) {
        if menu === quickMenu {
            quickMenuOpen = false
        }
    }

    private func makeItem(_ title: String, checked: Bool = false, action: Selector, represented: Any? = nil) -> NSMenuItem {
        let item = NSMenuItem(title: title, action: action, keyEquivalent: "")
        item.target = self
        item.state = checked ? .on : .off
        item.representedObject = represented
        return item
    }

    private func rebuildStatusMenu() {
        statusMenu.removeAllItems()
        statusMenu.addItem(makeItem("调整位置", checked: moveMode, action: #selector(actToggleMoveMode)))
        statusMenu.addItem(makeItem("窗口栖息（坐在标题栏）", checked: cfg.windowPerch, action: #selector(actTogglePerch)))
        statusMenu.addItem(makeItem("跟随打字", checked: cfg.keyboardSync, action: #selector(actToggleKeyboardSync)))
        statusMenu.addItem(makeItem(bossHidden ? "显示桌宠  ⌘⌥P" : "隐藏桌宠  ⌘⌥P", action: #selector(actToggleBossHide)))
        statusMenu.addItem(.separator())

        let rosterSub = NSMenu()
        for (label, val) in [("蟹 + 猫", "crab"), ("蟹 + 猫 + 迷你蟹", "minis"), ("全员四宠", "quad"), ("全员 + 迷你蟹", "quad-minis")] {
            rosterSub.addItem(makeItem(label, checked: cfg.mascot == val, action: #selector(actSetRoster(_:)), represented: val))
        }
        let rosterItem = NSMenuItem(title: "角色阵容", action: nil, keyEquivalent: "")
        rosterItem.submenu = rosterSub
        statusMenu.addItem(rosterItem)

        let demoSub = NSMenu()
        for (label, cmd) in [
            ("喂甜甜圈", "feedDonut"), ("喂咖啡", "feedCoffee"), ("随机剧场", "theater"),
            ("叠叠乐", "stack"), ("散开", "unstack"), ("抛起来", "toss"),
            ("荧光棒", "cheerSticks"), ("彩虹猫", "chromaCat"), ("小蟹骑头", "crabRide"),
            ("撞车", "bump"), ("跳马", "leapfrog"), ("着火", "onFire"),
            ("警灯", "siren"), ("Rickroll", "rickroll"), ("唤醒", "wake"), ("打盹", "doze"),
        ] {
            demoSub.addItem(makeItem(label, action: #selector(actDemo(_:)), represented: cmd))
        }
        let demoItem = NSMenuItem(title: "互动动作", action: nil, keyEquivalent: "")
        demoItem.submenu = demoSub
        statusMenu.addItem(demoItem)

        let slashSub = NSMenu()
        slashSub.addItem(makeItem("空闲自动轮换", checked: cfg.slashAutoRotate, action: #selector(actToggleSlashRotate)))
        slashSub.addItem(.separator())
        for (label, cmd) in [
            ("/plan  规划", "/plan"), ("/goal  目标", "/goal"), ("/boost  加速", "/boost"),
            ("/teamwork  协作", "/teamwork"), ("/browser  浏览", "/browser"), ("/compact  压缩", "/compact"),
            ("/schedule  日程", "/schedule"), ("/grill-me  拷问", "/grill-me"), ("/learn  学习", "/learn"),
        ] {
            slashSub.addItem(makeItem(label, action: #selector(actDemo(_:)), represented: cmd))
        }
        let slashItem = NSMenuItem(title: "斜杠剧场", action: nil, keyEquivalent: "")
        slashItem.submenu = slashSub
        statusMenu.addItem(slashItem)

        let habSub = NSMenu()
        habSub.addItem(makeItem("随时间切换", checked: cfg.habitat == "auto", action: #selector(actSetHabitat(_:)), represented: "auto"))
        habSub.addItem(.separator())
        for (label, mode) in [
            ("台灯", "lamp"), ("灯笼", "lantern"), ("蜡烛", "candle"), ("篝火", "campfire"),
            ("水晶", "crystal"), ("星瓶", "starjar"), ("仙人掌", "cactus"), ("沙漏", "hourglass"),
            ("咖啡", "coffee"), ("书堆", "books"), ("黑胶", "vinyl"),
        ] {
            habSub.addItem(makeItem(label, checked: cfg.habitat == mode, action: #selector(actSetHabitat(_:)), represented: mode))
        }
        let habItem = NSMenuItem(title: "角落摆件", action: nil, keyEquivalent: "")
        habItem.submenu = habSub
        statusMenu.addItem(habItem)

        statusMenu.addItem(.separator())
        statusMenu.addItem(makeItem("冬日围巾帽", checked: cfg.winter, action: #selector(actToggleWinter)))
        statusMenu.addItem(makeItem("一直敲键盘", checked: cfg.streaming, action: #selector(actToggleStreaming)))
        statusMenu.addItem(makeItem("空闲打盹", checked: cfg.autoDoze, action: #selector(actToggleAutoDoze)))
        statusMenu.addItem(makeItem("点击音效", checked: cfg.clickSound, action: #selector(actToggleClickSound)))
        statusMenu.addItem(makeItem("羁绊图鉴", action: #selector(actOpenCodex)))

        let compSub = NSMenu()
        compSub.addItem(makeItem("专注小招牌…", action: #selector(actEditFocusSign)))
        compSub.addItem(.separator())
        for (label, mins) in [("关闭久坐提醒", 0), ("每 25 分钟提醒", 25), ("每 45 分钟提醒", 45), ("每 60 分钟提醒", 60)] {
            compSub.addItem(makeItem(label, checked: cfg.breakReminderMinutes == mins, action: #selector(actSetBreakMinutes(_:)), represented: mins))
        }
        let compItem = NSMenuItem(title: "陪伴功能", action: nil, keyEquivalent: "")
        compItem.submenu = compSub
        statusMenu.addItem(compItem)

        statusMenu.addItem(.separator())

        let winSub = NSMenu()
        winSub.addItem(makeItem("全屏自动隐藏", checked: cfg.autoHideFullscreen, action: #selector(actToggleAutoHideFs)))
        winSub.addItem(makeItem("电量与充电彩蛋", checked: cfg.batteryMood, action: #selector(actToggleBatteryMood)))
        winSub.addItem(.separator())
        winSub.addItem(makeItem("始终置顶", checked: cfg.topMost, action: #selector(actToggleTopMost)))
        winSub.addItem(makeItem("锁定穿透", checked: cfg.clickThroughLocked, action: #selector(actToggleLockPass)))
        winSub.addItem(makeItem("浅色背景阴影", checked: cfg.theme == "light", action: #selector(actToggleLightTheme)))
        winSub.addItem(.separator())
        for (label, px) in [("贴底 0px", 0), ("抬高 60px", 60), ("抬高 150px", 150)] {
            winSub.addItem(makeItem(label, checked: !cfg.customPosition && cfg.bottomOffset == px, action: #selector(actSetOffset(_:)), represented: px))
        }
        winSub.addItem(.separator())
        for (label, w) in [("全屏宽", 0), ("宽 960", 960), ("中 680", 680), ("窄 420", 420)] {
            winSub.addItem(makeItem(label, checked: cfg.windowWidth == w, action: #selector(actSetWidth(_:)), represented: w))
        }
        winSub.addItem(.separator())
        winSub.addItem(makeItem("重置位置", action: #selector(actResetPos)))
        winSub.addItem(makeItem("开机自启", checked: isLaunchAtLoginEnabled(), action: #selector(actToggleLaunchAtLogin)))
        let winItem = NSMenuItem(title: "窗口与偏好", action: nil, keyEquivalent: "")
        winItem.submenu = winSub
        statusMenu.addItem(winItem)

        statusMenu.addItem(makeItem("打开配置目录", action: #selector(actOpenDataDir)))
        statusMenu.addItem(makeItem("退出", action: #selector(actQuit)))
    }

    private func showQuickContextMenu(hasTower: Bool) {
        let menu = NSMenu()
        menu.delegate = self
        menu.addItem(makeItem("喂甜甜圈", action: #selector(actDemo(_:)), represented: "feedDonut"))
        menu.addItem(makeItem("喂咖啡", action: #selector(actDemo(_:)), represented: "feedCoffee"))
        menu.addItem(makeItem("随机剧场", action: #selector(actDemo(_:)), represented: "theater"))
        menu.addItem(makeItem("荧光棒", action: #selector(actDemo(_:)), represented: "cheerSticks"))
        menu.addItem(makeItem(hasTower ? "散开" : "叠叠乐", action: #selector(actDemo(_:)), represented: hasTower ? "unstack" : "stack"))
        menu.addItem(.separator())
        menu.addItem(makeItem("切换阵容（下一组）", action: #selector(actCycleRoster)))
        menu.addItem(makeItem("冬日围巾帽", checked: cfg.winter, action: #selector(actToggleWinter)))
        menu.addItem(makeItem("一直敲键盘", checked: cfg.streaming, action: #selector(actToggleStreaming)))
        menu.addItem(makeItem("跟随打字", checked: cfg.keyboardSync, action: #selector(actToggleKeyboardSync)))
        menu.addItem(makeItem("窗口栖息（坐在标题栏）", checked: cfg.windowPerch, action: #selector(actTogglePerch)))
        menu.addItem(makeItem("点击音效", checked: cfg.clickSound, action: #selector(actToggleClickSound)))
        menu.addItem(makeItem("彩虹猫", action: #selector(actDemo(_:)), represented: "chromaCat"))
        menu.addItem(.separator())
        menu.addItem(makeItem("羁绊图鉴", action: #selector(actOpenCodex)))
        menu.addItem(makeItem("调整位置", action: #selector(actToggleMoveMode)))
        menu.addItem(makeItem("锁定穿透", checked: cfg.clickThroughLocked, action: #selector(actToggleLockPass)))

        quickMenu = menu
        quickMenuOpen = true
        menu.popUp(positioning: nil, at: NSEvent.mouseLocation, in: nil)
    }

    @objc private func actToggleMoveMode() { setMoveMode(!moveMode) }
    @objc private func actTogglePerch() {
        cfg.windowPerch.toggle()
        if cfg.windowPerch && moveMode { setMoveMode(false) }
        syncPerchTimerState()
        saveConfig()
        sendConfigToWeb()
    }
    @objc private func actToggleKeyboardSync() {
        let next = !cfg.keyboardSync
        cfg.keyboardSync = next
        setKeyboardSyncEnabled(next, promptPermission: next)
        saveConfig()
        sendConfigToWeb()
    }
    @objc private func actToggleBossHide() { setBossHidden(!bossHidden) }
    @objc private func actSetRoster(_ sender: NSMenuItem) {
        if let v = sender.representedObject as? String {
            cfg.mascot = v; saveConfig(); sendConfigToWeb()
        }
    }
    @objc private func actCycleRoster() {
        let cycle = ["crab", "minis", "quad", "quad-minis"]
        let idx = cycle.firstIndex(of: cfg.mascot) ?? 0
        cfg.mascot = cycle[(idx + 1) % cycle.count]
        saveConfig(); sendConfigToWeb()
    }
    @objc private func actDemo(_ sender: NSMenuItem) {
        if let cmd = sender.representedObject as? String { sendDemo(cmd) }
    }
    @objc private func actToggleSlashRotate() { cfg.slashAutoRotate.toggle(); saveConfig(); sendConfigToWeb() }
    @objc private func actSetHabitat(_ sender: NSMenuItem) {
        if let m = sender.representedObject as? String { cfg.habitat = m; saveConfig(); sendConfigToWeb() }
    }
    @objc private func actToggleWinter() { cfg.winter.toggle(); saveConfig(); sendConfigToWeb() }
    @objc private func actToggleStreaming() { cfg.streaming.toggle(); saveConfig(); sendConfigToWeb() }
    @objc private func actToggleAutoDoze() {
        cfg.autoDoze.toggle()
        if !cfg.autoDoze && (afkDozing || resumeDozing) {
            let prev = resumeDozing ? "resume" : "afk"
            afkDozing = false; resumeDozing = false; resumeBaselineCaptured = false
            sendSystemDoze(false, mode: prev)
        }
        saveConfig(); sendConfigToWeb()
    }
    @objc private func actToggleClickSound() {
        cfg.clickSound.toggle()
        saveConfig(); sendConfigToWeb()
    }
    @objc private func actOpenCodex() { sendOpenCodex() }
    @objc private func actEditFocusSign() { showFocusSignDialog() }
    @objc private func actSetBreakMinutes(_ sender: NSMenuItem) {
        if let m = sender.representedObject as? Int {
            cfg.breakReminderMinutes = m; activeWorkSeconds = 0; breakPromptActive = false
            saveConfig(); sendConfigToWeb()
        }
    }
    @objc private func actToggleAutoHideFs() { cfg.autoHideFullscreen.toggle(); saveConfig(); updateEffectiveHidden() }
    @objc private func actToggleBatteryMood() { cfg.batteryMood.toggle(); saveConfig() }
    @objc private func actToggleTopMost() {
        cfg.topMost.toggle()
        panel.level = cfg.topMost ? .floating : .normal
        saveConfig()
    }
    @objc private func actToggleLockPass() {
        cfg.clickThroughLocked.toggle()
        if cfg.clickThroughLocked && moveMode { setMoveMode(false) }
        saveConfig(); updateClickThrough(); sendConfigToWeb()
    }
    @objc private func actToggleLightTheme() {
        cfg.theme = (cfg.theme == "light") ? "dark" : "light"
        saveConfig(); sendConfigToWeb()
    }
    @objc private func actSetOffset(_ sender: NSMenuItem) {
        if let px = sender.representedObject as? Int {
            cfg.customPosition = false; cfg.bottomOffset = px
            saveConfig(); applyWindowBounds()
        }
    }
    @objc private func actSetWidth(_ sender: NSMenuItem) {
        if let w = sender.representedObject as? Int { setStageWidth(w) }
    }
    @objc private func actResetPos() { snapWindowPosition("reset") }
    @objc private func actToggleLaunchAtLogin() { toggleLaunchAtLogin() }
    @objc private func actOpenDataDir() { NSWorkspace.shared.open(supportDir) }
    @objc private func actQuit() { NSApp.terminate(nil) }

    // MARK: - Config Persistence

    private func loadConfig() -> AppConfig {
        guard let data = try? Data(contentsOf: configUrl),
              let decoded = try? JSONDecoder().decode(AppConfig.self, from: data) else {
            return AppConfig()
        }
        return decoded
    }

    private func saveConfig() {
        let enc = JSONEncoder()
        enc.outputFormatting = [.prettyPrinted]
        if let data = try? enc.encode(cfg) {
            try? data.write(to: configUrl, options: .atomic)
        }
    }
}

let app = NSApplication.shared
let delegate = AppDelegate()
app.delegate = delegate
app.setActivationPolicy(.accessory)
app.run()
