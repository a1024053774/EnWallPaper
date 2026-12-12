import SwiftUI
import WallCore

struct BrowseView: View {
    @EnvironmentObject var model: AppModel

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            header.padding(.top, 16).padding(.bottom, 12)
            if let album = model.album, album.swiftAlbum != nil {
                HStack {
                    Text(L.t("album")).font(Theme.caps(12)).foregroundStyle(Theme.muted)
                    Menu {
                        ForEach(SwiftAlbum.all) { entry in
                            Button(entry.title) { model.selectAlbum(.album(entry)) }
                        }
                    } label: {
                        Text(album.title).font(Theme.serif(17, weight: .bold))
                    }.menuStyle(.borderlessButton).accessibilityLabel(L.t("album")).accessibilityValue(album.title)
                    Spacer()
                    if let path = model.albumFolder {
                        Button(L.t("removeAlbumPhotos")) { model.removeAlbumFolder(album) }
                            .help(path)
                    }
                    Button(L.t("addAlbumPhotos")) {
                        let panel = NSOpenPanel()
                        panel.canChooseDirectories = true
                        panel.canChooseFiles = false
                        if panel.runModal() == .OK, let path = panel.url?.path { model.selectAlbum(album, folder: path) }
                    }
                }.buttonStyle(QuietButtonStyle()).padding(.bottom, 10)
            }
            InkRule(weight: 0.7)
            if let error = model.error {
                VStack(spacing: 12) {
                    Text(error).font(Theme.serif(13, italic: true)).foregroundStyle(Theme.muted)
                    Button(L.t("retry")) { Task { await model.reload() } }.buttonStyle(QuietButtonStyle(active: true))
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            } else if !model.items.isEmpty && model.visible.isEmpty && !model.showMap {
                VStack(spacing: 12) {
                    Text(L.lang == .zh ? "没有找到符合条件的作品" : "Nothing matches").font(Theme.serif(15, italic: true)).foregroundStyle(Theme.muted)
                    Button(L.t("clear")) { model.clearFilters() }.buttonStyle(QuietButtonStyle(active: true))
                }
                .frame(maxWidth: .infinity, maxHeight: .infinity)
            } else if model.showMap && !model.countries.isEmpty {
                CountryMapView()
            } else if model.exhibition && !model.items.isEmpty {
                ExhibitionView()
            } else if let art = model.selected ?? model.visible.first {
                // Measure the remaining page height and give the strip its fixed share first. Without this explicit
                // constraint the detail article sizes its ScrollView from the ideal text height at compact window
                // sizes, letting title text run underneath the footer button.
                GeometryReader { geo in
                    VStack(spacing: 0) {
                        Detail(art: art)
                            .frame(height: max(geo.size.height - 128, 180))
                            .clipped()
                        DoubleRule()
                        Strip().frame(height: 128)
                    }
                }
            } else {
                Spacer()
            }
        }
    }

    /// Section title and edition note on the left, the index (filters) on the right. At the minimum window width the
    /// filters move to a second row instead of crushing the newspaper masthead and the artwork area.
    var header: some View {
        ViewThatFits(in: .horizontal) {
            headerFull.fixedSize(horizontal: true, vertical: false)
            headerCompact
        }
    }

    var heading: some View {
        VStack(alignment: .leading, spacing: 3) {
            Text(model.sectionTitle).font(Theme.serif(26, weight: .bold)).fixedSize()
            HStack(spacing: 8) {
                Paren(text: "\(model.visible.count) \(L.t(model.album == nil && model.source.group == .art ? "works" : "pictures"))")
                Text(model.album == nil ? L.sourceNote(model.source) : L.t(model.album?.swiftAlbum == nil ? "customSection" : "swiftNote")).font(Theme.serif(12, italic: true)).foregroundStyle(Theme.muted).lineLimit(1)
                if model.visible.count > 1 {
                    Text(L.lang == .zh ? "← → 翻阅 · ↩ 设为壁纸" : "← → browse · ↩ set as wallpaper")
                        .font(.system(size: 10.5)).foregroundStyle(Theme.faint).lineLimit(1)
                }
            }
        }
    }

    var modeControls: some View {
        HStack(spacing: 12) {
            Button(L.lang == .zh ? "版面" : "Page") { model.exhibition = false; model.showMap = false }
                .buttonStyle(QuietButtonStyle(active: !model.exhibition && !model.showMap))
            Button(L.lang == .zh ? "展厅" : "Galleries") { model.exhibition = true; model.showMap = false }
                .buttonStyle(QuietButtonStyle(active: model.exhibition && !model.showMap))
            if model.countries.count > 1 {
                Button(L.t("map")) { model.showMap = true }.buttonStyle(QuietButtonStyle(active: model.showMap))
            }
        }
    }

    var refreshButton: some View {
        Button { Task { await model.reload() } } label: { Image(systemName: "arrow.clockwise") }
            .buttonStyle(QuietButtonStyle())
            .help(L.t("refresh"))
    }

    var headerFull: some View {
        HStack(alignment: .lastTextBaseline, spacing: 22) {
            heading
            Spacer(minLength: 12)
            HStack(spacing: 12) {
                modeControls
                Rectangle().fill(Theme.hairline).frame(width: 1, height: 14)
                if model.album == nil && model.source == .bing {
                    IndexMenu(title: L.t("region"), current: L.market(BingMarket.all.first { $0.id == model.bingMarket } ?? BingMarket.all[0]),
                              options: BingMarket.all.map { ($0.id, L.market($0)) }) { if let m = $0 { model.bingMarket = m } }
                    bingMonths
                }
                if model.items.count > 12 { SearchField(text: $model.query) }
                if !model.items.isEmpty { index }
                refreshButton
            }
        }
    }

    var headerCompact: some View {
        VStack(alignment: .leading, spacing: 10) {
            HStack(alignment: .lastTextBaseline, spacing: 16) {
                heading
                Spacer(minLength: 8)
                modeControls
                if model.items.count > 12 { SearchField(text: $model.query) }
                refreshButton
            }
            HStack(spacing: 12) {
                if model.album == nil && model.source == .bing {
                    IndexMenu(title: L.t("region"), current: L.market(BingMarket.all.first { $0.id == model.bingMarket } ?? BingMarket.all[0]),
                              options: BingMarket.all.map { ($0.id, L.market($0)) }) { if let m = $0 { model.bingMarket = m } }
                    bingMonths
                }
                if !model.items.isEmpty { index }
            }
        }
    }

    /// Year, then month, from the Bing archive; "最近 8 天" is Bing's own feed.
    @ViewBuilder var bingMonths: some View {
        let months = (BingMarket.all.first { $0.id == model.bingMarket } ?? BingMarket.all[0]).archiveMonths
        let years = Array(Set(months.map { String($0.prefix(4)) })).sorted(by: >)
        let year = model.bingMonth.map { String($0.prefix(4)) }
        let latest = L.lang == .zh ? "最近 8 天" : "Last 8 days"
        IndexMenu(title: L.lang == .zh ? "年份" : "Year", current: year ?? latest,
                  options: years.map { ($0, $0) }, allLabel: latest) { y in
            model.bingMonth = y.flatMap { y in months.first { $0.hasPrefix(y) } }   // the year's latest month
        }
        if let year, let current = model.bingMonth {
            IndexMenu(title: L.lang == .zh ? "月份" : "Month", current: Self.monthName(current),
                      options: months.filter { $0.hasPrefix(year) }.map { ($0, Self.monthName($0)) }, allLabel: latest) { model.bingMonth = $0 }
        }
    }

    static func monthName(_ m: String) -> String {
        let n = Int(m.suffix(2)) ?? 1
        return L.lang == .zh ? "\(n) 月" : DateFormatter().monthSymbols[n - 1]
    }

    @ViewBuilder var index: some View {
        let eras = model.eras, artists = model.artists, genres = model.genres, movements = model.movements, countries = model.countries
        if countries.count > 1 {
            IndexMenu(title: L.t("country"), current: model.countryFilter.flatMap(Countries.country).map { L.lang == .zh ? $0.zh : $0.en } ?? L.t("all"),
                      options: countries.map { c, n in (c.id, "\(L.lang == .zh ? c.zh : c.en)  (\(n))") }) { model.countryFilter = $0 }
        }
        if eras.count > 1 {
            IndexMenu(title: L.t("era"), current: model.eraFilter.map(L.era) ?? L.t("all"),
                      options: eras.map { ($0.0, "\(L.era($0.0))  (\($0.1))") }) { model.eraFilter = $0 }
        }
        if artists.count > 1 {
            // "梵高 · Vincent van Gogh (28)": the name people know, then the original to tell namesakes apart.
            IndexMenu(title: L.t("artist"), current: model.artistFilter.map(model.artistName) ?? L.t("all"),
                      options: artists.prefix(150).map { a in
                          let zh = model.artistName(a.0)
                          return (a.0, zh == a.0 ? "\(a.0)  (\(a.1))" : "\(zh) · \(a.0)  (\(a.1))")
                      }) { model.artistFilter = $0 }
        }
        if movements.count > 1 {
            IndexMenu(title: L.t("movement"), current: model.movementFilter ?? L.t("all"),
                      options: movements.prefix(60).map { ($0.0, "\($0.0)  (\($0.1))") }) { model.movementFilter = $0 }
        }
        if genres.count > 1 {
            IndexMenu(title: L.t("genre"), current: model.genreFilter.map(L.genre) ?? L.t("all"),
                      options: genres.map { ($0.0, "\(L.genre($0.0))  (\($0.1))") }) { model.genreFilter = $0 }
        }
        if model.source == .masterpieces && !model.userQIDs.isEmpty {
            Button(L.t("userAdded")) { model.userOnly.toggle() }.buttonStyle(QuietButtonStyle(active: model.userOnly))
        }
        if model.eraFilter != nil || model.artistFilter != nil || model.countryFilter != nil || model.movementFilter != nil || model.genreFilter != nil || model.userOnly || !model.query.isEmpty {
            Button(L.t("clear")) { model.clearFilters() }.buttonStyle(QuietButtonStyle(active: true))
        }
    }
}

