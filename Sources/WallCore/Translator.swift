import Foundation
#if canImport(Translation)
import Translation
#endif

/// On-device translation of wall-label text through Apple's Translation framework.
///
/// The framework is macOS 15+, and how a session is obtained differs by system:
/// - macOS 26+: `TranslationSession(installedSource:target:)` directly inside `translate`.
/// - macOS 15–25: a session exists only inside SwiftUI's `.translationTask` closure. `translate` stashes strings and
///   the closure calls `drain`; the wallpaper is then re-rendered from the filled cache.
/// - macOS 14: no Translation framework. Catalogue Chinese titles still show because they are data, not translations.
///
/// `ENWALLPAPER_TRANSLATION_PATH=macos14` or `=macos15` forces those runtime paths on newer systems for validation.
public actor Translator {
    public static let shared = Translator()

    public enum Outcome: Sendable {
        case translated([String])
        case same                    // source already in the target language
        case needsDownload(String)   // language pack exists but is not installed; carries the source language
        case needsSession(String)    // macOS 15–25: translatable, but a session only exists inside .translationTask
        case unsupported
        case failed(String)
    }

    public enum Path: String, Sendable {
        case unsupported     // macOS 14 behaviour
        case closure         // macOS 15–25 .translationTask closure behaviour
        case direct          // macOS 26+ direct TranslationSession behaviour
    }

    public static let pathEnvironmentKey = "ENWALLPAPER_TRANSLATION_PATH"

    /// The one place that chooses the translation path. Tests and release validation can force macOS 14 or the
    /// macOS 15–25 closure path even on macOS 26; the real system value is used when the variable is absent.
    public static func path(environment: [String: String] = ProcessInfo.processInfo.environment) -> Path {
        switch environment[pathEnvironmentKey]?.lowercased() {
        case "14", "macos14", "unsupported": return .unsupported
        case "15", "macos15", "15-25", "closure": return .closure
        case "26", "macos26", "direct": break
        default: break
        }
        #if canImport(Translation)
        if #available(macOS 26, *) { return .direct }
        if #available(macOS 15, *) { return .closure }
        #endif
        return .unsupported
    }

    /// Ask the UI to run `.translationTask` for this pair and generation. The generation lets the app distinguish a
    /// stale pass (a language switch or close/reopen raced it) from the request that is current now.
    public struct Request: Sendable, Equatable, Hashable {
        public var source: String, target: String   // BCP-47
        public var generation: Int
        public init(source: String, target: String, generation: Int = 0) {
            self.source = source; self.target = target; self.generation = generation
        }
    }

    public struct DrainResult: Sendable {
        public var prepared: Bool
        public var translatedAll: Bool
        public var cancelled: Bool
        public var translated: Int
        public var failed: Int
        public var skipped: Int
    }

    private var cache: [String: String] = [:]
    /// Translation failures are remembered until clear(): a failing string must not be retried in a render loop.
    private var failedKeys: Set<String> = []
    private var stashed: [(text: String, key: String, source: String, target: String)] = []

    private func key(_ text: String, source: String, target: String) -> String { "\(source)>\(target)|\(text)" }

    public func translate(_ texts: [String], from source: String, to target: String) async -> Outcome {
        let src = Locale.Language(identifier: source), dst = Locale.Language(identifier: target)
        if src.languageCode == dst.languageCode && (src.script == dst.script || src.script == nil || dst.script == nil) {
            return .same
        }
        let keyFor = { (t: String) in self.key(t, source: source, target: target) }
        if texts.allSatisfy({ cache[keyFor($0)] != nil }) {
            return .translated(texts.map { cache[keyFor($0)]! })
        }
        if texts.allSatisfy({ cache[keyFor($0)] != nil || failedKeys.contains(keyFor($0)) }) {
            return .failed("translation previously failed")
        }

        switch Self.path() {
        case .unsupported:
            return .unsupported
        case .direct:
            #if canImport(Translation)
            if #available(macOS 26, *) {
                switch await LanguageAvailability().status(from: src, to: dst) {
                case .installed: break
                case .supported: return .needsDownload(source)
                default: return .unsupported
                }
                let session = TranslationSession(installedSource: src, target: dst)
                var out: [String] = []
                for t in texts {
                    let k = keyFor(t)
                    if let hit = cache[k] { out.append(hit); continue }
                    if failedKeys.contains(k) { return .failed("translation previously failed") }
                    do {
                        let r = try await session.translate(t).targetText
                        cache[k] = r
                        out.append(r)
                    } catch {
                        failedKeys.insert(k)
                        return .failed(error.localizedDescription)
                    }
                }
                return .translated(out)
            }
            #endif
            return .unsupported
        case .closure:
            #if canImport(Translation)
            if #available(macOS 15, *) {
                let availability = await LanguageAvailability().status(from: src, to: dst)
                guard availability == .installed || availability == .supported else { return .unsupported }
                for t in texts {
                    let k = keyFor(t)
                    guard cache[k] == nil, !failedKeys.contains(k), !stashed.contains(where: { $0.key == k }) else { continue }
                    stashed.append((t, k, source, target))
                }
                return availability == .installed ? .needsSession(source) : .needsDownload(source)
            }
            #endif
            return .unsupported
        }
    }

    /// macOS 15–25 path with the framework session. This overload keeps call sites simple; the injectable overload
    /// below is the testable implementation.
    @available(macOS 15, *)
    public func drain(using session: TranslationSession, request: Request) async -> DrainResult {
        await drain(using: session, request: request, prepare: { try await session.prepareTranslation() }) { text in
            try await session.translate(text).targetText
        }
    }

    /// Inside `.translationTask`'s closure, download the pack if needed and translate this pair's stashed strings.
    /// `translateOne` is injectable so the closure path can be tested without Apple language packs. Cached and known
    /// failing strings are skipped; duplicates are drained once; cancellation restashes unprocessed strings and is
    /// explicitly reported instead of counting as completion.
    @available(macOS 15, *)
    public func drain(using session: TranslationSession, request: Request,
                      prepare: () async throws -> Void,
                      translateOne: (String) async throws -> String) async -> DrainResult {
        do { try await prepare() } catch {
            if error is CancellationError || Task.isCancelled {
                NSLog("EnWallPaper translation drain %@→%@ gen %d: cancelled during prepare", request.source, request.target, request.generation)
                return DrainResult(prepared: false, translatedAll: false, cancelled: true, translated: 0, failed: 0, skipped: 0)
            }
            NSLog("EnWallPaper translation prepare failed: %@", String(describing: error))
            NSLog("EnWallPaper translation drain %@→%@ gen %d: prepare failed", request.source, request.target, request.generation)
            return DrainResult(prepared: false, translatedAll: false, cancelled: false, translated: 0, failed: 0, skipped: 0)
        }

        var seen = Set<String>()
        let mine = stashed.filter { item in
            item.source == request.source && item.target == request.target && seen.insert(item.key).inserted
        }
        stashed.removeAll { $0.source == request.source && $0.target == request.target }
        var translated = 0, failed = 0, skipped = 0

        for (index, item) in mine.enumerated() {
            if Task.isCancelled {
                stashed.insert(contentsOf: Array(mine[index...]), at: 0)
                NSLog("EnWallPaper translation drain %@→%@ gen %d: cancelled translated=%d failed=%d skipped=%d", request.source, request.target, request.generation, translated, failed, skipped)
                return DrainResult(prepared: true, translatedAll: false, cancelled: true,
                                   translated: translated, failed: failed, skipped: skipped)
            }
            if cache[item.key] != nil || failedKeys.contains(item.key) { skipped += 1; continue }
            do {
                let translatedText = try await translateOne(item.text)
                cache[item.key] = translatedText
                translated += 1
            } catch {
                if error is CancellationError || Task.isCancelled {
                    stashed.insert(contentsOf: Array(mine[index...]), at: 0)
                    return DrainResult(prepared: true, translatedAll: false, cancelled: true,
                                       translated: translated, failed: failed, skipped: skipped)
                }
                failedKeys.insert(item.key)
                failed += 1
            }
        }
        NSLog("EnWallPaper translation drain %@→%@ gen %d: completed translated=%d failed=%d skipped=%d", request.source, request.target, request.generation, translated, failed, skipped)
        return DrainResult(prepared: true, translatedAll: failed == 0, cancelled: false,
                           translated: translated, failed: failed, skipped: skipped)
    }

    /// Forget cached and failed translations (used when a language pack was removed or the system state changed).
    public func clear() {
        cache.removeAll()
        failedKeys.removeAll()
        stashed.removeAll()
    }
}
