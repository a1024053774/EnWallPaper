import AppKit
import ServiceManagement
import SwiftUI
import WallCore

/// Tiny UserDefaults helpers for RawRepresentable settings.
enum Pref {
    static func get<T: RawRepresentable>(_ k: String, _ d: T) -> T {
        guard let raw = UserDefaults.standard.object(forKey: k) as? T.RawValue else { return d }
        return T(rawValue: raw) ?? d
    }
    static func set<T: RawRepresentable>(_ k: String, _ v: T) { UserDefaults.standard.set(v.rawValue, forKey: k) }
    static func get(_ k: String, _ d: String) -> String { UserDefaults.standard.string(forKey: k) ?? d }
    static func set(_ k: String, _ v: String) { UserDefaults.standard.set(v, forKey: k) }
    static func getList(_ k: String, _ d: [String]) -> [String] { UserDefaults.standard.stringArray(forKey: k) ?? d }
}

struct HistoryEntry: Codable, Identifiable, Hashable, Sendable {
    var id: String { "\(art.id)@\(appliedAt.timeIntervalSince1970)" }
    var art: Artwork
    var appliedAt: Date
}

enum ToneMode: String, CaseIterable, Identifiable {
    case system, light, dark
    var id: String { rawValue }
}

enum Interval: Int, CaseIterable, Identifiable {
    case off = 0, m15 = 15, h1 = 60, h3 = 180, h6 = 360, daily = 1440
    var id: Int { rawValue }
    var key: String { ["off", "every15m", "every1h", "every3h", "every6h", "daily"][Self.allCases.firstIndex(of: self)!] }
}

enum GalleryCollection: Sendable {
    case album(SwiftAlbum)
    case section(LocalSection)

    var swiftAlbum: SwiftAlbum? { if case let .album(a) = self { return a }; return nil }
    var id: String { switch self { case .album(let a): a.id; case .section(let s): s.id } }
    var title: String { switch self { case .album(let a): a.title; case .section(let s): s.title } }

    static func find(_ id: String?) -> Self? {
        guard let id else { return nil }
        if id.hasPrefix("section:") { return LocalSection.catalog.sections.first { $0.id == id }.map(Self.section) }
        return SwiftAlbum.all.first { $0.id == id }.map(Self.album)
    }

    static func containing(_ art: Artwork) -> Self? {
        LocalSection.section(of: art).map(Self.section) ?? SwiftAlbum.album(of: art).map(Self.album)
    }

    func artworks(folder: URL?) -> [Artwork] {
        switch self { case .album(let a): a.artworks(folder: folder); case .section(let s): s.artworks() }
    }
}

@MainActor
final class AppModel: ObservableObject {
    // Settings (persisted in UserDefaults)
    @Published var source: SourceID = Pref.get("source", .masterpieces) {
        didSet {
            Pref.set("source", source)
            album = nil
            Task { await reload() }
        }
    }
    @Published private(set) var album = GalleryCollection.find(UserDefaults.standard.string(forKey: "galleryAlbum")) {
        didSet { UserDefaults.standard.set(album?.id, forKey: "galleryAlbum") }
    }
    var sectionTitle: String { album.map { $0.swiftAlbum == nil ? $0.title : L.t("swiftGallery") } ?? L.source(source) }
    var albumFolder: String? {
        album.flatMap { UserDefaults.standard.string(forKey: "albumFolder." + $0.id) }
    }

    func selectAlbum(_ next: GalleryCollection, folder: String? = nil) {
        if let folder { UserDefaults.standard.set(folder, forKey: "albumFolder." + next.id) }
        album = next
        userQIDs = []
        showMap = false
        clearFilters()
        selected = nil
        items = []
        Task { await reload() }
    }

    /// History and the current wallpaper can refer to a different album than the open strip.
    func browse(_ art: Artwork) {
        if let target = GalleryCollection.containing(art) {
            if album?.id != target.id { selectAlbum(target) }
            else { clearFilters() }
        } else if album != nil {
            source = art.source
            clearFilters()
            items = [art]
        }
        selected = art
    }