// MARK: - Detail

struct Detail: View {
    @EnvironmentObject var model: AppModel
    let art: Artwork
    @StateObject private var editing = Box(false)

    var body: some View {
        HStack(spacing: 0) {
            // Lead picture with its figure caption, like a front-page photo.
            VStack(alignment: .leading, spacing: 8) {
                Thumb(url: art.thumbURL ?? art.imageURL, maxPixel: 900, contentMode: .fit)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                    .id(art.id)
                    .transition(.opacity)
                Text(figCaption).font(Theme.serif(11, italic: true)).foregroundStyle(Theme.muted)
                    .lineLimit(2).fixedSize(horizontal: false, vertical: true)
            }
            .padding(.vertical, 18).padding(.trailing, 24)
            Rectangle().fill(Theme.hairline).frame(width: 1).padding(.vertical, 18)
            article.frame(minWidth: 340, idealWidth: 430, maxWidth: 430)
        }
        .animation(.easeInOut(duration: 0.3), value: art.id)
    }

    /// Browse text follows the interface language. The wall-label language is deliberately confined to the text
    /// rendered onto the wallpaper; otherwise one detail pane mixes two language choices in the same paragraph.
    var browseCaption: Caption {
        var c = Caption(art)
        if L.lang == .zh {
            c.title = art.titleZh ?? c.title
            c.artist = art.artistZh ?? PainterNames.zh(art.artist) ?? c.artist
        }
        return c
    }

