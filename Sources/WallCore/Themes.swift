import CoreGraphics

/// Light or dark gallery walls. With "follow the Mac" the wallpaper switches between the two sets when the system does.
public enum WallTone: String, Codable, CaseIterable, Sendable { case light, dark }

/// The few colours a miniature of a wall needs (settings tiles, the exhibition rooms). The full drawing recipe is in
/// Gallery.swift and uses the same wall and frame colours.
public struct StyleLook: Sendable {
    public var wall: UInt32, frame: UInt32?, mat: UInt32?, frameW: CGFloat, matW: CGFloat
    public var floor: (UInt32, UInt32)
    public var dark: Bool { RGB(hex: wall).luminance < 0.18 }
}

extension GalleryStyle {
    public var tone: WallTone {
        switch self {
        case .whiteCube, .floater, .washi, .concrete, .gallery, .linen, .sage, .stone, .dove, .oak: .light
        case .salon, .darkroom, .midnight, .brick, .slats, .slate, .oxblood, .forest, .brinjal, .rijks, .walnut: .dark
        }
    }

    /// Walls of one tone, in the order the settings show them.
    public static func styles(_ t: WallTone) -> [GalleryStyle] { allCases.filter { $0.tone == t } }

    /// The wall of the other tone that keeps the same character: the gilt salon becomes gilt on linen, the black box a
    /// white cube, brick turns to concrete. Used when the curator's pick is of the wrong tone for the Mac's appearance.
    public var counterpart: GalleryStyle {
        switch self {
        case .salon: .linen
        case .oxblood: .linen
        case .darkroom: .whiteCube
        case .midnight: .floater
        case .brick: .concrete
        case .slats: .stone
        case .slate: .gallery
        case .forest: .sage
        case .whiteCube: .darkroom
        case .floater: .midnight
        case .washi: .slats
        case .concrete: .brick
        case .gallery: .slate
        case .linen: .salon
        case .sage: .forest
        case .stone: .slats
        case .dove: .brinjal
        case .oak: .walnut
        case .brinjal: .dove
        case .rijks: .gallery
        case .walnut: .oak
        }
    }

    public func adapted(to t: WallTone) -> GalleryStyle { tone == t ? self : counterpart }

    public var look: StyleLook {
        switch self {
        case .floater: .init(wall: 0xDDD8CF, frame: 0x3B2D23, mat: nil, frameW: 7, matW: 0, floor: (0x8A6A4C, 0x5A4330))
        case .whiteCube: .init(wall: 0xEFECE6, frame: 0xCDB894, mat: 0xFBFAF6, frameW: 4, matW: 18, floor: (0xB9B4AA, 0x8F8A80))
        case .washi: .init(wall: 0xE8E1D2, frame: 0xC9A97A, mat: 0xF5F0E4, frameW: 4, matW: 12, floor: (0xB8A27E, 0x8C7656))
        case .concrete: .init(wall: 0xB6B5B0, frame: nil, mat: nil, frameW: 0, matW: 0, floor: (0x8E8D88, 0x6A6965))
        case .gallery: .init(wall: 0xCFCCC3, frame: 0x2B2B2D, mat: 0xF7F6F2, frameW: 4, matW: 14, floor: (0x9C8F7C, 0x6E6455))
        case .linen: .init(wall: 0xCFC3AF, frame: 0xC9A24A, mat: nil, frameW: 11, matW: 0, floor: (0x8A6A4C, 0x5A4330))
        case .sage: .init(wall: 0xC2C9BF, frame: 0xB89255, mat: nil, frameW: 8, matW: 0, floor: (0x8C7A60, 0x5E5040))
        case .stone: .init(wall: 0xE2D8C5, frame: 0x6B5236, mat: 0xF4EFE4, frameW: 5, matW: 12, floor: (0xBFB3A0, 0x958A78))
        case .dove: .init(wall: 0xBBB1AB, frame: 0xCDB27A, mat: nil, frameW: 7, matW: 0, floor: (0x8E7E70, 0x645850))
        case .oak: .init(wall: 0xD4BC9A, frame: 0x1D1D1F, mat: 0xF7F4EC, frameW: 4, matW: 14, floor: (0xA48A68, 0x7A6448))
        case .brinjal: .init(wall: 0x513438, frame: 0xCDB27A, mat: nil, frameW: 8, matW: 0, floor: (0x3A2622, 0x1E1412))
        case .rijks: .init(wall: 0x424346, frame: 0xC9A24A, mat: nil, frameW: 11, matW: 0, floor: (0x4A3A2C, 0x241C15))
        case .walnut: .init(wall: 0x3A2B22, frame: 0xC9A24A, mat: nil, frameW: 11, matW: 0, floor: (0x2A1E16, 0x140E0A))
        case .salon: .init(wall: 0x263A2E, frame: 0xC9A24A, mat: nil, frameW: 12, matW: 0, floor: (0x5A3B25, 0x2E1E13))
        case .darkroom: .init(wall: 0x1B1C1E, frame: 0x2A2A2D, mat: 0xF3F1EC, frameW: 4, matW: 20, floor: (0x2A2A2C, 0x111112))
        case .midnight: .init(wall: 0x172338, frame: 0xB89255, mat: nil, frameW: 4, matW: 0, floor: (0x1A1F2A, 0x0B0E14))
        case .brick: .init(wall: 0x8C4B3B, frame: 0x1D1D1F, mat: 0xF4F1EA, frameW: 4, matW: 16, floor: (0x4A3A30, 0x2A211B))
        case .slats: .init(wall: 0xA77B4F, frame: 0x1D1D1F, mat: 0xF3EEE2, frameW: 4, matW: 14, floor: (0x3A2A1C, 0x22180F))
        case .slate: .init(wall: 0x3D4E57, frame: 0xB89255, mat: nil, frameW: 10, matW: 0, floor: (0x3A2E24, 0x1E1812))
        case .oxblood: .init(wall: 0x5B2224, frame: 0xC9A24A, mat: nil, frameW: 12, matW: 0, floor: (0x4A2E1E, 0x24160E))
        case .forest: .init(wall: 0x293D34, frame: 0xC9A24A, mat: nil, frameW: 11, matW: 0, floor: (0x4A3524, 0x241A11))
        }
    }
}