    func removeAlbumFolder(_ current: GalleryCollection) {
        UserDefaults.standard.removeObject(forKey: "albumFolder." + current.id)
        selectAlbum(current)
    }
    @Published var bingMarket: String = Pref.get("bingMarket", "zh-CN") {
        didSet {
            Pref.set("bingMarket", bingMarket)
            // Markets were archived from different months; drop a month this market doesn't have.
            if let m = bingMonth, !(BingMarket.all.first { $0.id == bingMarket }?.archiveMonths.contains(m) ?? false) { bingMonth = nil; return }
            if source == .bing { Task { await reload() } }
        }
    }
    /// A past month of Bing ("2026-11"); nil is Bing's own last 8 days. Not saved: each launch starts from today.
    @Published var bingMonth: String? = nil { didSet { if source == .bing { Task { await reload() } } } }
    @Published var fit: FitMode = Pref.get("fit", .fill) { didSet { Pref.set("fit", fit); redraw() } }
    /// Light or dark walls: with the Mac's appearance, or always one of them.
    @Published var toneMode: ToneMode = Pref.get("toneMode", .system) { didSet { Pref.set("toneMode", toneMode); toneChanged() } }
    /// The wall used for each tone; nil hangs each work on the wall the Curator recommends for it.
    @Published var lightWall: GalleryStyle? = AppModel.wallPref("lightWall", .light) { didSet { AppModel.setWallPref("lightWall", lightWall); wallChanged(.light) } }
    @Published var darkWall: GalleryStyle? = AppModel.wallPref("darkWall", .dark) { didSet { AppModel.setWallPref("darkWall", darkWall); wallChanged(.dark) } }
    /// Size of the work on the wall, relative to how its style hangs it.
    @Published var artScale: Double = UserDefaults.standard.object(forKey: "artScale") as? Double ?? 1 { didSet { UserDefaults.standard.set(artScale, forKey: "artScale"); redraw() } }
    /// Whether the Mac is in dark mode right now (kept current by an observer on the app's appearance).
    @Published private(set) var systemDark = AppModel.isSystemDark()
    @Published var finish: WallFinish = Pref.get("wallFinish", .recommended) {
        didSet { Pref.set("wallFinish", finish); redraw() }
    }
    @Published var lighting: Lighting = Pref.get("lighting", .auto) { didSet { Pref.set("lighting", lighting); redraw() } }
    /// Browse as a newspaper page (one work at a time) or walk the exhibition rooms.
    @Published var exhibition: Bool = UserDefaults.standard.bool(forKey: "exhibition") { didSet { UserDefaults.standard.set(exhibition, forKey: "exhibition") } }
    /// The country map instead of the page or the rooms (for lists whose painters have countries).
    @Published var showMap = false
    @Published var labelPosition: CaptionPosition = Pref.get("labelPosition", .bottomRight) { didSet { Pref.set("labelPosition", labelPosition); redraw() } }
    @Published var labelLanguage: CaptionLanguage = Pref.get("labelLanguage", .zhHans) { didSet { Pref.set("labelLanguage", labelLanguage); redraw() } }
    @Published var uiLanguage: UILanguage = Pref.get("uiLanguage", .zh) { didSet { Pref.set("uiLanguage", uiLanguage); L.lang = uiLanguage; roomsCache = nil } }
    @Published var interval: Interval = Pref.get("interval", .off) { didSet { Pref.set("interval", interval); lastChange = Date().timeIntervalSince1970 } }
    /// The screens "set as wallpaper", automatic changes and display settings act on: one screen's id, or nil for all.
    @Published var targetDisplay: String? = UserDefaults.standard.string(forKey: "targetDisplay") {
        didSet {
            UserDefaults.standard.set(targetDisplay, forKey: "targetDisplay")
            if let d = displays.first(where: { $0.id == targetDisplay }) { UserDefaults.standard.set(d.name, forKey: "targetDisplayName") }
            current = targetDisplay.map { hung[$0] } ?? history.first?.art
        }
    }
    @Published private(set) var displays = Display.connected
    @Published var saveFolder: String = Pref.get("saveFolder", FileManager.default.urls(for: .picturesDirectory, in: .userDomainMask)[0]
        .appendingPathComponent("EnWallPaper").path) { didSet { Pref.set("saveFolder", saveFolder) } }
    @Published var localFolders: [String] = Pref.getList("localFolders", ["/System/Library/Desktop Pictures"]) {
        didSet { UserDefaults.standard.set(localFolders, forKey: "localFolders"); if source == .local { Task { await reload() } } }
    }
    var lastChange: Double {
        get { UserDefaults.standard.double(forKey: "lastChange") }
        set { UserDefaults.standard.set(newValue, forKey: "lastChange") }
    }

    // Browse state
    @Published var items: [Artwork] = [] { didSet { indexItems(); refilter() } }
    @Published var selected: Artwork?
    @Published var loading = false
    @Published var error: String?
    @Published var genreFilter: String? { didSet { refilter() } }
    @Published var movementFilter: String? { didSet { refilter() } }
    @Published var eraFilter: Int? { didSet { refilter() } }         // century bucket, e.g. 1800 = 19th century
    @Published var artistFilter: String? { didSet { refilter() } }
    /// ISO country code; a painter filed under two countries shows under both.
    @Published var countryFilter: String? {
        didSet {
            if let c = countryFilter, let a = artistFilter, !items.contains(where: { $0.artist == a && $0.countries.contains(c) }) { artistFilter = nil }   // painter of another country
            refilter()
        }
    }
    @Published var query = "" { didSet { refilter() } }              // search over title and painter, both languages
    /// Only works added through the user's own catalogues (wallart).
    @Published var userOnly = false { didSet { refilter() } }
    /// QIDs of user-added works, refreshed whenever the list reloads.
    private(set) var userQIDs: Set<String> = []

    /// The browse list after filters and search. Stored, not computed: views read it many times per frame and the
    /// catalogue has thousands of works.
    @Published private(set) var visible: [Artwork] = []
    /// Painter → the name Chinese readers know, from the list's own data.
    private(set) var artistZh: [String: String] = [:]
    private var roomsCache: [Room]?
    private var searchIndex: [String: String] = [:]
    private var searchIndexTask: Task<Void, Never>?
    private var searchIndexGeneration = 0
    private var thumbnailPrefetch: Task<Void, Never>?
    private var stateWriteChain: Task<Void, Never>?
    private var appearanceWatch: NSKeyValueObservation?
    private var picks: [String: GalleryStyle] = [:]     // curator's wall per work id; decisions themselves are cached in Curator

