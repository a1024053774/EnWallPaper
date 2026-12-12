import SwiftUI
import WallCore

struct SettingsView: View {
    @EnvironmentObject var model: AppModel
    /// The wall or light under the pointer, previewed beside its row until the pointer leaves.
    @StateObject private var hoverWall = Box<[WallTone: GalleryStyle]>([:])
    @StateObject private var hoverLight = Box<Lighting?>(nil)

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 40) {
                Self.section(L.t("display")) {
                    if DisplayMenu.useful(model) {
                        Self.row(L.t("applyTo"), note: L.t("applyToNote")) { DisplayMenu().font(.system(size: 12.5)) }
                    }
                    Self.row(L.t("schedule"), note: model.interval == .off ? nil : nextNote) {
                        picker(selection: $model.interval, options: Interval.allCases) { L.t($0.key) }
                    }
                    Self.row(L.t("fit"), note: L.t(model.fit == .fill ? "fillNote" : "matteNote")) {
                        Segmented(selection: $model.fit, options: FitMode.allCases) { L.t($0.rawValue) }
                    }
                    if model.fit == .matte {
                        Self.row(L.t("artScale"), note: L.t("artScaleNote")) {
                            SizeSlider(value: $model.artScale)
                        }
                        Self.row(L.t("tone"), note: toneNote) {
                            Segmented(selection: $model.toneMode, options: ToneMode.allCases) { L.t("tone.\($0.rawValue)") }
                        }
                        ForEach(WallTone.allCases, id: \.self) { t in
                            let shown = hoverWall.value[t] ?? model.wall(for: t) ?? GalleryStyle.styles(t)[0]
                            Self.row(L.t("wall.\(t.rawValue)"), note: wallNote(t), preview: Preview(name: "wall-\(shown.rawValue)")) {
                                StylePicker(tone: t, selection: Binding(get: { model.wall(for: t) }, set: { model.setWall($0, for: t) }),
                                            hovered: Binding(get: { hoverWall.value[t] }, set: { hoverWall.value[t] = $0 }))
                                    .opacity(model.tone == t ? 1 : 0.55)
                            }
                        }
                        Self.row(L.t("finish"), note: L.t("finishNote." + model.finish.rawValue)) {
                            picker(selection: $model.finish, options: WallFinish.allCases) { L.t("finish." + $0.rawValue) }
                        }
                        let light = hoverLight.value ?? model.lighting
                        Self.row(L.t("lighting"), note: L.t("lightNote.\(light.rawValue)"), preview: lightPreview(light)) {
                            LightPicker(selection: $model.lighting, hovered: $hoverLight.value)
                        }
                    }
                }
                Self.section(L.t("label")) {
                    Self.row(L.t("labelPosition")) {
                        PositionPicker(selection: $model.labelPosition)
                    }
                    Self.row(L.t("labelLanguage"), note: translationNote) {
                        picker(selection: Binding(get: { model.effectiveLabelLanguage }, set: { model.labelLanguage = $0 }),
                               options: translationLanguages) { L.language($0) }
                    }
                }
                OfflineSection()
                UpdateSection()
                Self.section(L.t("general")) {
                    Self.row(L.t("uiLanguage")) {
                        Segmented(selection: $model.uiLanguage, options: UILanguage.allCases) { $0 == .zh ? "中文" : "English" }
                    }
                    Self.row(L.t("saveFolder"), note: model.saveFolder.replacingOccurrences(of: NSHomeDirectory(), with: "~")) {
                        Button(L.t("choose")) { if let p = chooseFolder() { model.saveFolder = p } }.buttonStyle(QuietButtonStyle(active: true))
                    }
                    Self.row(L.t("localFolders"), note: model.localFolders.map { ($0 as NSString).abbreviatingWithTildeInPath }.joined(separator: "\n")) {
                        HStack(spacing: 14) {
                            if model.localFolders.count > 1 {
                                Button("−") { model.localFolders.removeLast() }.buttonStyle(QuietButtonStyle())
                            }
                            Button(L.t("add")) { if let p = chooseFolder() { model.localFolders.append(p) } }.buttonStyle(QuietButtonStyle(active: true))
                        }
                    }
                    Self.row(L.t("launchAtLogin")) {
                        Toggle("", isOn: Binding(get: { model.launchAtLogin }, set: { model.setLaunchAtLogin($0) }))
                            .toggleStyle(.switch).controlSize(.small).labelsHidden()
                    }
                }
            }
            .padding(.horizontal, 56).padding(.vertical, 40)
            .frame(maxWidth: 760, alignment: .leading)
        }
        .scrollIndicators(.never)
    }

    /// The Translation framework is macOS 15+: below it the menu keeps only the two modes that really work —
    /// original text and the catalogue's own Chinese titles, which are data rather than machine translations.
    /// The decision comes from Translator.path so the validation override sees exactly the same mode as rendering.
    var translationLanguages: [CaptionLanguage] {
        Translator.path() == .unsupported ? [.original, .zhHans] : CaptionLanguage.allCases
    }
    var translationNote: String {
        Translator.path() == .unsupported ? L.t("translateNote14") : L.t("translateNote")
    }

    var nextNote: String? {
        guard let d = model.nextChangeDate else { return nil }
        let f = DateFormatter(); f.dateStyle = .none; f.timeStyle = .short
        return "\(L.t("nextChange")) \(f.string(from: max(d, Date())))" + (model.album == nil && model.source.isDaily ? " · \(L.t("dailyNote"))" : "")
    }

    static func section<C: View>(_ title: String, @ViewBuilder _ content: () -> C) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(title).font(Theme.serif(24, weight: .bold)).padding(.bottom, 8)
            DoubleRule()
            content()
        }
    }

    static func row<C: View>(_ title: String, note: String? = nil, preview: Preview? = nil, @ViewBuilder _ control: () -> C) -> some View {
        VStack(spacing: 0) {
            HStack(alignment: preview == nil ? .center : .top, spacing: 20) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(title).font(Theme.serif(14, weight: .semibold))
                    if let note, !note.isEmpty {
                        Text(note).font(Theme.serif(11.5, italic: true)).foregroundStyle(Theme.muted).fixedSize(horizontal: false, vertical: true)
                    }
                    if let preview { preview.padding(.top, 8) }
                }
                Spacer()
                control()
            }
            .padding(.vertical, 16)
            Hairline()
        }
    }

    /// "Follow the wall" shows the wall in use (or under the pointer) with its own light; any other light is shown on
    /// one fixed wall and picture, so the lights compare with each other.
    func lightPreview(_ l: Lighting) -> Preview {
        guard l == .auto else { return Preview(name: "light-\(l.rawValue)") }
        let t = model.tone
        return Preview(name: "wall-\((hoverWall.value[t] ?? model.wall(for: t) ?? GalleryStyle.styles(t)[0]).rawValue)")
    }

    var toneNote: String {
        let now = L.t("tone.\(model.tone.rawValue)")
        return model.toneMode == .system ? L.t("toneNote.system").replacingOccurrences(of: "%@", with: now) : L.t("toneNote.fixed")
    }

    func wallNote(_ t: WallTone) -> String {
        let what = model.wall(for: t).map { L.t("styleNote.\($0.rawValue)") } ?? L.t("styleNote.curated")
        return model.tone == t ? what : L.t("wallNote.inactive") + " · " + what
    }

    func picker<T: Hashable>(selection: Binding<T>, options: [T], label: @escaping (T) -> String) -> some View {
        Menu {
            ForEach(options, id: \.self) { o in
                Button { selection.wrappedValue = o } label: {
                    if o == selection.wrappedValue { Label(label(o), systemImage: "checkmark") } else { Text(label(o)) }
                }
            }
        } label: {
            Text(label(selection.wrappedValue))
        }
        .menuStyle(.borderlessButton).fixedSize()
        .font(.system(size: 12.5))
    }

    func chooseFolder() -> String? {
        let p = NSOpenPanel()
        p.canChooseDirectories = true; p.canChooseFiles = false; p.canCreateDirectories = true
        return p.runModal() == .OK ? p.url?.path : nil
    }
}

