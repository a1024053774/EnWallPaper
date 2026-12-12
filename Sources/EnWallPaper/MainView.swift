import AppKit
import SwiftUI
#if canImport(Translation)
import Translation
#endif
import WallCore

enum Tab: String, CaseIterable { case browse, history, extensions, settings }

/// The window is laid out like a broadsheet front page: nameplate, dateline, section bar, then the page itself.
struct MainView: View {
    @EnvironmentObject var model: AppModel
    @StateObject private var tab = Box(Tab.browse)
    @StateObject private var keys = Box<Any?>(nil)

    var body: some View {
        VStack(spacing: 0) {
            Masthead(tab: $tab.value)
            SectionBar(tab: $tab.value)
            Group {
                switch tab.value {
                case .browse: BrowseView()
                case .history: HistoryView(tab: $tab.value)
                case .extensions: ExtensionsView(tab: $tab.value)
                case .settings: SettingsView()
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
        }
        .padding(.horizontal, 28)
        .background(Theme.paper)
        .foregroundStyle(Theme.ink)
        .overlay(alignment: .bottom) { Toast() }
        .frame(minWidth: 1040, minHeight: 680)
        .focusEffectDisabled()
        .onAppear { keys.value = keys.value ?? NSEvent.addLocalMonitorForEvents(matching: .keyDown) { handleKey($0) } }
        .onDisappear { if let m = keys.value { NSEvent.removeMonitor(m); keys.value = nil } }
        .id(model.uiLanguage)   // re-render every string when the interface language changes
    }
}

/// A one-pixel host for SwiftUI's translation task. `TranslationSession.Configuration` contains only the language
/// pair, so two generations of the same pair are indistinguishable to `.translationTask`; the host's `.id` therefore
/// includes the whole request (pair + generation). Replacing the request reliably replaces this host and starts a new
/// task without rebuilding the window or menu panel themselves.
struct TranslationTaskHost: View {
    @ObservedObject var model: AppModel

    var body: some View {
        Color.clear
            .frame(width: 1, height: 1)
            .accessibilityHidden(true)
            .translationTaskIfAvailable(model)
            .id(model.translationConfig)
    }
}

extension View {
    @ViewBuilder
    func translationTaskIfAvailable(_ model: AppModel) -> some View {
        if #available(macOS 15, *) {
            self.translationTask(model.translationConfig.map {
                TranslationSession.Configuration(source: Locale.Language(identifier: $0.source),
                                                 target: Locale.Language(identifier: $0.target))
            }) { session in
                guard let request = model.translationConfig else { return }
                // A newer generation can appear while the old one is draining. Wait for that drain's cancellation/
                // completion instead of dropping this request; otherwise a same-pair generation would never run.
                while !model.claimTranslationPass(request) {
                    if Task.isCancelled || model.translationConfig != request { return }
                    try? await Task.sleep(nanoseconds: 100_000_000)
                }
                if Task.isCancelled {
                    model.abandonTranslationClaim()
                    return
                }
                let result = await Translator.shared.drain(using: session, request: request)
                await model.translationReady(request: request, result: result)
            }
        } else {
            self
        }
    }

    /// Runs SwiftUI's translation task when the model asks for it. On macOS 14 the host stays inert; see
    /// docs/compatibility.md. The real host is a tiny background view so both the window and menu panel can carry one.
    @ViewBuilder
    func translationHook(_ model: AppModel) -> some View {
        self.background(alignment: .topLeading) { TranslationTaskHost(model: model) }
    }
}

extension MainView {
    /// ← → leaf through the works, ↩ hangs the selected one. Only in the browse page of this window, and not while
    /// typing (the search box needs its arrow keys).
    func handleKey(_ e: NSEvent) -> NSEvent? {
        guard tab.value == .browse, e.window?.identifier?.rawValue.hasPrefix("main") ?? false || e.window?.title == "EnWallPaper",
              e.modifierFlags.intersection([.command, .option, .control]).isEmpty,
              !(e.window?.firstResponder is NSText) else { return e }
        switch e.keyCode {
        case 123: model.moveSelection(-1)
        case 124: model.moveSelection(1)
        case 36, 76: if let s = model.selected { Task { await model.apply(s) } }
        default: return e
        }
        return nil
    }
}

struct Masthead: View {
    @EnvironmentObject var model: AppModel
    @Binding var tab: Tab

    static var issue: Int { Calendar.current.ordinality(of: .day, in: .year, for: Date()) ?? 1 }
    static var dateline: String {
        let f = DateFormatter()
        f.locale = Locale(identifier: L.lang == .zh ? "zh_CN" : "en_US")
        f.dateFormat = L.lang == .zh ? "y年M月d日 EEEE" : "EEEE, MMMM d, y"
        return f.string(from: Date())
    }