    // Wallpaper state
    /// The work on the target screen; with all screens as the target, the one set last.
    @Published var current: Artwork?
    /// The work on each screen, by display id, so a display setting redraws every screen with its own picture.
    @Published private(set) var hung: [String: Artwork] = [:]
    @Published var history: [HistoryEntry] = []
    @Published var busy = false
    /// Latest wallpaper request made while another one is in flight. Coalescing to the newest request gives rapid
    /// next/next input a grace path instead of dropping every click after the first, while keeping hangs serialized.
    private var pendingApply: Artwork?
    /// Target of the wallpaper operation currently in flight. Keeping it separate from `selected` lets rapid next/next
    /// input advance from the operation already underway without treating mere browsing selection as an apply request.
    private var applyingArt: Artwork?
    @Published var toast: String?
    @Published var positiveToast = false
    @Published private(set) var toastID = 0
    @Published var translationConfig: Translator.Request?
    /// Whether the outstanding translation pass belongs to the wallpaper, and which artwork/generation requested it.
    private var translationRedrawsWallpaper = false
    private var translationWallpaper: (generation: Int, artworkIDs: Set<String>, screens: Set<String>)?
    /// Main window and menu panel can both be visible; only one of their translation tasks may run a pass.
    private var translationPassInFlight = false
    private var translationRequestGeneration = 0
    /// Bumped when a closure-side translation pass finishes, so the browse page recomputes its caption from the cache.
    @Published var translationGen = 0
    @Published var launchAtLogin = SMAppService.mainApp.status == .enabled

    private var timer: Timer?

    private func refilter() {
        let q = query.trimmingCharacters(in: .whitespaces)
        let needle = Self.normalizedForSearch(q)
        visible = items.filter {
            (genreFilter == nil || $0.genre == genreFilter) && (movementFilter == nil || $0.movement == movementFilter)
                && (eraFilter == nil || $0.year.map(Era.bucket) == eraFilter) && (artistFilter == nil || $0.artist == artistFilter)
                && (countryFilter == nil || $0.countries.contains(countryFilter!))
                && (!userOnly || userQIDs.contains(Self.qid(of: $0)))
                && (q.isEmpty || searchIndex[$0.id].map { $0.contains(needle) } ?? Self.matches($0, q))
        }
        roomsCache = nil
        // Searching "梵高" should open on a Van Gogh, not keep showing a work the filter has hidden.
        if let s = selected, !visible.isEmpty, !visible.contains(where: { $0.id == s.id }) { selected = visible.first }
    }

    nonisolated static func normalizedForSearch(_ s: String) -> String {
        s.folding(options: [.caseInsensitive, .diacriticInsensitive], locale: nil).lowercased()
    }

    /// Case- and accent-insensitive, so "durer" finds Dürer and "梵高" finds Van Gogh. Kept for small one-off checks;
    /// the browse filter uses the per-list index below instead of repeating Unicode comparisons for every keystroke.
    static func matches(_ a: Artwork, _ q: String) -> Bool {
        let needle = normalizedForSearch(q)
        return [a.title, a.titleZh, a.artist, a.artistZh ?? PainterNames.zh(a.artist)].contains { $0.map { normalizedForSearch($0).contains(needle) } == true }
    }

    /// The Wikidata QID inside a masterpieces artwork id ("wd:Q829270"); commons-file entries keep their "File:" id.
    static func qid(of a: Artwork) -> String { a.id.hasPrefix("wd:") ? String(a.id.dropFirst(3)) : a.id }

    private func indexItems() {
        var zh: [String: String] = [:]
        for a in items { if let n = a.artist, let z = a.artistZh, zh[n] == nil { zh[n] = z } }
        artistZh = zh
        buildSearchIndexInBackground(items)
        prefetchLeadingThumbnails()
        // Only where most of the list has a known painter (the masterpiece catalogue); in a museum's list a country
        // filter would quietly hide every work by a painter not in the table.
        let placed = items.filter { !$0.countries.isEmpty }
        countries = placed.count * 10 < items.count * 8 ? [] : Dictionary(grouping: placed.flatMap(\.countries), by: { $0 })
            .compactMap { k, v in Countries.country(k).map { ($0, v.count) } }
            .sorted { $0.1 > $1.1 }
        if countries.isEmpty { showMap = false; countryFilter = nil }
    }

    nonisolated static func makeSearchIndex(_ items: [Artwork]) -> [String: String] {
        var search: [String: String] = [:]
        search.reserveCapacity(items.count)
        for a in items {
            search[a.id] = [a.title, a.titleZh, a.artist, a.artistZh ?? PainterNames.zh(a.artist)]
                .compactMap { $0 }.map { normalizedForSearch($0) }.joined(separator: "\n")
        }
        return search
    }

    /// Unicode normalization is a once-per-list cost, but even ten milliseconds is long enough to drop a frame when
    /// a large catalogue arrives. Build it in the background; searches made in the meantime use the exact slow path.
    private func buildSearchIndexInBackground(_ snapshot: [Artwork]) {
        searchIndexTask?.cancel()
        searchIndexGeneration += 1
        let generation = searchIndexGeneration
        searchIndex = [:]
        struct WeakModel: @unchecked Sendable { weak var value: AppModel? }
        let weak = WeakModel(value: self)
        searchIndexTask = Task.detached(priority: .userInitiated) {
            let index = Self.makeSearchIndex(snapshot)
            await MainActor.run {
                guard let self = weak.value, self.searchIndexGeneration == generation else { return }
                self.searchIndex = index
                self.refilter()
            }
        }
    }

