import Foundation
#if canImport(Translation)
import Translation
#endif

/// On-device translation of wall-label text through Apple's Translation framework.
///
/// The framework is macOS 15+, and how a session is obtained differs by system:
/// - macOS 26+: `TranslationSession(installedSource:target:)` directly, synchronously inside `translate`.
/// - macOS 15–25: a session exists only inside SwiftUI's `.translationTask` closure. `translate` stashes the strings,
///   returns `.needsSession` (pack installed) or `.needsDownload` (pack missing), and the closure calls
///   `drain(using:request:)` to translate them; the wallpaper is then re-rendered from the filled cache.
/// - macOS 14: no Translation framework, always `.unsupported` (catalogue Chinese titles still show; they are data,
///   not translations).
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

    /// Ask the UI to run `.translationTask` for this pair: it downloads the pack and/or translates what is stashed.
    /// An own type instead of `TranslationSession.Configuration`, which does not exist before macOS 15.
    public struct Request: Sendable, Equatable {
        public var source: String, target: String   // BCP-47
        public init(source: String, target: String) { self.source = source; self.target = target }
    }

    private var cache: [String: String] = [:]
    private var stashed: [(text: String, key: String, source: String, target: String)] = []

    /// Cache key for one source string and language pair. Public so the app can tell whether a finished
    /// closure-side pass translated the caption of the wallpaper currently on the wall.
    public static func key(_ text: String, from source: String, to target: String) -> String {
        "\(source)>\(target)|\(text)"
    }

    public func translate(_ texts: [String], from source: String, to target: String) async -> Outcome {
        let src = Locale.Language(identifier: source), dst = Locale.Language(identifier: target)
        if src.languageCode == dst.languageCode && (src.script == dst.script || src.script == nil || dst.script == nil) {
            return .same
        }
        let key = { (t: String) in Self.key(t, from: source, to: target) }
        if texts.allSatisfy({ cache[key($0)] != nil }) {
            return .translated(texts.map { cache[key($0)]! })
        }
        if #available(macOS 26, *) {
            switch await LanguageAvailability().status(from: src, to: dst) {
            case .installed: break
            case .supported: return .needsDownload(source)
            default: return .unsupported
            }
            do {
                let session = TranslationSession(installedSource: src, target: dst)
                var out: [String] = []
                for t in texts {
                    if let hit = cache[key(t)] { out.append(hit); continue }
                    let r = try await session.translate(t).targetText
                    cache[key(t)] = r
                    out.append(r)
                }
                return .translated(out)
            } catch {
                return .failed(error.localizedDescription)
            }
        } else if #available(macOS 15, *) {
            switch await LanguageAvailability().status(from: src, to: dst) {
            case .installed:
                for t in texts where cache[key(t)] == nil && !stashed.contains(where: { $0.key == key(t) }) {
                    stashed.append((t, key(t), source, target))
                }
                return .needsSession(source)
            case .supported:
                for t in texts where cache[key(t)] == nil && !stashed.contains(where: { $0.key == key(t) }) {
                    stashed.append((t, key(t), source, target))
                }
                return .needsDownload(source)
            default: return .unsupported
            }
        } else {
            return .unsupported
        }
    }

    /// macOS 15–25 path: inside `.translationTask`'s closure, download the pack if needed and translate the stashed
    /// strings of this pair into the cache. Strings of another source language stay stashed for their own pass.
    /// Returns the cache keys that were newly translated. A cancelled language-pack download therefore returns an
    /// empty set, which the caller uses to avoid immediately asking for the same download again.
    @available(macOS 15, *)
    @discardableResult
    public func drain(using session: TranslationSession, request: Request) async -> Set<String> {
        do { try await session.prepareTranslation() } catch {
            NSLog("EnWallPaper translation prepare failed: %@", String(describing: error))
        }
        let mine = stashed.filter { $0.source == request.source && $0.target == request.target }
        stashed.removeAll { $0.source == request.source && $0.target == request.target }
        var translated: Set<String> = []
        for item in mine {
            if let r = try? await session.translate(item.text).targetText {
                cache[item.key] = r
                translated.insert(item.key)
            }
        }
        return translated
    }

    /// Forget cached translations (used when a language pack was removed or the system state changed).
    public func clear() { cache.removeAll() }
}