/// All screens or one of them. Only worth showing with several screens, or when the chosen one is unplugged.
struct DisplayMenu: View {
    @EnvironmentObject var model: AppModel

    static func useful(_ model: AppModel) -> Bool { model.displays.count > 1 || model.targetDisplay != nil }

    var body: some View {
        let unplugged = model.targetDisplay.flatMap { t in model.displays.contains { $0.id == t } ? nil : t }
        Menu {
            ForEach([nil] + model.displays.map { Optional($0.id) } + (unplugged.map { [$0] } ?? []), id: \.self) { id in
                Button { model.targetDisplay = id } label: {
                    if id == model.targetDisplay { Label(model.displayName(id), systemImage: "checkmark") } else { Text(model.displayName(id)) }
                }
            }
        } label: { Text(model.displayName(model.targetDisplay)) }
        .menuStyle(.borderlessButton).fixedSize()
    }
}

/// Text segments separated by hairlines; the selected one is ink, the rest muted.
struct Segmented<T: Hashable>: View {
    @Binding var selection: T
    let options: [T]
    let label: (T) -> String

    var body: some View {
        HStack(spacing: 16) {
            ForEach(options, id: \.self) { o in
                Button(label(o)) { selection = o }.buttonStyle(QuietButtonStyle(active: o == selection))
            }
        }
    }
}