    /// Warm the first screenful of thumbnails one request at a time. Visible views still win because their own
    /// image task shares the same underlying download; a 429 stops this speculative work rather than competing with it.
    private func prefetchLeadingThumbnails() {
        thumbnailPrefetch?.cancel()
        let urls = items.prefix(8).compactMap(\.thumbURL)   // never pull full-size originals speculatively
        thumbnailPrefetch = Task.detached(priority: .utility) {
            for url in urls {
                guard !Task.isCancelled else { return }
                let result = await ThumbLoader.prefetch(url)
                if case .rateLimited = result { return }
                if case .saved = result { try? await Task.sleep(for: .milliseconds(150)) }
            }
        }
    }

    /// A painter as shown in menus: "梵高" in Chinese, the original name otherwise.
    func artistName(_ name: String) -> String { L.lang == .zh ? artistZh[name] ?? name : name }

    /// The wall a work hangs on in the exhibition rooms: the wall chosen for the current tone, or the curator's pick.
    func curatorStyle(_ art: Artwork) -> GalleryStyle {
        if let fixed = wall(for: tone) { return fixed }
        if let s = picks[art.id] { return s }
        let s = Curator.recommend(art, tone: tone).style
        picks[art.id] = s
        return s
    }

    /// Rooms of the exhibition, rebuilt only when the list, filters or interface language change.
    var rooms: [Room] {
        if let r = roomsCache { return r }
        let r = buildRooms()
        roomsCache = r
        return r
    }

    func clearFilters() { genreFilter = nil; movementFilter = nil; eraFilter = nil; artistFilter = nil; countryFilter = nil; userOnly = false; query = "" }

    /// Countries of the painters in the list, with how many works each has, most first (computed when the list loads).
    private(set) var countries: [(Countries.Country, Int)] = []

    /// Painters of one country in the list, most works first.
    func painters(of country: String) -> [(String, Int)] {
        Dictionary(grouping: items.filter { $0.countries.contains(country) }.compactMap(\.artist), by: { $0 })
            .map { ($0.key, $0.value.count) }.sorted { $0.1 > $1.1 }
    }

    /// Centuries present in the list (ignoring other filters but artist), oldest first.
    var eras: [(Int, Int)] {
        Dictionary(grouping: items.filter { artistFilter == nil || $0.artist == artistFilter }.compactMap { $0.year.map(Era.bucket) }, by: { $0 })
            .map { ($0.key, $0.value.count) }.sorted { $0.0 < $1.0 }
    }

    /// Painters in the list within the chosen century and country, sorted by name.
    var artists: [(String, Int)] {
        Dictionary(grouping: items.filter {
            (eraFilter == nil || $0.year.map(Era.bucket) == eraFilter) && (countryFilter == nil || $0.countries.contains(countryFilter!))
        }.compactMap(\.artist), by: { $0 })
            .map { ($0.key, $0.value.count) }
            .sorted { artistName($0.0).compare(artistName($1.0), locale: Locale(identifier: L.lang == .zh ? "zh-Hans" : "en")) == .orderedAscending }
    }

    var nextChangeDate: Date? {
        interval == .off ? nil : Date(timeIntervalSince1970: lastChange + Double(interval.rawValue) * 60)
    }

    init() {
        L.lang = uiLanguage
        loadHistory()
        loadHung()
        current = targetDisplay.map { hung[$0] } ?? history.first?.art
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { [weak self] _ in
            Task { @MainActor in self?.displays = Display.connected }
        }
        Task { await reload() }
        OfflinePack.shared.resumeIfWanted()
        UpdateManager.shared.start()
        // The app follows the Mac's appearance, so its effective appearance changes when the system switches.
        appearanceWatch = NSApplication.shared.observe(\.effectiveAppearance) { [weak self] _, _ in
            Task { @MainActor in self?.appearanceChanged() }
        }
        timer = Timer.scheduledTimer(withTimeInterval: 30, repeats: true) { [weak self] _ in
            Task { @MainActor in await self?.tick() }
        }
        watchUserCatalogs()
    }

    // MARK: user catalogues (wallart)

    private var catalogPoll: Timer?
    private var catalogSnapshot = ""
    private var catalogReload: Task<Void, Never>?

    private static func snapshotUserCatalogs() -> String {
        guard let urls = try? FileManager.default.contentsOfDirectory(
            at: UserCatalog.directory, includingPropertiesForKeys: [.contentModificationDateKey, .fileSizeKey]) else { return "<missing>" }
        return urls.filter { $0.pathExtension == "json" }.map { url in
            let values = try? url.resourceValues(forKeys: [.contentModificationDateKey, .fileSizeKey])
            return "\(url.lastPathComponent):\(values?.fileSize ?? -1):\(values?.contentModificationDate?.timeIntervalSince1970 ?? -1)"
        }.sorted().joined(separator: "|")
    }

