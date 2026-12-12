import SwiftUI
import WallCore

/// Every wallpaper that has been up, newest first, filed under Today / Yesterday / This week / each month, with a
/// search box and a source filter for when the list grows long.
struct HistoryView: View {
    @EnvironmentObject var model: AppModel
    @Binding var tab: Tab
    @StateObject private var query = Box("")
    @StateObject private var source = Box<String?>(nil)

    var body: some View {
        VStack(spacing: 0) {
            header.padding(.top, 16).padding(.bottom, 12)
            InkRule(weight: 0.7)
            if model.history.isEmpty {
                message(L.t("emptyHistory"))
            } else if groups.isEmpty {
                message(L.lang == .zh ? "没有找到符合条件的记录" : "Nothing matches")
            } else {
                ScrollView {
                    LazyVStack(alignment: .leading, spacing: 0, pinnedViews: [.sectionHeaders]) {
                        ForEach(groups, id: \.title) { g in
                            Section {
                                LazyVGrid(columns: [GridItem(.adaptive(minimum: 196, maximum: 260), spacing: 24, alignment: .top)],
                                          alignment: .leading, spacing: 26) {
                                    ForEach(g.entries) { HistoryCard(entry: $0, tab: $tab) }
                                }
                                .padding(.top, 14).padding(.bottom, 34)
                            } header: {
                                GroupHead(title: g.title, count: g.entries.count)
                            }
                        }
                    }
                }
                .scrollIndicators(.never)
            }
        }
    }

    var header: some View {
        HStack(alignment: .lastTextBaseline, spacing: 22) {
            VStack(alignment: .leading, spacing: 3) {
                Text(L.t("history")).font(Theme.serif(26, weight: .bold))
                HStack(spacing: 8) {
                    Paren(text: "\(model.history.count) \(L.lang == .zh ? "次上墙" : "wallpapers")")
                    if let first = model.history.last?.appliedAt {
                        Text((L.lang == .zh ? "自 " : "since ") + Self.longDate.string(from: first))
                            .font(Theme.serif(12, italic: true)).foregroundStyle(Theme.muted)
                    }
                }
            }
            Spacer(minLength: 12)
            if model.history.count > 8 {
                SearchField(text: $query.value)
                if sources.count > 1 {
                    IndexMenu(title: L.lang == .zh ? "来源" : "Source", current: source.value.map(sectionTitle) ?? L.t("all"),
                              options: sources.map { ($0.0, "\(sectionTitle($0.0))  (\($0.1))") }) { source.value = $0 }
                }
                if !query.value.isEmpty || source.value != nil {
                    Button(L.t("clear")) { query.value = ""; source.value = nil }.buttonStyle(QuietButtonStyle(active: true))
                }
            }
        }
    }

    func message(_ text: String) -> some View {
        Text(text).font(Theme.serif(15, italic: true)).foregroundStyle(Theme.muted)
            .frame(maxWidth: .infinity, maxHeight: .infinity)
    }

    private func section(_ art: Artwork) -> String {
        if let section = LocalSection.section(of: art) { return section.id }
        return SwiftAlbum.album(of: art) == nil ? art.source.rawValue : "swiftGallery"
    }

    private func sectionTitle(_ key: String) -> String {
        LocalSection.catalog.sections.first { $0.id == key }?.title ?? SourceID(rawValue: key).map(L.source) ?? L.t("swiftGallery")
    }

    /// Sources in the history, most used first.
    var sources: [(String, Int)] {
        Dictionary(grouping: model.history, by: { section($0.art) }).map { ($0.key, $0.value.count) }.sorted { $0.1 > $1.1 }
    }

    struct Group { var title: String; var entries: [HistoryEntry] }

    var groups: [Group] {
        let q = query.value.trimmingCharacters(in: .whitespaces)
        let list = model.history.filter { h in
            (source.value == nil || section(h.art) == source.value) && (q.isEmpty || AppModel.matches(h.art, q))
        }
        var out: [Group] = []
        for h in list {
            let t = Self.groupTitle(h.appliedAt)
            if out.last?.title == t { out[out.count - 1].entries.append(h) } else { out.append(Group(title: t, entries: [h])) }
        }
        return out
    }

    static func groupTitle(_ d: Date) -> String {
        let cal = Calendar.current
        if cal.isDateInToday(d) { return L.lang == .zh ? "今天" : "Today" }
        if cal.isDateInYesterday(d) { return L.lang == .zh ? "昨天" : "Yesterday" }
        if let week = cal.date(byAdding: .day, value: -6, to: cal.startOfDay(for: Date())), d >= week {
            return L.lang == .zh ? "本周" : "This week"
        }
        return month.string(from: d)
    }