    var figCaption: String {
        let c = browseCaption
        return "\(L.t("fig")) — " + [c.title, c.date, c.credit].compactMap { $0 }.joined(separator: " · ")
    }

    var kicker: String {
        [art.movement, art.genre.map(L.genre), art.year.map { L.era(Era.bucket($0)) }].compactMap { $0 }.joined(separator: " · ")
    }

    var article: some View {
        let c = browseCaption
        return VStack(alignment: .leading, spacing: 0) {
            ScrollView {
                VStack(alignment: .leading, spacing: 10) {
                    if !kicker.isEmpty {
                        Text(kicker.uppercased()).font(Theme.caps(9.5)).tracking(1.6).foregroundStyle(Theme.muted)
                    }
                    Text(c.title).font(Theme.serif(30, weight: .bold)).lineSpacing(-2).fixedSize(horizontal: false, vertical: true)
                    HStack(spacing: 6) {
                        if let a = c.artist { Text(a).font(Theme.serif(13, weight: .semibold)) }
                        if let d = c.date { Text((c.artist == nil ? "" : "· ") + d).font(Theme.serif(13, italic: true)).foregroundStyle(Theme.muted) }
                    }
                    InkRule(weight: 0.7).padding(.vertical, 4)
                    curatorLine
                    body(c)
                    if let cr = c.credit {
                        Text(cr.uppercased()).font(Theme.caps(9)).tracking(1.2).foregroundStyle(Theme.muted).padding(.top, 2)
                    }
                }
                .padding(.leading, 26).padding(.top, 18).padding(.bottom, 12)
            }
            .scrollIndicators(.never)

            VStack(spacing: 12) {
                Button { Task { await model.apply(art) } } label: {
                    HStack(spacing: 8) {
                        if model.busy && model.selected?.id == art.id {
                            ProgressView().controlSize(.small).tint(Theme.paper)
                            Text(L.t("applying"))
                        } else {
                            Text(L.t("setWallpaper"))
                        }
                    }
                }
                .buttonStyle(InkButtonStyle())
                .keyboardShortcut(.return, modifiers: .command)
                detailActions
                    .buttonStyle(QuietButtonStyle())
            }
            .padding(.leading, 26).padding(.vertical, 16)
        }
        .sheet(isPresented: $editing.value) {
            NoteEditor(art: art) { n in Task { await model.saveNote(n, for: art) } }
        }
    }