    /// The app's list picks up `wallart add/remove` within a couple of seconds, without a restart. A one-second
    /// snapshot poll is intentionally simple: unlike a descriptor held on the directory, it still notices deletion,
    /// recreation and in-place rewrites of that directory.
    private func watchUserCatalogs() {
        try? FileManager.default.createDirectory(at: UserCatalog.directory, withIntermediateDirectories: true)
        catalogSnapshot = Self.snapshotUserCatalogs()
        catalogPoll?.invalidate()
        catalogPoll = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { [weak self] _ in
            Task { @MainActor in
                guard let self else { return }
                let now = Self.snapshotUserCatalogs()
                if now != self.catalogSnapshot {
                    self.catalogSnapshot = now
                    self.userCatalogsChanged()
                }
            }
        }
    }

    private func userCatalogsChanged() {
        catalogReload?.cancel()
        catalogReload = Task { [weak self] in
            try? await Task.sleep(nanoseconds: 1_500_000_000)   // several events per write; debounce
            guard !Task.isCancelled, let self, self.album == nil, self.source == .masterpieces else { return }
            await self.reload()
        }
    }

    /// Remove a user-added work from the catalogue files; the watcher (and this reload) make it disappear.
    func removeUserWork(_ art: Artwork) async {
        do { _ = try UserCatalog.remove([Self.qid(of: art)]) }
        catch let err { error = err.localizedDescription }
        await reload()
    }

    // MARK: loading

    private func currentOptions() -> SourceOptions {
        var opts = SourceOptions()
        opts.bingMarket = bingMarket
        opts.bingMonth = bingMonth
        opts.localFolders = localFolders.map { URL(fileURLWithPath: $0) }
        return opts
    }

    func reload() async {
        loading = true; error = nil
        if let album {
            let path = albumFolder
            let list = await Task.detached {
                album.artworks(folder: path.map { URL(fileURLWithPath: $0) })
            }.value
            guard self.album?.id == album.id, albumFolder == path else { return }
            userQIDs = []
            items = list
            selected = list.first { $0.id == selected?.id } ?? list.first
            loading = false
            return
        }
        let opts = currentOptions()
        let requested = source
        let key = ListCache.key(requested, opts)
        // Cached catalogues can be several MB; decode them off the UI actor too. Awaiting the task suspends rather
        // than blocking, so the interface stays responsive while still showing the cache long before the network answers.
        let cached = await Task.detached(priority: .userInitiated) { ListCache.load(key) }.value
        guard album == nil, requested == source, key == ListCache.key(source, currentOptions()) else { return }   // switched meanwhile
        if items.first?.source != requested || items.first.map({ GalleryCollection.containing($0) != nil }) == true {
            // Another source: drop the old list and its filters, and show what we fetched last time while the network catches up.
            clearFilters()
            items = cached ?? []
            selected = items.first
        } else if let cached, items.first.map({ a in !cached.contains { $0.id == a.id } }) ?? true {
            items = cached      // same source, other region or month
            selected = items.first
        }
        do {
            // Catalogue decoding/filtering can take tens of milliseconds even before the network; keep it off the UI actor.
            let merged = try await Task.detached(priority: .userInitiated) {
                let merged = try await SourceCatalog.loadWithUserQIDs(requested, options: opts)
                ListCache.save(merged.0, key)
                return merged
            }.value
            let list = merged.0
            guard album == nil, requested == source, key == ListCache.key(source, currentOptions()) else { return }   // switched meanwhile
            userQIDs = requested == .masterpieces ? merged.1 : []
            if list != items { items = list } else { refilter() }   // identical cache + network data still needs the refreshed user-QID filter
            if let sel = selected, let fresh = list.first(where: { $0.id == sel.id }) { selected = fresh }
            if let cur = current, let fresh = list.first(where: { $0.id == cur.id }) { current = fresh }
            if selected.map({ s in !list.contains { $0.id == s.id } }) ?? true { selected = list.first }
            if requested == .natgeo { growNatGeoArchive() }
        } catch {
            guard album == nil, requested == source else { return }
            if items.isEmpty { self.error = error.localizedDescription }   // with a cached list, keep showing it
        }
        loading = false
    }

    private var archiveTask: Task<Void, Never>?

    /// While National Geographic is open, keep collecting past photos (a page a second) and show them as they come.
    func growNatGeoArchive() {
        guard archiveTask == nil else { return }
        archiveTask = Task { [weak self] in
            let added = await NatGeoArchive.shared.grow(pages: 40)
            self?.archiveTask = nil
            if added > 0, self?.album == nil, self?.source == .natgeo { await self?.reload() }   // reload starts the next round
        }
    }

    var genres: [(String, Int)] {
        Dictionary(grouping: items.compactMap(\.genre), by: { $0 }).map { ($0.key, $0.value.count) }.sorted { $0.1 > $1.1 }
    }

    var movements: [(String, Int)] {
        Dictionary(grouping: items.filter { genreFilter == nil || $0.genre == genreFilter }.compactMap(\.movement), by: { $0 })
            .map { ($0.key, $0.value.count) }.sorted { $0.1 > $1.1 }
    }

    // MARK: wallpaper actions

    /// Connected screens the next wallpaper goes to; empty while the chosen screen is unplugged.
    var targets: Set<String> { Set(displays.map(\.id).filter { targetDisplay == nil || $0 == targetDisplay }) }

    /// "All screens", a screen's name, or the remembered name of one that is not connected.
    func displayName(_ id: String?) -> String {
        guard let id else { return L.t("allDisplays") }
        if let d = displays.first(where: { $0.id == id }) { return d.name }
        return "\(UserDefaults.standard.string(forKey: "targetDisplayName") ?? "?") (\(L.t("notConnected")))"
    }

