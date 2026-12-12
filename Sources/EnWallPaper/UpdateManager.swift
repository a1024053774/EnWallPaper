import AppKit
import Foundation
import WallCore

/// Checks GitHub Releases and, when the user allows it, downloads and installs a validated update. Checking and
/// installing are separate switches: automatic checking never installs anything unless automatic installation is on.
@MainActor
final class UpdateManager: ObservableObject {
    static let shared = UpdateManager()

    enum Phase: Equatable {
        case idle
        case checking
        case upToDate
        case noRelease
        case available(AppUpdate)
        case downloading(AppUpdate)
        case installing(AppUpdate)
        case failed(String)
    }

    @Published private(set) var phase: Phase = .idle
    @Published var automaticallyChecks: Bool {
        didSet { UserDefaults.standard.set(automaticallyChecks, forKey: "updateAutomaticallyChecks"); start() }
    }
    @Published var automaticallyInstalls: Bool {
        didSet {
            UserDefaults.standard.set(automaticallyInstalls, forKey: "updateAutomaticallyInstalls")
            if automaticallyInstalls, !automaticallyChecks { automaticallyChecks = true }
            start()
            if automaticallyInstalls, case .available(let update) = phase {
                Task { await install(update) }
            }
        }
    }

    private var timer: Timer?
    private var delayedCheck: Task<Void, Never>?
    private static let checkInterval: TimeInterval = 24 * 3600
    private static let timerInterval: TimeInterval = 6 * 3600

    // A public ZIP cannot replace sources compiled only on this Mac.
    #if LOCAL_SOURCES
    let acceptsPublicUpdates = false
    #else
    let acceptsPublicUpdates = true
    #endif

    private init() {
        automaticallyChecks = UserDefaults.standard.object(forKey: "updateAutomaticallyChecks") as? Bool ?? true
        automaticallyInstalls = acceptsPublicUpdates && UserDefaults.standard.bool(forKey: "updateAutomaticallyInstalls")
    }

    var currentVersion: String {
        Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0.2.1"
    }
    var bundleID: String { Bundle.main.bundleIdentifier ?? "local.enwallpaper" }

    var lastCheck: Date? {
        get { UserDefaults.standard.object(forKey: "updateLastCheck") as? Date }
        set { UserDefaults.standard.set(newValue, forKey: "updateLastCheck") }
    }

    func start() {
        timer?.invalidate(); timer = nil
        delayedCheck?.cancel(); delayedCheck = nil
        guard automaticallyChecks else { return }
        timer = Timer.scheduledTimer(withTimeInterval: Self.timerInterval, repeats: true) { [weak self] _ in
            Task { @MainActor in self?.checkIfDue() }
        }
        // Give the app time to finish launching before using the network; CI's launch smoke has already exited by then.
        delayedCheck = Task { [weak self] in
            try? await Task.sleep(for: .seconds(20))
            guard !Task.isCancelled else { return }
            self?.checkIfDue()
        }
    }

    private func checkIfDue() {
        guard automaticallyChecks, !busy else { return }
        if let last = lastCheck, Date().timeIntervalSince(last) < Self.checkInterval { return }
        Task { await check(manual: false) }
    }

    private var busy: Bool {
        switch phase {
        case .checking, .downloading, .installing: true
        default: false
        }
    }

    func check(manual: Bool) async {
        guard !busy else { return }
        phase = .checking
        lastCheck = Date()      // even a failed attempt must not retry every timer tick on a broken network
        do {
            guard let update = try await UpdateCatalog.fetchLatest() else {
                phase = .noRelease
                return
            }
            guard UpdateCatalog.compareVersions(update.version, currentVersion) == .orderedDescending else {
                phase = .upToDate
                return
            }
            phase = .available(update)
            if automaticallyInstalls, !manual { await install(update) }
        } catch {
            phase = .failed(error.localizedDescription)
        }
    }

    /// Downloads, validates and stages an update, then hands the actual swap to a helper that waits for this app to
    /// quit. Validation is deliberately conservative because release builds are ad-hoc signed rather than notarized.
    func install(_ update: AppUpdate) async {
        guard acceptsPublicUpdates, !busy else { return }
        guard let asset = update.assetURL else {
            NSWorkspace.shared.open(update.pageURL)
            return
        }
        var unpackRoot: URL?
        defer { if let unpackRoot { try? FileManager.default.removeItem(at: unpackRoot) } }
        do {
            // Fail before spending bandwidth when this running location can never be replaced (notably App Translocation).
            try UpdateInstaller.installableTarget(Bundle.main.bundleURL)
            phase = .downloading(update)
            let (zip, response) = try await HTTP.download(from: asset)
            defer { try? FileManager.default.removeItem(at: zip) }
            guard let http = response as? HTTPURLResponse, (200..<300).contains(http.statusCode) else {
                throw SourceError.badResponse("Update HTTP \((response as? HTTPURLResponse)?.statusCode ?? -1)")
            }
            let expectedVersion = update.version, expectedBundle = bundleID
            let unpackedResult = try await Task.detached(priority: .userInitiated) { () throws -> (app: URL, root: URL) in
                try UpdateInstaller.validateAsset(zip: zip)
                let dir = FileManager.default.temporaryDirectory.appendingPathComponent("EnWallPaper-unpack-\(UUID().uuidString)", isDirectory: true)
                try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
                var validated = false
                defer { if !validated { try? FileManager.default.removeItem(at: dir) } }
                let app = try UpdateInstaller.unpack(zip: zip, into: dir)
                try UpdateInstaller.validate(app: app, expectedVersion: expectedVersion, bundleID: expectedBundle)
                validated = true
                return (app, dir)
            }.value
            let unpacked = unpackedResult.app
            unpackRoot = unpackedResult.root
            phase = .installing(update)
            let target = Bundle.main.bundleURL
            try await Task.detached(priority: .userInitiated) {
                try UpdateInstaller.install(validatedApp: unpacked, target: target)
            }.value
            NSApplication.shared.terminate(nil)
        } catch {
            phase = .failed(error.localizedDescription)
        }
    }
}