    /// Navigation and secondary actions. The single row is used when it fits; otherwise the same actions split
    /// into two rows inside the reserved footer instead of covering or clipping the article text.
    var detailActions: some View {
        ViewThatFits(in: .horizontal) {
            HStack(spacing: 16) {
                actionNavigation
                Spacer()
                actionButtons
            }
            VStack(alignment: .trailing, spacing: 8) {
                HStack(spacing: 16) { actionNavigation; Spacer(); saveOrEditButton }
                HStack(spacing: 16) { Spacer(); removeButton; openSourceButton }
            }
        }
    }

    var actionNavigation: some View {
        HStack(spacing: 16) {
            Button { Task { await model.step(-1) } } label: { Image(systemName: "arrow.left") }.help(L.t("previous"))
            Button { Task { await model.step(1) } } label: { Image(systemName: "arrow.right") }.help(L.t("next"))
        }
    }

    var saveOrEditButton: some View {
        Group {
            if art.imageURL.isFileURL {
                Button(L.lang == .zh ? "编辑信息" : "Edit info") { editing.value = true }
            } else {
                Button(L.t("save")) { Task { await model.save(art) } }
            }
        }
    }

    var removeButton: some View {
        Group {
            if art.source == .masterpieces && model.userQIDs.contains(AppModel.qid(of: art)) {
                Button(L.t("removeUserWork")) { Task { await model.removeUserWork(art) } }
            }
        }
    }

    var openSourceButton: some View {
        Group {
            if let page = art.pageURL { Button(L.t("openSource")) { NSWorkspace.shared.open(page) } }
        }
    }