/// The walls of one tone as miniatures, each with its frame and mat, so the choice reads at a glance. The first tile
/// lets the curator choose per work (nil).
struct StylePicker: View {
    let tone: WallTone
    @Binding var selection: GalleryStyle?
    var hovered: Binding<GalleryStyle?> = .constant(nil)

    var body: some View {
        let styles = GalleryStyle.styles(tone)
        LazyVGrid(columns: Array(repeating: GridItem(.fixed(62), spacing: 10), count: 5), spacing: 12) {
            cell(on: selection == nil, name: L.t("style.curated"), help: L.t("styleNote.curated")) {
                Self.curatedTile(tone)
            } action: { selection = nil }
            ForEach(styles) { s in
                cell(on: s == selection, name: L.t("style.\(s.rawValue)"), help: L.t("styleNote.\(s.rawValue)")) {
                    swatch(s)
                } action: { selection = s }
                .onHover { inside in
                    if inside { hovered.wrappedValue = s } else if hovered.wrappedValue == s { hovered.wrappedValue = nil }
                }
            }
        }
        .frame(width: 5 * 62 + 4 * 10)
        .animation(.spring(duration: 0.3, bounce: 0.2), value: selection)
    }

    /// Four walls of the tone in one tile: the curator chooses among them.
    static func curatedTile(_ tone: WallTone) -> some View {
        let s = GalleryStyle.styles(tone)
        return VStack(spacing: 0) {
            HStack(spacing: 0) { swatch(s[0]).clipped(); swatch(s[1]).clipped() }
            HStack(spacing: 0) { swatch(s[2]).clipped(); swatch(s[3]).clipped() }
        }
        .frame(width: 54, height: 38).clipped()
    }

    func cell<V: View>(on: Bool, name: String, help: String, @ViewBuilder _ tile: () -> V, action: @escaping () -> Void) -> some View {
        VStack(spacing: 6) {
            tile().overlay(Rectangle().stroke(Theme.ink.opacity(on ? 0.9 : 0), lineWidth: 1).padding(-3))
            Text(name).font(.system(size: 10.5)).lineLimit(2).multilineTextAlignment(.center).minimumScaleFactor(0.8)
                .frame(width: 62).fixedSize(horizontal: false, vertical: true)
                .foregroundStyle(on ? Theme.ink : Theme.muted)
        }
        .contentShape(Rectangle())
        .onTapGesture(perform: action)
        .help(help)
    }

    static func c(_ hex: UInt32) -> Color {
        Color(.sRGB, red: Double((hex >> 16) & 0xFF) / 255, green: Double((hex >> 8) & 0xFF) / 255, blue: Double(hex & 0xFF) / 255)
    }

    /// Wall, frame, mat and picture colours mirror the recipes in WallCore/Gallery.swift.
    func swatch(_ s: GalleryStyle) -> some View { Self.swatch(s) }

    static func swatch(_ s: GalleryStyle) -> some View {
        let look = s.look
        let (wall, frame, mat) = (look.wall, look.frame, look.mat)
        let (frameW, matW) = (look.frameW * 0.3, look.matW * 0.22)
        let picture = LinearGradient(colors: [Self.c(0x6F8A6A), Self.c(0x3F5A4E), Self.c(0xA88B5A)],
                                     startPoint: .topLeading, endPoint: .bottomTrailing)
        return ZStack {
            Rectangle().fill(Self.c(wall))
            Rectangle().fill(picture)
                .frame(width: 18, height: 13)
                .padding(matW)
                .background(mat.map { Self.c($0) } ?? .clear)
                .padding(frameW)
                .background(frame.map { Self.c($0) } ?? .clear)
                .shadow(color: .black.opacity(0.28), radius: 1.5, y: 1)
        }
        .frame(width: 54, height: 38)
    }
}