    var body: some View {
        VStack(spacing: 0) {
            // Ears: edition on the left, the pages on the right, title centred between them.
            ZStack {
                VStack(spacing: 2) {
                    Text(L.t("paperName")).font(L.lang == .zh ? Theme.serif(38, weight: .black) : Theme.masthead(44))
                        .tracking(L.lang == .zh ? 6 : 0)
                    Text(L.t("paperMotto")).font(Theme.serif(11.5, italic: true)).foregroundStyle(Theme.muted)
                }
                HStack(alignment: .top) {
                    VStack(alignment: .leading, spacing: 3) {
                        Text("ENWALLPAPER").font(Theme.caps(9.5)).tracking(2)
                        Text("\(L.t("vol")) · \(String(format: L.t("no"), Self.issue))").font(Theme.serif(11)).foregroundStyle(Theme.muted)
                    }
                    .padding(8)
                    .overlay(Rectangle().stroke(Theme.ink, lineWidth: 0.8))
                    Spacer()
                    HStack(spacing: 18) {
                        ForEach(Tab.allCases, id: \.self) { t in
                            Button(L.t(t.rawValue)) { tab = t }.buttonStyle(QuietButtonStyle(active: tab == t))
                        }
                    }
                }
            }
            .padding(.top, 34).padding(.bottom, 12)

            DoubleRule()
            HStack(spacing: 14) {
                Text(Self.dateline).font(Theme.serif(12))
                Spacer()
                if model.busy || model.loading {
                    ProgressView().controlSize(.small).scaleEffect(0.7)
                    Text(L.t("loading")).font(Theme.serif(11.5, italic: true)).foregroundStyle(Theme.muted)
                }
                if let c = model.current {
                    Button { model.browse(c); tab = .browse } label: {
                        HStack(spacing: 6) {
                            Text(L.t("onTheWall").uppercased()).font(Theme.caps(9.5)).tracking(1.4).foregroundStyle(Theme.muted)
                            Text(c.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? c.title).font(Theme.serif(12.5, italic: true)).lineLimit(1)
                        }
                    }
                    .buttonStyle(.plain)
                    .frame(maxWidth: 420, alignment: .trailing)
                }
            }
            .padding(.vertical, 7)
            InkRule(weight: 0.7)
        }
    }
}

/// Sources as newspaper sections, grouped under small-caps department heads.
struct SectionBar: View {
    @EnvironmentObject var model: AppModel
    @Binding var tab: Tab

    var body: some View {
        VStack(spacing: 0) {
            ScrollView(.horizontal) {
                HStack(spacing: 0) {
                    ForEach(SourceGroup.allCases, id: \.self) { g in
                        HStack(spacing: 14) {
                            Text(L.t(g.rawValue).uppercased()).font(Theme.caps(9)).tracking(1.6).foregroundStyle(Theme.faint)
                            ForEach(LocalSection.catalog.sections.filter { $0.group == g }) { section in
                                Button(section.title) { model.selectAlbum(.section(section)); tab = .browse }
                                    .buttonStyle(QuietButtonStyle(active: model.album?.id == section.id && tab == .browse))
                            }
                            if g == .photo, let first = SwiftAlbum.all.first {
                                Button(L.t("swiftGallery")) { model.selectAlbum(.album(model.album?.swiftAlbum ?? first)); tab = .browse }
                                    .buttonStyle(QuietButtonStyle(active: model.album?.swiftAlbum != nil && tab == .browse))
                            }
                            ForEach(SourceID.allCases.filter { $0.group == g }) { s in
                                Button(L.source(s)) { model.source = s; tab = .browse }
                                    .buttonStyle(QuietButtonStyle(active: model.album == nil && model.source == s && tab == .browse))
                            }
                        }
                        .padding(.horizontal, 16)
                        if g != SourceGroup.allCases.last { Rectangle().fill(Theme.hairline).frame(width: 1, height: 16) }
                    }
                }
                .padding(.vertical, 10)
            }
            .scrollIndicators(.never)
            DoubleRule()
        }
    }
}

struct Toast: View {
    @EnvironmentObject var model: AppModel
    var body: some View {
        if let t = model.toast {
            HStack(spacing: 7) {
                if model.positiveToast {
                    Image(systemName: "checkmark")
                        .font(.system(size: 11, weight: .bold))
                        .transition(.scale(scale: 0.55).combined(with: .opacity))   // impact frame: one clear confirmation beat
                }
                Text(t)
            }
            .font(Theme.serif(12.5))
            .foregroundStyle(Theme.paper)
            .padding(.horizontal, 16).padding(.vertical, 9)
            .background(Theme.ink)
            .padding(.bottom, 22)
            .id(model.toastID)
            .transition(.move(edge: .bottom).combined(with: .opacity))
            .animation(.spring(duration: 0.35), value: model.toastID)
        }
    }
}