extension Curator {
    // The two editions are independent. A painter-wide rule cannot distinguish
    // the nocturnal Starry Night from the clear daylight of Almond Blossom.
    struct Hanging {
        let style: GalleryStyle
        let lighting: Lighting
        let mural: String
        let opacity: CGFloat
    }

    static func hanging(_ art: Artwork, tone: WallTone) -> Hanging? {
        let day = tone == .light
        if let album = SwiftAlbum.album(of: art) {
            return Hanging(style: day ? album.day : album.night, lighting: day ? album.dayLight : album.nightLight,
                           mural: album.mural(for: tone),
                           opacity: album.id == "1989tv" ? 0.88 : (day ? 0.62 : 0.48))
        }
        guard art.source == .masterpieces else { return nil }
        switch art.id {
        case "wd:Q1189907":
            return Hanging(style: day ? .sage : .forest, lighting: day ? .vault : .cove, mural: "lilies", opacity: day ? 0.69 : 0.50)
        case "wd:Q3231771":
            return Hanging(style: day ? .linen : .walnut, lighting: day ? .sideWindow : .pictureLight, mural: "poppies", opacity: day ? 0.68 : 0.40)
        case "wd:Q1025704":
            return Hanging(style: day ? .floater : .midnight, lighting: day ? .pictureLight : .candle, mural: "cafe", opacity: day ? 0.54 : 0.77)
        case "wd:Q45585":
            return Hanging(style: day ? .floater : .midnight, lighting: .spot, mural: "starry", opacity: day ? 0.13 : 0.38)
        case "wd:Q252485":
            return Hanging(style: day ? .washi : .darkroom, lighting: day ? .sideWindow : .vault, mural: "wave", opacity: day ? 0.72 : 0.19)
        case "wd:Q328523":
            return Hanging(style: day ? .sage : .slate, lighting: day ? .hybrid : .pictureLight, mural: "sunrise", opacity: day ? 0.66 : 0.38)
        case "wd:Q185372":
            return Hanging(style: day ? .dove : .forest, lighting: day ? .sideWindow : .darkSpot, mural: "pearl", opacity: day ? 0.18 : 0.74)
        case "wd:Q1432536":
            return Hanging(style: day ? .whiteCube : .forest, lighting: day ? .vault : .cove, mural: "almond", opacity: day ? 0.68 : 0.24)
        case "wd:Q311243":
            return Hanging(style: day ? .stone : .rijks, lighting: day ? .cove : .skylight, mural: "fog", opacity: day ? 0.69 : 0.33)
        case "wd:Q698487":
            return Hanging(style: day ? .linen : .walnut, lighting: day ? .pictureLight : .candle, mural: "kiss", opacity: day ? 0.23 : 0.66)
        default: return nil
        }
    }

    /// Use the artwork's own edition first, then the usual artist and period rules.
    public static func recommend(_ a: Artwork, tone: WallTone) -> Pick {
        if let section = LocalSection.section(of: a) {
            let scene = section.scene(tone)
            return Pick(style: scene.style, lighting: scene.light, basis: section.title)
        }
        if let scene = hanging(a, tone: tone) {
            return Pick(style: scene.style, lighting: scene.lighting, basis: a.title)
        }
        var p = recommend(a)
        p.style = p.style.adapted(to: tone)
        return p
    }
}