    func isOnWall(_ art: Artwork) -> Bool { displays.contains { hung[$0.id]?.id == art.id } }

    /// Languages the current system path can actually render. On macOS 14 only original text and the catalogue's
    /// bundled Chinese titles exist; the stored preference is left intact so removing the forced test mode restores it.
    var effectiveLabelLanguage: CaptionLanguage {
        if Translator.path() == .unsupported, labelLanguage != .original, labelLanguage != .zhHans { return .original }
        return labelLanguage
    }

    func requestTranslation(from source: String, affectsWallpaper: Bool = false, wallpaperArtworkID: String? = nil, wallpaperScreens: Set<String>? = nil) {
        translationRedrawsWallpaper = translationRedrawsWallpaper || affectsWallpaper
        translationRequestGeneration += 1
        if affectsWallpaper {
            var ids = translationWallpaper?.artworkIDs ?? []
            var screens = translationWallpaper?.screens ?? []
            ids.insert(wallpaperArtworkID ?? current?.id ?? "")
            screens.formUnion(wallpaperScreens ?? targets)
            translationWallpaper = (translationRequestGeneration, ids, screens)
        }
        translationConfig = Translator.Request(source: source, target: effectiveLabelLanguage.rawValue,
                                               generation: translationRequestGeneration)
    }

    private func noteTranslation(_ outcome: Translator.Outcome?, affectsWallpaper: Bool, wallpaperArtworkID: String? = nil, wallpaperScreens: Set<String>? = nil) {
        switch outcome {
        case .needsDownload(let src), .needsSession(let src):
            requestTranslation(from: src, affectsWallpaper: affectsWallpaper, wallpaperArtworkID: wallpaperArtworkID, wallpaperScreens: wallpaperScreens)
        case .translated:
            translationGen += 1   // direct macOS 26+ passes fill the cache without a closure; refresh open captions too
        default: break
        }
    }

    /// The two visible UI surfaces both carry `.translationTask`; the first task to reach the model owns the pass.
    func claimTranslationPass(_ request: Translator.Request) -> Bool {
        guard !translationPassInFlight, translationConfig == request else { return false }
        translationPassInFlight = true
        return true
    }

    func abandonTranslationClaim() { translationPassInFlight = false }

    func apply(_ art: Artwork) async {
        // Applying from history need not change the album the user is browsing.
        if GalleryCollection.containing(art)?.id == album?.id { selected = art }
        if busy {
            pendingApply = art      // coyote-time input: accept rapid clicks, but coalesce them to the newest target
            return
        }
        let to = targets
        guard !to.isEmpty else { show(displayName(targetDisplay)); return }
        busy = true
        applyingArt = art
        defer {
            applyingArt = nil
            busy = false
            startPendingApplyIfNeeded()
        }
        do {
            let r = try await hang(art, on: to)
            if targets == to { current = art }
            lastChange = Date().timeIntervalSince1970
            history.removeAll { $0.art.id == art.id }
            history.insert(HistoryEntry(art: art, appliedAt: Date()), at: 0)
            if history.count > 2000 { history.removeLast(history.count - 2000) }   // searchable, so keep plenty
            await saveHistory()
            noteTranslation(r.translationNote, affectsWallpaper: true, wallpaperArtworkID: art.id, wallpaperScreens: to)
            showApplied(to)
        } catch {
            show(error.localizedDescription)
        }
    }

    private func showApplied(_ screens: Set<String>) {
        let names = displays.filter { screens.contains($0.id) }.map(\.name)
        show(names.count < displays.count ? "\(L.t("applied")) · \(names.joined(separator: ", "))" : L.t("applied"), positive: true)
    }

    /// Renders and hangs one work on a set of screens. Redraws share this path but deliberately do not touch
    /// history or the automatic-change clock; `apply` adds those user-action effects itself.
    private func hang(_ art: Artwork, on screens: Set<String>) async throws -> ApplyResult {
        var o = ApplyOptions()
        o.fit = fit; o.position = labelPosition; o.language = effectiveLabelLanguage; o.scale = artScale
        o.customLight = lighting == .auto
        o.finish = finish == .recommended && wall(for: tone) != nil ? .original : finish
        (o.style, o.lighting) = hanging(for: art)
        let r = try await Wallpaper.apply(art, options: o, to: screens)
        for s in screens { hung[s] = art }
        await saveHung()
        return r
    }

    /// Saves what the owner wrote about a local picture, then shows it in the list and, if it is on the wall, on the label.
    func saveNote(_ note: LocalNote, for art: Artwork) async {
        do { try LocalNotes.save(note, for: art) } catch { show(error.localizedDescription); return }
        await reload()
        guard let fresh = items.first(where: { $0.id == art.id }) else { return }
        selected = fresh
        if let i = history.firstIndex(where: { $0.art.id == art.id }) { history[i].art = fresh; await saveHistory() }
        if current?.id == art.id { current = fresh }
        let showing = hung.filter { $0.value.id == art.id }.map(\.key)
        for s in showing { hung[s] = fresh }
        await saveHung()
        await reapply(on: Set(showing).intersection(displays.map(\.id)))
    }