/// A miniature screen; click a corner to move the wall label there, or the centre dot to hide it.
struct PositionPicker: View {
    @Binding var selection: CaptionPosition

    var body: some View {
        HStack(spacing: 14) {
            ZStack {
                Rectangle().stroke(Theme.ink.opacity(0.35), lineWidth: 1)
                Rectangle().fill(Theme.hairline.opacity(0.6))
                Rectangle().fill(Theme.ink.opacity(0.25)).frame(height: 4).frame(maxHeight: .infinity, alignment: .top)  // menu bar
                ForEach([CaptionPosition.topLeft, .topRight, .bottomLeft, .bottomRight, .bottomCenter], id: \.self) { p in
                    slot(p)
                }
            }
            .frame(width: 148, height: 92)
            VStack(alignment: .leading, spacing: 6) {
                Text(L.position(selection)).font(.system(size: 12.5))
                Button(L.t("positionOff")) { selection = .off }.buttonStyle(QuietButtonStyle(active: selection == .off))
            }
            .frame(width: 70, alignment: .leading)
        }
        .animation(.spring(duration: 0.3, bounce: 0.2), value: selection)
    }

    func slot(_ p: CaptionPosition) -> some View {
        let on = selection == p
        let align: Alignment = [.topLeft: .topLeading, .topRight: .topTrailing, .bottomLeft: .bottomLeading,
                                .bottomRight: .bottomTrailing, .bottomCenter: .bottom][p]!
        return Rectangle()
            .fill(on ? Theme.ink : Theme.ink.opacity(0.14))
            .frame(width: 34, height: 18)
            .padding(.horizontal, 8).padding(.top, 10).padding(.bottom, 8)
            .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: align)
            .allowsHitTesting(false)
            .overlay(alignment: align) {
                Color.clear.frame(width: 50, height: 36).contentShape(Rectangle()).onTapGesture { selection = p }
            }
            .help(L.position(p))
    }
}

/// Release updates: automatic checking, explicit manual checks, and separately permissioned automatic installation.
struct UpdateSection: View {
    @ObservedObject var updates = UpdateManager.shared

    var body: some View {
        SettingsView.section(L.t("updates")) {
            SettingsView.row(L.t("updateAutoCheck"), note: L.t("updateAutoCheckNote")) {
                Toggle("", isOn: $updates.automaticallyChecks).toggleStyle(.switch).controlSize(.small).labelsHidden()
            }
            SettingsView.row(L.t("updateAutoInstall"), note: L.t(updates.acceptsPublicUpdates ? "updateAutoInstallNote" : "updateLocalNote")) {
                Toggle("", isOn: $updates.automaticallyInstalls).toggleStyle(.switch).controlSize(.small).labelsHidden()
                    .disabled(!updates.acceptsPublicUpdates)
            }
            SettingsView.row(L.t("updateCheck"), note: statusNote) {
                HStack(spacing: 14) {
                    if case .available(let update) = updates.phase {
                        if updates.acceptsPublicUpdates {
                            Button(L.t("updateInstall")) { Task { await updates.install(update) } }.buttonStyle(QuietButtonStyle(active: true))
                        }
                        Button(L.t("updateOpen")) { NSWorkspace.shared.open(update.pageURL) }.buttonStyle(QuietButtonStyle())
                    }
                    if busy { ProgressView().controlSize(.small) }
                    Button(L.t("updateNow")) { Task { await updates.check(manual: true) } }
                        .buttonStyle(QuietButtonStyle(active: !busy))
                        .disabled(busy)
                }
            }
        }
    }

    var busy: Bool {
        switch updates.phase {
        case .checking, .downloading, .installing: true
        default: false
        }
    }

