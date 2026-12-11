import Foundation
import WallCore

/// What the app keeps in ~/Library/Caches/EnWallPaper. All of it can be fetched again.
enum CacheKind: String, CaseIterable, Identifiable {
    case thumbs, originals, lists
    var id: String { rawValue }

    var directory: URL {
        FileManager.default.urls(for: .cachesDirectory, in: .userDomainMask)[0].appendingPathComponent("EnWallPaper/\(rawValue)", isDirectory: true)
    }

    /// Bytes on disk, counted off the main thread.
    func size() async -> Int64 {
        let dir = directory
        return await Task.detached(priority: .utility) {
            let files = FileManager.default.enumerator(at: dir, includingPropertiesForKeys: [.fileSizeKey])
            var total: Int64 = 0
            while let f = files?.nextObject() as? URL {
                total += Int64((try? f.resourceValues(forKeys: [.fileSizeKey]).fileSize) ?? 0)
            }
            return total
        }.value
    }

    func clear() {
        let fm = FileManager.default
        for f in (try? fm.contentsOfDirectory(at: directory, includingPropertiesForKeys: nil)) ?? [] { try? fm.removeItem(at: f) }
    }
}

/// Downloads the thumbnails of everything bundled with the app (the masterpiece catalogue and the National Geographic
/// archive), so browsing them needs no network. Slow on purpose: a few requests at a time, and a pause whenever a
/// server asks for one (Wikimedia answers bursts with HTTP 429). Progress is the files on disk, so stopping and
/// starting again simply continues.
@MainActor
final class OfflinePack: ObservableObject {
    static let shared = OfflinePack()

    @Published private(set) var running = false
    @Published private(set) var done = 0          // on disk, including earlier runs
    @Published private(set) var failed = 0
    @Published private(set) var total = 0
    @Published private(set) var pausedUntil: Date?
    @Published private(set) var sizes: [CacheKind: Int64] = [:]

    private var task: Task<Void, Never>?
    private var run = 0          // a stopped run winding down must not touch the state of a newer one
    private var refreshedURLSignature = ""
    /// Recomputed for every refresh/start: wallart additions must join the pack without restarting the app.
    private func catalogURLs() -> [URL] {
        var seen = Set<URL>()
        return OfflineCatalog.artworks().compactMap { $0.thumbURL ?? $0.imageURL }.filter { seen.insert($0).inserted }
    }

    var complete: Bool { total > 0 && done >= total }   // failed items are retryable, not complete

    /// Counts what is already on disk; cheap enough to run when the settings page opens.
    func refresh() async {
        let list = catalogURLs()
        total = list.count
        done = await Task.detached(priority: .utility) {
            list.reduce(0) { n, u in n + (ThumbLoader.diskFile(u).map { FileManager.default.fileExists(atPath: $0.path) } == true ? 1 : 0) }
        }.value
        let signature = list.map(\.absoluteString).joined(separator: "|")
        if !running, !refreshedURLSignature.isEmpty, signature != refreshedURLSignature { failed = 0 }
        refreshedURLSignature = signature
        for k in CacheKind.allCases { sizes[k] = await k.size() }
    }

    /// Whether the user left the download on; it then continues after the app is reopened.
    private var wanted: Bool {
        get { UserDefaults.standard.bool(forKey: "offlinePackWanted") }
        set { UserDefaults.standard.set(newValue, forKey: "offlinePackWanted") }
    }

    func resumeIfWanted() { if wanted { start() } }

    func start() {
        guard !running else { return }
        running = true; failed = 0; wanted = true
        run += 1
        let list = catalogURLs(), me = run
        task = Task { [weak self] in
            let queue = WorkQueue(list)
            await withTaskGroup(of: Void.self) { group in
                for _ in 0..<3 {
                    group.addTask {
                        while !Task.isCancelled, let url = await queue.take() {
                            var result = await ThumbLoader.prefetch(url)
                            while case .rateLimited(let s) = result, !Task.isCancelled {
                                await self?.pause(seconds: s)
                                try? await Task.sleep(for: .seconds(s))
                                result = await ThumbLoader.prefetch(url)
                            }
                            // One bounded retry turns a transient connection drop into progress instead of a
                            // permanently failed item, while a genuinely broken URL still terminates this run.
                            if case .failed = result, !Task.isCancelled {
                                try? await Task.sleep(for: .seconds(1))
                                result = await ThumbLoader.prefetch(url)
                            }
                            await self?.record(result, me)
                            if case .saved = result { try? await Task.sleep(for: .milliseconds(250)) }
                        }
                    }
                }
            }
            await self?.finish(me)
        }
    }

    func stop() {
        wanted = false
        task?.cancel(); task = nil
        running = false; pausedUntil = nil
    }

    private func record(_ r: ThumbLoader.Prefetch, _ me: Int) {
        guard me == run else { return }
        pausedUntil = nil
        switch r {
        case .saved: done += 1
        case .failed: failed += 1
        case .cached, .rateLimited: break
        }
    }

    private func pause(seconds: Int) { pausedUntil = Date().addingTimeInterval(Double(seconds)) }

    private func finish(_ me: Int) async {
        guard me == run, task?.isCancelled == false else { return }
        wanted = false   // ran to the end of the list
        running = false; pausedUntil = nil; task = nil
        await refresh()
    }

    /// Frees a cache. The thumbnails are also the offline pack, so clearing them stops a download in progress.
    func clear(_ kind: CacheKind) async {
        if kind == .thumbs { stop(); await ThumbLoader.shared.clearMemory() }
        kind.clear()
        await refresh()
    }
}

/// Hands out the pack's URLs one at a time to the download workers.
actor WorkQueue {
    private var items: [URL]
    private var next = 0
    init(_ items: [URL]) { self.items = items }
    func take() -> URL? {
        guard next < items.count else { return nil }
        next += 1
        return items[next - 1]
    }
}