    static var month: DateFormatter {
        let f = DateFormatter()
        f.locale = Locale(identifier: L.lang == .zh ? "zh_CN" : "en_US")
        f.setLocalizedDateFormatFromTemplate("yMMMM")
        return f
    }

    static var longDate: DateFormatter {
        let f = DateFormatter()
        f.locale = Locale(identifier: L.lang == .zh ? "zh_CN" : "en_US")
        f.setLocalizedDateFormatFromTemplate("yMMMd")
        return f
    }
}

/// A date heading that stays at the top while its entries scroll under it.
struct GroupHead: View {
    let title: String
    let count: Int
    var body: some View {
        VStack(spacing: 0) {
            HStack(alignment: .firstTextBaseline, spacing: 10) {
                Text(title).font(Theme.serif(17, weight: .semibold))
                Text("\(count)").font(.system(size: 11).monospacedDigit()).foregroundStyle(Theme.faint)
                Spacer()
            }
            .padding(.top, 18).padding(.bottom, 7)
            Hairline()
        }
        .background(Theme.paper)
    }
}

struct HistoryCard: View {
    @EnvironmentObject var model: AppModel
    let entry: HistoryEntry
    @Binding var tab: Tab
    @StateObject private var hover = Box(false)

    var art: Artwork { entry.art }
    var onWall: Bool { model.isOnWall(art) }

    var body: some View {
        VStack(alignment: .leading, spacing: 7) {
            Color.clear.aspectRatio(16 / 10, contentMode: .fit)   // the frame sets the size; a fill image alone would grow it
                .overlay(Thumb(url: art.thumbURL ?? art.imageURL, maxPixel: 600))
                .clipped()
                .overlay(Rectangle().stroke(Theme.hairline, lineWidth: 1))
                .overlay(alignment: .topLeading) {
                    if onWall {
                        Text(L.t("onTheWall")).font(Theme.caps(8.5)).tracking(1.2)
                            .padding(.horizontal, 6).padding(.vertical, 3)
                            .background(Theme.ink).foregroundStyle(Theme.paper).padding(7)
                    }
                }
                .overlay(alignment: .bottomTrailing) {
                    if hover.value && !onWall {
                        Button(L.t("setWallpaper")) { Task { await model.apply(art) } }
                            .font(.system(size: 11, weight: .medium))
                            .buttonStyle(.plain)
                            .padding(.horizontal, 8).padding(.vertical, 4)
                            .background(Theme.paper.opacity(0.92)).foregroundStyle(Theme.ink)
                            .padding(7)
                    }
                }
            Text(art.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? art.title)
                .font(Theme.serif(13.5, italic: true)).lineLimit(1)
            HStack(spacing: 6) {
                Text(byline).lineLimit(1)
                Spacer(minLength: 4)
                Text(Self.time(entry.appliedAt)).monospacedDigit().foregroundStyle(Theme.faint)
            }
            .font(.system(size: 10.5)).foregroundStyle(Theme.muted)
        }
        .contentShape(Rectangle())
        .onHover { hover.value = $0 }
        .onTapGesture(count: 2) { Task { await model.apply(art) } }
        .onTapGesture { model.browse(art); tab = .browse }
        .help(art.title)
        .contextMenu {
            Button(L.t("setWallpaper")) { Task { await model.apply(art) } }
            Button(L.t("save")) { Task { await model.save(art) } }
            if let p = art.pageURL { Button(L.t("openSource")) { NSWorkspace.shared.open(p) } }
            Divider()
            Button(L.lang == .zh ? "从历史中删除" : "Remove from history", role: .destructive) { Task { await model.removeHistory(entry) } }
        }
    }

    var byline: String {
        let who = L.lang == .zh ? art.artistZh ?? PainterNames.zh(art.artist) ?? art.artist : art.artist   // the entry may come from another source than the one open
        return [who, GalleryCollection.containing(art)?.title ?? L.source(art.source)].compactMap { $0 }.joined(separator: " · ")
    }

    /// "14:05" today, "11月3日 14:05" earlier.
    static func time(_ d: Date) -> String {
        let f = DateFormatter()
        f.locale = Locale(identifier: L.lang == .zh ? "zh_CN" : "en_US")
        f.setLocalizedDateFormatFromTemplate(Calendar.current.isDateInToday(d) ? "Hm" : "MMMdHm")
        return f.string(from: d)
    }
}