    /// The wall and light a work will hang with under the current settings.
    func hanging(for art: Artwork) -> (GalleryStyle, Lighting) {
        let light = lighting == .auto ? finish.light ?? .auto : lighting
        if let fixed = wall(for: tone) { return (fixed, light) }
        let pick = Curator.recommend(art, tone: tone)
        return (pick.style, light == .auto ? pick.lighting : light)
    }

    // MARK: light and dark walls

    var tone: WallTone {
        switch toneMode {
        case .system: systemDark ? .dark : .light
        case .light: .light
        case .dark: .dark
        }
    }

    func wall(for t: WallTone) -> GalleryStyle? { t == .light ? lightWall : darkWall }
    func setWall(_ s: GalleryStyle?, for t: WallTone) { if t == .light { lightWall = s } else { darkWall = s } }

    static func isSystemDark() -> Bool {
        NSApplication.shared.effectiveAppearance.bestMatch(from: [.darkAqua, .aqua]) == .darkAqua
    }

    /// Called when the Mac switches between light and dark (or the user picks a tone): the walls follow.
    func appearanceChanged() {
        let d = Self.isSystemDark()
        guard d != systemDark else { return }
        systemDark = d
        if toneMode == .system { toneChanged() }
    }

    private func wallChanged(_ t: WallTone) {
        guard t == tone else { return }
        roomsCache = nil
        redraw()
    }

    private func toneChanged() {
        picks = [:]; roomsCache = nil
        objectWillChange.send()
        redraw()
    }

    /// Stored as the style name, or "curated". Older versions kept one wall plus a curated switch; that wall becomes the
    /// choice for its own tone.
    static func wallPref(_ key: String, _ t: WallTone) -> GalleryStyle? {
        let d = UserDefaults.standard
        if let raw = d.string(forKey: key) { return GalleryStyle(rawValue: raw) }
        if d.object(forKey: "curated") as? Bool == false, let old = d.string(forKey: "galleryStyle").flatMap(GalleryStyle.init(rawValue:)),
           old.tone == t { return old }
        return nil
    }
    static func setWallPref(_ key: String, _ s: GalleryStyle?) { UserDefaults.standard.set(s?.rawValue ?? "curated", forKey: key) }

    /// Re-renders the target screens, each with the work it already shows, after a display setting or translation changed.
    /// This is not a new user wallpaper action: it must not rewrite history or postpone the next automatic change.
    func reapply() async { await reapply(on: targets) }

    private func reapply(on screens: Set<String>) async {
        guard !busy else { return }
        // A screen plugged in since the last change has no work of its own yet; as one of "all screens" it gets the current one.
        let works = screens.compactMap { s in (hung[s] ?? (targetDisplay == nil ? current : nil)).map { (s, $0) } }
        guard !works.isEmpty else { return }
        busy = true
        defer {
            busy = false
            startPendingApplyIfNeeded()
        }
        do {
            for (art, group) in Dictionary(grouping: works, by: \.1) {
                let r = try await hang(art, on: Set(group.map(\.0)))
                noteTranslation(r.translationNote, affectsWallpaper: true, wallpaperArtworkID: art.id, wallpaperScreens: Set(group.map(\.0)))
            }
            showApplied(screens)
        } catch {
            show(error.localizedDescription)
        }
    }

    private func startPendingApplyIfNeeded() {
        guard let next = pendingApply else { return }
        pendingApply = nil
        // A double click on the same card is input noise, not a request to render the identical wallpaper twice. If the
        // first operation failed before updating the screens, this condition is false and the queued click still retries.
        let to = targets
        if !to.isEmpty, to.allSatisfy({ hung[$0]?.id == next.id }) { return }
        Task { await apply(next) }
    }

    /// Display settings change from the settings page and the menu-bar panel alike; either way the desktop shows it at once.
    /// Changes in quick succession are drawn once, and one made while a wallpaper is being set is drawn after it.
    private func redraw() {
        redrawTask?.cancel()
        redrawTask = Task {
            repeat { try? await Task.sleep(for: .milliseconds(300)) } while busy && !Task.isCancelled
            guard !Task.isCancelled else { return }
            redrawTask = nil        // from here on a newer change must not cancel the download under way
            await reapply()
        }
    }
    private var redrawTask: Task<Void, Never>?

    /// ← / → in the browse page: the previous or next work in the list (wrapping), without changing the wallpaper.
    /// A random work from the list, avoiding the last few wallpapers.
    func shuffle() async {
        let recent = Set(history.prefix(10).map(\.art.id))
        let pool = visible.filter { !recent.contains($0.id) }
        if let pick = (pool.isEmpty ? visible : pool).randomElement() { selected = pick; await apply(pick) }
    }

    /// The works after the one on the wall, for the menu-bar panel's "up next".
    func upNext(_ n: Int) -> [Artwork] {
        let list = visible
        guard list.count > 1 else { return [] }
        let base = current.flatMap { c in list.firstIndex { $0.id == c.id } } ?? -1
        return (1...min(n, list.count - 1)).map { list[(base + $0) % list.count] }
    }

    /// Steps the selection through the works in the order they are shown: room by room in the exhibition (sorted by
    /// era or subject), list order on the newspaper page.
    func moveSelection(_ delta: Int) {
        let list = exhibition ? rooms.flatMap(\.works) : visible
        guard !list.isEmpty else { return }
        let base = selected.flatMap { s in list.firstIndex { $0.id == s.id } } ?? (delta > 0 ? -1 : 0)
        selected = list[(base + delta + list.count) % list.count]
    }

