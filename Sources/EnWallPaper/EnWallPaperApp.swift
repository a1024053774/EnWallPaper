import AppKit
import SwiftUI
import WallCore

@main
struct EnWallPaperApp: App {
    @StateObject private var model = AppModel()

    var body: some Scene {
        Window("EnWallPaper", id: "main") {
            MainView()
                .environmentObject(model)
                .translationHook(model)
        }
        .windowStyle(.hiddenTitleBar)
        .defaultSize(width: 1240, height: 800)

        MenuBarExtra {
            // A menu-bar label is not in a window and cannot host SwiftUI's translation task; the visible panel can.
            MenuPanel().environmentObject(model).id(model.uiLanguage).translationHook(model)
        } label: {
            Image(systemName: "photo.artframe")
        }
        .menuBarExtraStyle(.window)
    }
}

/// The menu-bar panel: what is on the wall, the controls to change it, and the gallery settings, without opening the window.
struct MenuPanel: View {
    @EnvironmentObject var model: AppModel
    @ObservedObject var updates = UpdateManager.shared
    @Environment(\.openWindow) private var openWindow

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            nowShowing
            controls
            Hairline()
            settings
            if case .available(let update) = updates.phase {
                Hairline()
                VStack(alignment: .leading, spacing: 6) {
                    Text(L.t("updateAvailable").replacingOccurrences(of: "%@", with: update.version)).font(Theme.serif(13, italic: true))
                    HStack(spacing: 14) {
                        if updates.acceptsPublicUpdates {
                            Button(L.t("updateInstall")) { Task { await updates.install(update) } }.buttonStyle(QuietButtonStyle(active: true))
                        }
                        Button(L.t("updateOpen")) { NSWorkspace.shared.open(update.pageURL) }.buttonStyle(QuietButtonStyle())
                    }
                }
            }
            if !model.upNext(4).isEmpty {
                Hairline()
                upNext
            }
            Hairline()
            HStack {
                Button(L.t("openWindow")) { openMain() }
                Spacer()
                Button(L.t("quit")) { NSApp.terminate(nil) }
            }
            .buttonStyle(QuietButtonStyle(active: false))
        }
        .padding(16)
        .frame(width: 320)
        .background(Theme.paper)
        .foregroundStyle(Theme.ink)
        .id(model.uiLanguage)   // localized strings live in L.lang; rebuild the panel after a language switch
    }

    func openMain() {
        openWindow(id: "main")
        NSApp.activate(ignoringOtherApps: true)
    }

    @ViewBuilder var nowShowing: some View {
        if let c = model.current {
            Color.clear.frame(maxWidth: .infinity).frame(height: 168)
                .overlay(Thumb(url: c.thumbURL ?? c.imageURL, maxPixel: 700)).clipped()
                .contentShape(Rectangle())
                .onTapGesture { model.browse(c); openMain() }
                .help(L.lang == .zh ? "在窗口中查看" : "Show in window")
            VStack(alignment: .leading, spacing: 3) {
                if let a = L.lang == .zh ? c.artistZh ?? PainterNames.zh(c.artist) ?? c.artist : c.artist { Text(a).font(.system(size: 11.5, weight: .semibold)).lineLimit(1) }
                Text(c.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? c.title).font(Theme.serif(15, italic: true)).lineLimit(2)
                Text([GalleryCollection.containing(c)?.title ?? L.source(c.source), c.date].compactMap { $0 }.joined(separator: " · "))
                    .font(.system(size: 10.5)).foregroundStyle(Theme.muted).lineLimit(1)
            }
        } else {
            Text(L.lang == .zh ? "还没有设置过壁纸" : "No wallpaper yet").font(Theme.serif(15, italic: true)).foregroundStyle(Theme.muted)
        }
    }

    var controls: some View {
        HStack(spacing: 18) {
            Button { Task { await model.step(-1) } } label: { Image(systemName: "arrow.left") }.help(L.t("previous"))
            Button { Task { await model.step(1) } } label: { Image(systemName: "arrow.right") }.help(L.t("next"))
            Button { Task { await model.shuffle() } } label: { Image(systemName: "shuffle") }.help(L.lang == .zh ? "随机一幅" : "Random")
            if let c = model.current {
                Button { Task { await model.save(c) } } label: { Image(systemName: "arrow.down.to.line") }.help(L.t("save"))
            }
            Spacer()
            if model.busy || model.loading { ProgressView().controlSize(.small) }
        }
        .buttonStyle(QuietButtonStyle())
    }

    var settings: some View {
        VStack(alignment: .leading, spacing: 10) {
            if DisplayMenu.useful(model) { line(L.t("applyTo")) { DisplayMenu() } }
            line(L.lang == .zh ? "来源" : "Source") {
                Menu {
                    ForEach(SourceGroup.allCases, id: \.self) { g in
                        Section(L.t(g.rawValue)) {
                            ForEach(LocalSection.catalog.sections.filter { $0.group == g }) { section in
                                Button(section.title) { model.selectAlbum(.section(section)) }
                            }
                            ForEach(SourceID.allCases.filter { $0.group == g }) { s in
                                Button { model.source = s } label: {
                                    if model.album == nil && s == model.source { Label(L.source(s), systemImage: "checkmark") } else { Text(L.source(s)) }
                                }
                            }
                        }
                    }
                    if !SwiftAlbum.all.isEmpty {
                        Menu(L.t("swiftGallery")) {
                            ForEach(SwiftAlbum.all) { album in
                                Button(album.title) { model.selectAlbum(.album(album)) }
                            }
                        }
                    }
                } label: { Text(model.sectionTitle) }
                .menuStyle(.borderlessButton).fixedSize()
            }
            line(L.t("fit")) {
                Segmented(selection: $model.fit, options: FitMode.allCases) { L.t($0.rawValue) }
            }
            if model.fit == .matte {
                // Walls of the tone in use (light or dark), curator tile first.
                VStack(alignment: .leading, spacing: 5) {
                    HStack {
                        Text(L.t("wall.\(model.tone.rawValue)")).font(.system(size: 11)).foregroundStyle(Theme.muted)
                        Spacer()
                        Segmented(selection: $model.toneMode, options: ToneMode.allCases) { L.t("tone.\($0.rawValue)") }
                    }
                    let t = model.tone
                    LazyVGrid(columns: Array(repeating: GridItem(.fixed(50), spacing: 6), count: 5), spacing: 6) {
                        tile(on: model.wall(for: t) == nil, help: L.t("style.curated")) {
                            StylePicker.curatedTile(t)
                        } action: { model.setWall(nil, for: t) }
                        ForEach(GalleryStyle.styles(t)) { s in
                            tile(on: model.wall(for: t) == s, help: L.t("style.\(s.rawValue)")) {
                                StylePicker.swatch(s)
                            } action: { model.setWall(s, for: t) }
                        }
                    }
                }
                line(L.t("artScale")) {
                    SizeSlider(value: $model.artScale, compact: true).controlSize(.small)
                }
                line(L.t("lighting")) {
                    Menu {
                        ForEach(Lighting.allCases, id: \.self) { l in
                            Button { model.lighting = l } label: {
                                if l == model.lighting { Label(L.t("light.\(l.rawValue)"), systemImage: "checkmark") } else { Text(L.t("light.\(l.rawValue)")) }
                            }
                        }
                    } label: { Text(L.t("light.\(model.lighting.rawValue)")) }
                    .menuStyle(.borderlessButton).fixedSize()
                }
            }
            line(L.t("schedule")) {
                Menu {
                    ForEach(Interval.allCases) { i in
                        Button { model.interval = i } label: {
                            if i == model.interval { Label(L.t(i.key), systemImage: "checkmark") } else { Text(L.t(i.key)) }
                        }
                    }
                } label: { Text(L.t(model.interval.key)) }
                .menuStyle(.borderlessButton).fixedSize()
            }
        }
        .font(.system(size: 12))
    }

    var upNext: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(L.lang == .zh ? "接下来" : "Up next").font(.system(size: 11)).foregroundStyle(Theme.muted)
            HStack(spacing: 6) {
                ForEach(model.upNext(4)) { a in
                    Thumb(url: a.thumbURL ?? a.imageURL, maxPixel: 300)
                        .frame(width: 68, height: 46).clipped()
                        .contentShape(Rectangle())
                        .onTapGesture { model.selected = a; Task { await model.apply(a) } }
                        .help(a.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? a.title)
                }
            }
        }
    }

    func line<C: View>(_ title: String, @ViewBuilder _ control: () -> C) -> some View {
        HStack {
            Text(title).font(.system(size: 11)).foregroundStyle(Theme.muted)
            Spacer()
            control()
        }
    }

    func tile<V: View>(on: Bool, help: String, @ViewBuilder _ content: () -> V, action: @escaping () -> Void) -> some View {
        content()
            .frame(width: 50, height: 34).clipped()
            .overlay(Rectangle().stroke(Theme.ink.opacity(on ? 0.9 : 0), lineWidth: 1.2).padding(-2))
            .contentShape(Rectangle())
            .onTapGesture(perform: action)
            .help(help)
    }
}