    var statusNote: String {
        var lines = [L.t("updateCurrent").replacingOccurrences(of: "%@", with: updates.currentVersion)]
        if let last = updates.lastCheck {
            let f = DateFormatter(); f.dateStyle = .short; f.timeStyle = .short
            lines.append(L.t("updateLastCheck").replacingOccurrences(of: "%@", with: f.string(from: last)))
        } else {
            lines.append(L.t("updateNever"))
        }
        switch updates.phase {
        case .idle: break
        case .checking: lines.append(L.t("updateChecking"))
        case .upToDate: lines.append(L.t("updateUpToDate"))
        case .noRelease: lines.append(L.t("updateNoRelease"))
        case .available(let u): lines.append(L.t("updateAvailable").replacingOccurrences(of: "%@", with: u.version))
        case .downloading: lines.append(L.t("updateDownloading"))
        case .installing: lines.append(L.t("updateInstalling"))
        case .failed(let e): lines.append(L.t("updateFailed").replacingOccurrences(of: "%@", with: e))
        }
        return lines.joined(separator: "\n")
    }
}

/// The offline pack and the caches: what is on disk, and buttons to fill or free it.
struct OfflineSection: View {
    @ObservedObject var pack = OfflinePack.shared
    @StateObject private var systemSize = Box<Int64?>(nil)      // nil: no access

    var body: some View {
        SettingsView.section(L.lang == .zh ? "离线与缓存" : "Offline & cache") {
            SettingsView.row(L.lang == .zh ? "离线包" : "Offline pack", note: packNote) {
                HStack(spacing: 14) {
                    if pack.running || pack.done > 0 {
                        ProgressView(value: Double(pack.done), total: Double(max(pack.total, 1))).frame(width: 120).tint(Theme.ink)
                    }
                    if pack.running {
                        Button(L.lang == .zh ? "暂停" : "Pause") { pack.stop() }.buttonStyle(QuietButtonStyle(active: true))
                    } else if !pack.complete {
                        Button(pack.done > 0 ? (L.lang == .zh ? "继续下载" : "Resume") : (L.lang == .zh ? "下载" : "Download")) { pack.start() }
                            .buttonStyle(QuietButtonStyle(active: true))
                    }
                }
            }
            ForEach(CacheKind.allCases) { k in
                SettingsView.row(Self.title(k), note: "\(Self.bytes(pack.sizes[k])) · \(Self.note(k))") {
                    Button(L.lang == .zh ? "清理" : "Clear") { Task { await pack.clear(k) } }
                        .buttonStyle(QuietButtonStyle(active: (pack.sizes[k] ?? 0) > 0))
                        .disabled((pack.sizes[k] ?? 0) == 0)
                }
            }
            SettingsView.row(L.lang == .zh ? "系统壁纸缓存" : "macOS wallpaper cache", note: systemNote) {
                if systemSize.value == nil {
                    Button(L.lang == .zh ? "打开系统设置…" : "Open System Settings…") {
                        NSWorkspace.shared.open(URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_AllFiles")!)
                    }
                    .buttonStyle(QuietButtonStyle(active: true))
                }
            }
        }
        .task {
            SystemWallpaperCache.forget([])     // copies left from before access was granted
            systemSize.value = SystemWallpaperCache.size()
            await pack.refresh()
        }
    }

    var packNote: String {
        let zh = L.lang == .zh
        var s = zh ? "把名画全集和国家地理往期的缩略图下载到本机，浏览时不用联网。" : "Thumbnails of the masterpieces and the National Geographic archive, kept on this Mac."
        s += zh ? "\n已下载 \(pack.done) / \(pack.total)" : "\n\(pack.done) of \(pack.total) downloaded"
        if pack.failed > 0 { s += zh ? "，\(pack.failed) 张取不到" : ", \(pack.failed) unavailable" }
        if let until = pack.pausedUntil {
            s += zh ? " · 服务器要求暂停，\(Int(max(until.timeIntervalSinceNow, 0))) 秒后继续" : " · server asked to wait, resuming in \(Int(max(until.timeIntervalSinceNow, 0)))s"
        } else if pack.complete {
            s += zh ? " · 已完成" : " · complete"
        }
        return s
    }

    var systemNote: String {
        let zh = L.lang == .zh
        if let n = systemSize.value {
            return Self.bytes(n) + (zh ? " · 换下的壁纸在系统里的副本会自动清理" : " · copies of replaced wallpapers are removed automatically")
        }
        return zh ? "每换一次壁纸，macOS 会为每块屏幕留一份约 10–25 MB 的副本，而且不会自己删。在「完全磁盘访问权限」里允许 EnWallPaper 并重开 App 后，换下的副本会自动清理。"
            : "macOS keeps a 10–25 MB copy per screen of every wallpaper and never removes it. Allow EnWallPaper under Full Disk Access and reopen it, and copies of replaced wallpapers are removed automatically."
    }

    static func title(_ k: CacheKind) -> String {
        switch k {
        case .thumbs: L.lang == .zh ? "缩略图" : "Thumbnails"
        case .originals: L.lang == .zh ? "原图" : "Originals"
        case .lists: L.lang == .zh ? "来源列表" : "Source lists"
        }
    }

    static func note(_ k: CacheKind) -> String {
        switch k {
        case .thumbs: L.lang == .zh ? "含离线包，清理后需要重新下载" : "includes the offline pack"
        case .originals: L.lang == .zh ? "设过壁纸的原图，再次使用时重新下载" : "full images of past wallpapers"
        case .lists: L.lang == .zh ? "各来源上次的列表，用来秒开" : "last list of each source, for instant opening"
        }
    }

    static func bytes(_ n: Int64?) -> String {
        guard let n, n > 0 else { return "0 KB" }   // the formatter would say "Zero KB" / "0 bytes" in English
        return ByteCountFormatter.string(fromByteCount: n, countStyle: .file)
    }
}

/// Size of the work on the wall. The wallpaper is re-rendered when the knob is let go, not while it moves.
struct SizeSlider: View {
    @Binding var value: Double
    var compact = false
    @StateObject private var live = Box<Double?>(nil)