    var actionButtons: some View {
        HStack(spacing: 16) { saveOrEditButton; removeButton; openSourceButton }
    }

    /// Wall text set as newspaper copy: a raised initial, two columns when it is long enough.
    @ViewBuilder func body(_ c: Caption) -> some View {
        if let s = c.summary, !s.isEmpty {
            let cols = Self.columns(s)
            HStack(alignment: .top, spacing: 14) {
                Self.copy(cols.0, initial: true)
                if let second = cols.1 {
                    Rectangle().fill(Theme.hairline).frame(width: 1)
                    Self.copy(second, initial: false)
                }
            }
            .textSelection(.enabled)
        } else if let album = SwiftAlbum.album(of: art) {
            let category = art.imageURL.isFileURL ? "albumLocal" : art.id.hasSuffix(":cover") ? "albumCover"
                : "albumPhoto"
            Text(L.t(category) + (art.title == album.title ? "" : " · " + album.title))
                .font(Theme.serif(12.5, italic: true))
        } else {
            factFile
        }
    }

    static func copy(_ text: String, initial: Bool) -> some View {
        let first = initial ? String(text.prefix(1)) : ""
        let rest = initial ? String(text.dropFirst()) : text
        return (Text(first).font(Theme.serif(30, weight: .bold)) + Text(rest).font(Theme.serif(12.5)))
            .lineSpacing(3.5)
            .foregroundStyle(Theme.ink.opacity(0.9))
            .frame(maxWidth: .infinity, alignment: .topLeading)
            .fixedSize(horizontal: false, vertical: true)
    }

    /// Splits long copy at the sentence end nearest the middle.
    static func columns(_ s: String) -> (String, String?) {
        guard s.count > 280 else { return (s, nil) }
        let mid = s.index(s.startIndex, offsetBy: s.count / 2)
        let ends = s.indices.filter { ".。!?！？".contains(s[$0]) && $0 < s.index(before: s.endIndex) }
        guard let cut = ends.min(by: { abs(s.distance(from: mid, to: $0)) < abs(s.distance(from: mid, to: $1)) }) else { return (s, nil) }
        let i = s.index(after: cut)
        return (String(s[..<i]).trimmingCharacters(in: .whitespaces), String(s[i...]).trimmingCharacters(in: .whitespaces))
    }

    /// For catalogue entries without wall text: the facts, set as a small table.
    var factFile: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text(L.t("factFile").uppercased()).font(Theme.caps(9.5)).tracking(1.6).foregroundStyle(Theme.muted)
            ForEach([(L.t("artist"), browseCaption.artist),
                     (L.t("year"), art.date), (L.t("movement"), art.movement),
                     (L.t("genre"), art.genre.map(L.genre)), (L.t("collection"), art.credit)], id: \.0) { k, v in
                if let v {
                    HStack(alignment: .firstTextBaseline) {
                        Text(k).font(Theme.serif(12)).foregroundStyle(Theme.muted).frame(width: 64, alignment: .leading)
                        Text(v).font(Theme.serif(12.5))
                    }
                }
            }
            if art.source == .masterpieces && model.userQIDs.contains(AppModel.qid(of: art)) {
                HStack(alignment: .firstTextBaseline) {
                    Text(L.t("origin")).font(Theme.serif(12)).foregroundStyle(Theme.muted).frame(width: 64, alignment: .leading)
                    Text(L.t("userAdded")).font(Theme.serif(12.5))
                }
            }
        }
    }

    /// The wall and light this work will hang with, and why: one boxed line above the copy.
    var curatorLine: some View {
        let pick = Curator.recommend(art, tone: model.tone)
        let basis: String = {
            switch pick.basis {
            case "photo", "default": return L.t("basis.\(pick.basis)")
            default: return pick.basis.hasSuffix("th c.") ? (art.year.map { L.era(Era.bucket($0)) } ?? pick.basis) : pick.basis
            }
        }()
        return HStack(spacing: 10) {
            if let url = LocalSection.section(of: art)?.wallSample(for: model.tone) ?? SwiftAlbum.album(of: art)?.wallSample(for: model.tone), let image = NSImage(contentsOf: url) {
                Image(nsImage: image).resizable().scaledToFill().frame(width: 64, height: 36).clipped()
                    .overlay(Rectangle().stroke(Theme.hairline)).accessibilityHidden(true)
            } else {
                StylePicker.swatch(pick.style).scaleEffect(0.62).frame(width: 34, height: 24)
            }
            VStack(alignment: .leading, spacing: 1) {
                Text(L.t("curatorNote").uppercased()).font(Theme.caps(8.5)).tracking(1.4).foregroundStyle(Theme.muted)
                Text("\(L.style(pick.style)) · \(L.light(pick.lighting))").font(Theme.serif(13, weight: .semibold))
                    + Text("  \(L.t("basedOn")) \(basis)").font(Theme.serif(11, italic: true)).foregroundColor(Theme.muted)
            }
            Spacer(minLength: 0)
            if model.wall(for: model.tone) != nil {
                Button(L.t("useCurated")) { model.setWall(nil, for: model.tone) }.buttonStyle(QuietButtonStyle(active: true))
            }
        }
        .padding(.horizontal, 10).padding(.vertical, 7)
        .overlay(Rectangle().stroke(Theme.ink, lineWidth: 0.8))
        .padding(.bottom, 6)
    }

}

