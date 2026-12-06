import Foundation
import Translation

/// On-device translation of wall-label text through Apple's Translation framework.
public actor Translator {
    public static let shared = Translator()

    public enum Outcome: Sendable {
        case translated([String])
        case same                    // source already in the target language
        case needsDownload(String)   // language pack exists but is not installed; carries the source language
        case unsupported
        case failed(String)
    }

    private var cache: [String: String] = [:]

    public func translate(_ texts: [String], from source: String, to target: String) async -> Outcome {
        let src = Locale.Language(identifier: source), dst = Locale.Language(identifier: target)
        if src.languageCode == dst.languageCode && (src.script == dst.script || src.script == nil || dst.script == nil) {
            return .same
        }
        let key = { (t: String) in "\(source)>\(target)|\(t)" }
        if texts.allSatisfy({ cache[key($0)] != nil }) {
            return .translated(texts.map { cache[key($0)]! })
        }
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
    }

    /// Forget cached failures after the app downloads a language pack (download goes through SwiftUI's `.translationTask`).
    public func clear() { cache.removeAll() }
}
