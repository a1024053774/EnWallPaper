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

    public func translate(_ texts: [String], from source: String, to target: String) async -> Outcome {
        let src = Locale.Language(identifier: source), dst = Locale.Language(identifier: target)
        if src.languageCode == dst.languageCode && (src.script == dst.script || src.script == nil || dst.script == nil) {
            return .same
        }
        let key = { (t: String) in "\(source)>\(target)|\(t)" }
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
                for t in texts where cache[key(t)] == nil { stashed.append((t, key(t), source, target)) }
                return .needsSession(source)
            case .supported:
                for t in texts where cache[key(t)] == nil { stashed.append((t, key(t), source, target)) }
                return .needsDownload(source)
            default: return .unsupported
            }
        } else {
            return .unsupported
        }
    }

    /// macOS 15–25 path: inside `.translationTask`'s closure, download the pack if needed and translate the stashed
    /// strings of this pair into the cache. Strings of another source language stay stashed for their own pass.
    /// `prepared` is false when the user cancels the pack download (so callers do not immediately ask again);
    /// `translatedAll` is false when any string failed (so callers do not loop a wallpaper re-render forever).
    @available(macOS 15, *)
    public func drain(using session: TranslationSession, request: Request) async -> (prepared: Bool, translatedAll: Bool) {
        do { try await session.prepareTranslation() } catch {
            NSLog("EnWallPaper translation prepare failed: %@", String(describing: error))
            return (false, false)
        }
        let mine = stashed.filter { $0.source == request.source && $0.target == request.target }
        stashed.removeAll { $0.source == request.source && $0.target == request.target }
        var failed = 0
        for item in mine {
            if let r = try? await session.translate(item.text).targetText { cache[item.key] = r } else { failed += 1 }
        }
        return (true, failed == 0)
    }

    /// Forget cached translations (used when a language pack was removed or the system state changed).
    public func clear() { cache.removeAll() }
}