    var body: some View {
        HStack(spacing: 10) {
            if !compact { Text(L.t("small")).font(.system(size: 11)).foregroundStyle(Theme.muted).fixedSize() }
            Slider(value: Binding(get: { live.value ?? value }, set: { live.value = $0 }), in: 0.6...1.25, step: 0.05) { editing in
                if !editing, let v = live.value { value = v; live.value = nil }
            }
            .frame(width: compact ? 120 : 180)
            if !compact { Text(L.t("large")).font(.system(size: 11)).foregroundStyle(Theme.muted).fixedSize() }
            Text("\(Int(((live.value ?? value) * 100).rounded()))%").font(.system(size: 11).monospacedDigit()).frame(width: 38, alignment: .trailing)
            if !compact, (live.value ?? value) != 1 {
                Button(L.t("reset")) { value = 1 }.buttonStyle(QuietButtonStyle(active: true))
            }
        }
    }
}

/// A pre-rendered sample (Resources/Previews, made by `wallcheck --styles`): the same picture on each wall, and
/// The Starry Night on one wall under each light. Nothing is rendered while the pointer moves.
struct Preview: View, Equatable {
    let name: String

    static func url(_ name: String) -> URL? {
        if let u = Bundle.main.url(forResource: name, withExtension: "jpg", subdirectory: "Previews") { return u }
        // swift-run fallback without embedding the build machine's absolute path.
        let relative = "Resources/Previews/\(name).jpg"
        var dir = URL(fileURLWithPath: FileManager.default.currentDirectoryPath, isDirectory: true)
        for _ in 0..<8 {
            let candidate = dir.appendingPathComponent(relative)
            if FileManager.default.fileExists(atPath: candidate.path) { return candidate }
            dir.deleteLastPathComponent()
        }
        return nil
    }

    var body: some View {
        Group {
            if let u = Self.url(name), let img = NSImage(contentsOf: u) {
                Image(nsImage: img).resizable().aspectRatio(contentMode: .fit)
            } else {
                Rectangle().fill(Theme.hairline)
            }
        }
        .frame(width: 280, height: 182)
        .clipShape(RoundedRectangle(cornerRadius: 4))
        .overlay(RoundedRectangle(cornerRadius: 4).stroke(Theme.hairline))
        .id(name)
        .transition(.opacity)
        .animation(.easeOut(duration: 0.15), value: name)
    }
}

/// Every light as a word; the one under the pointer is previewed beside the row.
struct LightPicker: View {
    @Binding var selection: Lighting
    @Binding var hovered: Lighting?

    var body: some View {
        LazyVGrid(columns: Array(repeating: GridItem(.fixed(108), spacing: 8, alignment: .leading), count: 3), alignment: .leading, spacing: 10) {
            ForEach(Lighting.allCases) { l in
                Button(L.t("light.\(l.rawValue)")) { selection = l }
                    .buttonStyle(QuietButtonStyle(active: l == selection))
                    .onHover { inside in
                        if inside { hovered = l } else if hovered == l { hovered = nil }
                    }
            }
        }
        .frame(width: 3 * 108 + 2 * 8, alignment: .leading)
    }
}