    func step(_ delta: Int) async {
        let list = visible
        guard !list.isEmpty else { return }
        // While a change is in flight or queued, the next click starts from that newer position rather than the older
        // wallpaper, so next-next really means two steps even though the wallpaper operations remain serialized.
        let anchor = pendingApply ?? applyingArt ?? current
        let base = anchor.flatMap { c in list.firstIndex { $0.id == c.id } } ?? (delta > 0 ? -1 : 0)
        let i = (base + delta + list.count) % list.count
        selected = list[i]
        await apply(list[i])
    }

    func removeHistory(_ entry: HistoryEntry) async {
        history.removeAll { $0.id == entry.id }
        await saveHistory()
    }

    func save(_ art: Artwork) async {
        do {
            let url = try await Wallpaper.save(art, to: URL(fileURLWithPath: saveFolder))
            show("\(L.t("saved")) \(url.deletingLastPathComponent().lastPathComponent)/\(url.lastPathComponent)")
        } catch {
            show(error.localizedDescription)
        }
    }

    private func retriggerTranslation(_ request: Translator.Request) {
        translationConfig = nil
        Task { @MainActor [weak self] in
            guard let self, self.translationConfig == nil else { return }
            self.translationConfig = request
        }
    }

    /// The `.translationTask` closure finished. Only the generation that is still current may refresh captions or
    /// redraw the wallpaper; a stale pass cannot repaint a label language the user has already left. Cancellation is
    /// not completion: stashed strings remain pending, no redraw happens, and the request is re-armed for a visible view.
    func translationReady(request: Translator.Request, result: Translator.DrainResult) async {
        translationPassInFlight = false
        guard translationConfig == request else { return }
        if result.cancelled {
            retriggerTranslation(request)
            return
        }
        translationConfig = nil
        if result.prepared { translationGen += 1 }
        let onWallIDs = Set(hung.values.map(\.id)).union(current.map { [$0.id] } ?? [])
        let redraw = result.translatedAll && translationRedrawsWallpaper
            && translationWallpaper?.generation == request.generation
            && !(translationWallpaper?.artworkIDs.isDisjoint(with: onWallIDs) ?? true)
        let affectedScreens = (translationWallpaper?.screens ?? []).intersection(displays.map(\.id))
        translationRedrawsWallpaper = false
        translationWallpaper = nil
        if redraw { await reapply(on: affectedScreens.isEmpty ? targets : affectedScreens) }
    }

    private func tick() async {
        guard let next = nextChangeDate, Date() >= next, !busy, !targets.isEmpty else { return }
        if album == nil && source.isDaily && interval == .daily {
            await reload()           // pick up the new picture of the day
            if let today = visible.first { selected = today; await apply(today) }
        } else {
            await shuffle()
        }
    }

    func setLaunchAtLogin(_ on: Bool) {
        do {
            if on { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
        } catch { show(error.localizedDescription) }
        launchAtLogin = SMAppService.mainApp.status == .enabled
    }

    func show(_ message: String, positive: Bool = false) {
        toastID += 1
        let id = toastID
        positiveToast = positive
        toast = message
        Task { try? await Task.sleep(for: .seconds(3)); if toastID == id { toast = nil; positiveToast = false } }
    }

    // MARK: history persistence

    private var historyFile: URL {
        let d = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0].appendingPathComponent("EnWallPaper")
        try? FileManager.default.createDirectory(at: d, withIntermediateDirectories: true)
        return d.appendingPathComponent("history.json")
    }

    private func loadHistory() {
        guard let data = try? Data(contentsOf: historyFile) else { return }
        // Entry by entry: one that no longer decodes (say, from a source this build does not have) is skipped instead of
        // emptying the whole history, which the next save would then write over the file.
        history = ((try? JSONDecoder().decode([Lenient<HistoryEntry>].self, from: data)) ?? []).compactMap(\.value)
    }

    private var hungFile: URL { historyFile.deletingLastPathComponent().appendingPathComponent("on-the-wall.json") }

    private func loadHung() {
        if let data = try? Data(contentsOf: hungFile) {
            hung = ((try? JSONDecoder().decode([String: Lenient<Artwork>].self, from: data)) ?? [:]).compactMapValues(\.value)
        } else if let last = history.first?.art {
            for d in displays { hung[d.id] = last }     // before screens could be chosen, every one got the same work
        }
    }

    private func saveHung() async {
        let snapshot = hung, file = hungFile, previous = stateWriteChain
        let task = Task.detached(priority: .utility) {
            await previous?.value   // serial chain: an older save can never overwrite a newer one
            if let data = try? JSONEncoder().encode(snapshot) { try? data.write(to: file, options: .atomic) }
        }
        stateWriteChain = task
        await task.value          // do not report or quit after a change while its state write is still in flight
    }

    private func saveHistory() async {
        let snapshot = history, file = historyFile, previous = stateWriteChain
        let task = Task.detached(priority: .utility) {
            await previous?.value
            if let data = try? JSONEncoder().encode(snapshot) { try? data.write(to: file, options: .atomic) }
        }
        stateWriteChain = task
        await task.value
    }
}

/// Decodes a value or nil, so one bad element does not fail the array around it.
struct Lenient<T: Decodable>: Decodable {
    let value: T?
    init(from decoder: Decoder) throws { value = try? T(from: decoder) }
}