// MARK: - Strip

struct Strip: View {
    @EnvironmentObject var model: AppModel

    var body: some View {
        HStack(alignment: .top, spacing: 0) {
            Text(L.t("moreWorks").uppercased()).font(Theme.caps(9.5)).tracking(1.6).foregroundStyle(Theme.muted)
                .rotationEffect(.degrees(-90)).fixedSize().frame(width: 18, height: 110)
            ScrollViewReader { proxy in
                ScrollView(.horizontal) {
                    LazyHStack(alignment: .top, spacing: 16) {
                        ForEach(model.visible) { a in
                            let active = model.selected?.id == a.id
                            VStack(alignment: .leading, spacing: 3) {
                                Thumb(url: a.thumbURL ?? a.imageURL, maxPixel: 300)
                                    .frame(width: 112, height: 70)
                                    .clipped()
                                    .grayscale(active ? 0 : 0.35)
                                    .overlay(Rectangle().stroke(Theme.ink, lineWidth: active ? 1.5 : 0))
                                    .overlay(alignment: .topTrailing) {
                                        if model.current?.id == a.id { Circle().fill(Theme.paper).frame(width: 6, height: 6).padding(5) }
                                    }
                                Text(a.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? a.title)
                                    .font(Theme.serif(10.5, italic: true)).lineLimit(1)
                                Text(model.artistName(a.artist ?? "").uppercased()).font(Theme.caps(8)).tracking(0.8).foregroundStyle(Theme.muted).lineLimit(1)
                            }
                            .frame(width: 112)
                            .contentShape(Rectangle())
                            .onTapGesture { withAnimation(.easeOut(duration: 0.2)) { model.selected = a } }
                            .help(a.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? a.title)
                            .id(a.id)
                        }
                    }
                    .padding(.horizontal, 12).padding(.vertical, 12)
                }
                .scrollIndicators(.never)
                .onAppear {
                    if let id = model.selected?.id { proxy.scrollTo(id, anchor: .center) }
                }
                .onChange(of: model.selected?.id) { _, id in
                    if let id { withAnimation { proxy.scrollTo(id, anchor: .center) } }
                }
                .onChange(of: model.visible.count) { _, _ in
                    if let id = model.selected?.id { withAnimation { proxy.scrollTo(id, anchor: .center) } }
                }
            }
        }
    }
}

/// A newsprint search box: a ruled line, no bezel.
struct SearchField: View {
    @Binding var text: String
    var body: some View {
        HStack(spacing: 5) {
            Image(systemName: "magnifyingglass").font(.system(size: 10.5)).foregroundStyle(Theme.muted)
            TextField(L.lang == .zh ? "搜画家或作品" : "Painter or title", text: $text)
                .textFieldStyle(.plain).font(Theme.serif(13, italic: true)).frame(width: 118)
            if !text.isEmpty {
                Button { text = "" } label: { Image(systemName: "xmark.circle.fill").font(.system(size: 10)) }
                    .buttonStyle(.plain).foregroundStyle(Theme.muted)
            }
        }
        .padding(.bottom, 2)
        .overlay(alignment: .bottom) { Rectangle().fill(Theme.hairline).frame(height: 1) }
    }
}

// MARK: - Local picture info

/// Artist, title, date, collection and wall text for a picture from a local folder, as the label will show them.
struct NoteEditor: View {
    let art: Artwork
    let save: (LocalNote) -> Void
    @StateObject private var note: Box<LocalNote>
    @Environment(\.dismiss) private var dismiss

    init(art: Artwork, save: @escaping (LocalNote) -> Void) {
        self.art = art; self.save = save
        _note = StateObject(wrappedValue: Box(LocalNotes.note(for: art)))
    }

    var body: some View {
        let zh = L.lang == .zh
        VStack(alignment: .leading, spacing: 14) {
            Text(zh ? "编辑信息" : "Edit info").font(Theme.serif(22, weight: .bold))
            Text(art.imageURL.path.replacingOccurrences(of: NSHomeDirectory(), with: "~"))
                .font(.system(size: 11)).foregroundStyle(Theme.muted).lineLimit(1).truncationMode(.middle)
            HStack(alignment: .top, spacing: 18) {
                Thumb(url: art.thumbURL ?? art.imageURL, maxPixel: 480, contentMode: .fit).frame(width: 150, height: 150)
                VStack(alignment: .leading, spacing: 10) {
                    field(zh ? "作者" : "Artist", $note.value.artist, zh ? "例如：齐白石" : "e.g. Hokusai")
                    field(zh ? "名称" : "Title", $note.value.title, "")
                    field(zh ? "日期" : "Date", $note.value.date, zh ? "例如：1931 或 约 1500" : "e.g. 1931, c. 1500")
                    field(zh ? "出处" : "Collection", $note.value.credit, zh ? "收藏地或来源" : "Museum or source")
                }
            }
            VStack(alignment: .leading, spacing: 5) {
                Text(zh ? "描述" : "Description").font(Theme.serif(12, weight: .semibold))
                TextEditor(text: $note.value.summary)
                    .font(Theme.serif(13)).scrollContentBackground(.hidden)
                    .padding(6).frame(height: 120)
                    .overlay(Rectangle().stroke(Theme.hairline))
            }
            HStack {
                Text(zh ? "只保存在本机，不改动图片文件。" : "Kept on this Mac; the image file is not changed.")
                    .font(Theme.serif(11, italic: true)).foregroundStyle(Theme.muted)
                Spacer()
                Button(zh ? "取消" : "Cancel") { dismiss() }.buttonStyle(QuietButtonStyle()).keyboardShortcut(.cancelAction)
                Button(zh ? "保存" : "Save") { save(note.value); dismiss() }.buttonStyle(InkButtonStyle()).keyboardShortcut(.defaultAction)
                    .fixedSize()
            }
        }
        .padding(26).frame(width: 560)
    }

    func field(_ label: String, _ text: Binding<String>, _ prompt: String) -> some View {
        HStack(alignment: .firstTextBaseline, spacing: 10) {
            Text(label).font(Theme.serif(12, weight: .semibold)).frame(width: 46, alignment: .leading)
            TextField("", text: text, prompt: Text(prompt)).textFieldStyle(.roundedBorder).font(.system(size: 12.5))
        }
    }
}
