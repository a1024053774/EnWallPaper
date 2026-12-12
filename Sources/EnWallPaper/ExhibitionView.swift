import SwiftUI
import WallCore

/// Colours of each gallery wall, mirroring the desktop renderer's recipes (WallCore/Gallery.swift).
/// Colours of the gallery walls (WallCore's StyleLook) as SwiftUI colours.
enum WallLook {
    static func color(_ h: UInt32) -> Color {
        Color(.sRGB, red: Double((h >> 16) & 0xFF) / 255, green: Double((h >> 8) & 0xFF) / 255, blue: Double(h & 0xFF) / 255)
    }
}

/// One room of the exhibition: a title on the wall, a wall chosen by the curator, the works in date order.
struct Room: Identifiable {
    var id: String
    var title: String
    var subtitle: String
    var works: [Artwork]
    var style: GalleryStyle
}

/// What stands along the walk: room signs, hung works and doorways between rooms.
enum Piece: Identifiable {
    case sign(Room, Int)
    case work(Artwork, Room)
    case door(String)
    var id: String {
        switch self {
        case .sign(let r, _): "sign-\(r.id)"
        case .work(let a, _): "work-\(a.id)"
        case .door(let id): "door-\(id)"
        }
    }
}

extension AppModel {
    /// Art is shown by century, photography by subject; each room hangs on the wall most of its works call for.
    func buildRooms() -> [Room] {
        let list = visible
        let groups: [(String, String, [Artwork])]
        if let album {
            groups = [(album.id, album.title, list)]
        } else if source.group == .art && list.contains(where: { $0.year != nil }) {
            let byEra = Dictionary(grouping: list) { $0.year.map(Era.bucket) ?? Int.max }
            groups = byEra.keys.sorted().map { k in
                (k == Int.max ? "undated" : "\(k)", k == Int.max ? (L.lang == .zh ? "年代不详" : "Undated") : L.era(k),
                 byEra[k]!.sorted { ($0.year ?? 0) < ($1.year ?? 0) })
            }
        } else if list.contains(where: { $0.genre != nil }) {
            let byKind = Dictionary(grouping: list) { $0.genre ?? "other" }
            groups = byKind.keys.sorted { byKind[$0]!.count > byKind[$1]!.count }.map { ($0, L.genre($0), byKind[$0]!) }
        } else {
            groups = [("all", L.source(source), list)]
        }
        return groups.map { id, title, works in
            let styles = works.map(curatorStyle)
            let style = Dictionary(grouping: styles, by: { $0 }).max { $0.value.count < $1.value.count }?.key ?? .floater
            return Room(id: id, title: title, subtitle: "\(works.count) \(L.t(album == nil && source.group == .art ? "works" : "pictures"))", works: works, style: style)
        }
    }
}

struct ExhibitionView: View {
    @EnvironmentObject var model: AppModel

    var pieces: [Piece] {
        var out: [Piece] = []
        for (i, r) in model.rooms.enumerated() {
            if i > 0 { out.append(.door(r.id)) }
            out.append(.sign(r, i + 1))
            out += r.works.map { .work($0, r) }
        }
        return out
    }

    var body: some View {
        GeometryReader { geo in
            let h = geo.size.height
            ScrollViewReader { proxy in
                ScrollView(.horizontal) {
                    LazyHStack(spacing: 0) {   // lazy: a big catalogue must only fetch the thumbnails in view
                        ForEach(pieces) { p in
                            switch p {
                            case .sign(let r, let n): RoomSign(room: r, number: n, height: h)
                            case .work(let a, let r): HungWork(art: a, room: r, height: h)
                            case .door: Doorway(height: h)
                            }
                        }
                    }
                }
                .scrollIndicators(.visible)
                // Walk to the selected work once the room has been laid out (scrolling in onAppear itself lands before layout).
                // Also when the list arrives or changes: at launch the selection is known before the rooms are laid out.
                .task(id: "\(model.selected?.id ?? "")|\(model.visible.count)") {
                    try? await Task.sleep(for: .milliseconds(250))
                    if let s = model.selected { withAnimation(.easeInOut(duration: 0.6)) { proxy.scrollTo("work-\(s.id)", anchor: .center) } }
                }
            }
            .overlay(alignment: .bottomTrailing) {
                // Only for a work that is on these walls: a filter can take the selected work out of the show.
                if let s = model.selected, model.visible.contains(where: { $0.id == s.id }) { Plaque(art: s).padding(18) }
            }
        }
        .padding(.top, 14)
    }
}

/// A slice of wall: colour, a little texture of light from the ceiling, and the floor with its skirting.
struct WallSlice<Content: View>: View {
    let look: StyleLook
    let height: CGFloat
    var lit = true
    @ViewBuilder let content: () -> Content

    var body: some View {
        let floorH = height * 0.13
        ZStack(alignment: .top) {
            VStack(spacing: 0) {
                WallLook.color(look.wall)
                    .overlay(LinearGradient(colors: [.black.opacity(look.dark ? 0.35 : 0.12), .clear, .black.opacity(look.dark ? 0.30 : 0.10)],
                                            startPoint: .top, endPoint: .bottom))
                Rectangle().fill(Color.black.opacity(0.55)).frame(height: 3)          // skirting shadow
                LinearGradient(colors: [WallLook.color(look.floor.0), WallLook.color(look.floor.1)], startPoint: .top, endPoint: .bottom)
                    .frame(height: floorH)
            }
            content()
        }
        .frame(height: height)
    }
}

struct RoomSign: View {
    let room: Room
    let number: Int
    let height: CGFloat

    var body: some View {
        let look = room.style.look
        let ink = look.dark ? Color(white: 0.92) : Color(white: 0.08)
        WallSlice(look: look, height: height) {
            VStack(alignment: .leading, spacing: 10) {
                Text((L.lang == .zh ? "第 \(number) 展厅" : "Room \(number)").uppercased())
                    .font(Theme.caps(11)).tracking(3)
                Text(room.title).font(Theme.serif(44, weight: .bold))
                Rectangle().fill(ink).frame(width: 60, height: 1.5)
                Text(room.subtitle).font(Theme.serif(14, italic: true)).opacity(0.75)
                Text("\(L.style(room.style)) · \(L.t("curatorNote"))").font(Theme.caps(9)).tracking(1.4).opacity(0.6)
            }
            .foregroundStyle(ink)
            .padding(.leading, 70).padding(.trailing, 60)
            .padding(.top, height * 0.26)
        }
        .frame(width: 360)
    }
}

struct Doorway: View {
    let height: CGFloat
    var body: some View {
        let floorH = height * 0.13
        ZStack(alignment: .bottom) {
            Color(white: 0.06)
            LinearGradient(colors: [.white.opacity(0.08), .clear], startPoint: .bottom, endPoint: .top)
                .frame(height: (height - floorH) * 0.8)
                .padding(.bottom, floorH)
            Rectangle().fill(Color(white: 0.16)).frame(height: floorH)
        }
        .frame(width: 70, height: height)
        .overlay(Rectangle().stroke(Color(white: 0.3), lineWidth: 1).padding(.horizontal, 6).padding(.bottom, floorH).padding(.top, height * 0.16))
    }
}

/// A work on the wall under its track light, with a museum label beside it at eye level.
struct HungWork: View {
    @EnvironmentObject var model: AppModel
    let art: Artwork
    let room: Room
    let height: CGFloat
    @StateObject private var image = Box<NSImage?>(nil)

    var body: some View {
        let look = room.style.look
        let aspect = image.value.map { $0.size.width / max($0.size.height, 1) } ?? 0.8
        // Every work gets the same slot and is fitted inside it, so a slot never changes width when its image arrives
        // (a lazy stack keeps the width it first measured; a growing frame would spill into the next slot).
        let boxH = height * 0.44, boxW = height * 0.62
        let picW = aspect > boxW / boxH ? boxW : boxH * aspect
        let picH = picW / aspect
        let surround = look.frameW + look.matW
        let outerW = picW + surround * 2, outerH = picH + surround * 2
        let slotW = boxW + surround * 2
        let wallH = height * 0.87
        let centerY = wallH * 0.50
        let selected = model.selected?.id == art.id
        let ink = look.dark ? Color(white: 0.9) : Color(white: 0.1)

        WallSlice(look: look, height: height) {
            ZStack(alignment: .topLeading) {
                // Track light: fixture at the ceiling, cone, and a pool of warm light on the wall around the work.
                let cx = 60 + slotW / 2
                Ellipse()
                    .fill(RadialGradient(colors: [Color(red: 1, green: 0.88, blue: 0.72).opacity(look.dark ? 0.42 : 0.38), .clear],
                                         center: .center, startRadius: 0, endRadius: max(outerW, outerH) * 0.85))
                    .frame(width: outerW * 1.9, height: outerH * 1.7)
                    .position(x: cx, y: centerY - outerH * 0.08)
                    .blendMode(.screen)
                Path { p in
                    p.move(to: CGPoint(x: cx - 6, y: 34)); p.addLine(to: CGPoint(x: cx + 6, y: 34))
                    p.addLine(to: CGPoint(x: cx + outerW * 0.55, y: centerY - outerH * 0.4))
                    p.addLine(to: CGPoint(x: cx - outerW * 0.55, y: centerY - outerH * 0.4)); p.closeSubpath()
                }
                .fill(LinearGradient(colors: [Color(red: 1, green: 0.9, blue: 0.75).opacity(0.22), .clear], startPoint: .top, endPoint: .bottom))
                .blendMode(.screen)
                Rectangle().fill(Color(white: 0.08)).frame(width: outerW + 120, height: 4).position(x: cx, y: 8)
                Capsule().fill(Color(white: 0.1)).frame(width: 12, height: 22).position(x: cx, y: 22)
                Ellipse().fill(Color(red: 1, green: 0.95, blue: 0.85)).frame(width: 10, height: 3).position(x: cx, y: 33)

                // Frame, mat and picture.
                ZStack {
                    Rectangle().fill(look.frame.map(WallLook.color) ?? .clear)
                    Rectangle().fill(look.mat.map(WallLook.color) ?? .clear).padding(look.frameW)
                    Group {
                        if let img = image.value { Image(nsImage: img).resizable() } else { Rectangle().fill(.black.opacity(0.15)) }
                    }
                    .frame(width: picW, height: picH)
                    // The light falls on the picture too: warm at the top, falling off at the bottom.
                    LinearGradient(colors: [Color(red: 1, green: 0.9, blue: 0.75).opacity(0.18), .clear, .black.opacity(0.18)],
                                   startPoint: .top, endPoint: .bottom)
                        .blendMode(.softLight)
                        .frame(width: picW, height: picH)
                }
                .frame(width: outerW, height: outerH)
                .shadow(color: .black.opacity(look.dark ? 0.7 : 0.38), radius: 14, y: 12)
                .overlay(Rectangle().stroke(Color(red: 1, green: 0.85, blue: 0.6), lineWidth: selected ? 2 : 0).padding(-8))
                .position(x: cx, y: centerY)
                .onTapGesture(count: 2) { Task { await model.apply(art) } }   // double-click hangs it on the desktop
                .onTapGesture { model.selected = art }
                .help(art.title)

                // Wall label at eye level, to the right of the work.
                VStack(alignment: .leading, spacing: 3) {
                    if let a = art.artistZh.flatMap({ L.lang == .zh ? $0 : nil }) ?? art.artist {
                        Text(a).font(.system(size: 10.5, weight: .semibold))
                    }
                    Text(art.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? art.title).font(Theme.serif(12, italic: true)).lineLimit(3)
                    if let d = art.date { Text(d).font(Theme.serif(10.5)).opacity(0.7) }
                }
                .foregroundStyle(ink)
                .frame(width: 128, alignment: .leading)
                .position(x: cx + outerW / 2 + 34 + 64, y: centerY + outerH / 2 - 30)
            }
        }
        .frame(width: 60 + slotW + 34 + 128 + 50)
        .task(id: art.id) {
            if let url = art.thumbURL ?? Optional(art.imageURL) { image.value = await ThumbLoader.shared.image(url, maxPixel: 900) }
        }
        .animation(.easeOut(duration: 0.25), value: aspect)
    }
}

/// The selected work's card: what it is, and what to do with it.
struct Plaque: View {
    @EnvironmentObject var model: AppModel
    let art: Artwork
    @StateObject private var editing = Box(false)

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            Text((art.artistZh.flatMap { L.lang == .zh ? $0 : nil } ?? art.artist ?? L.source(art.source)).uppercased())
                .font(Theme.caps(9)).tracking(1.4).foregroundStyle(Theme.muted)
            Text(art.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? art.title).font(Theme.serif(17, weight: .bold)).lineLimit(2)
            if let s = art.summary { Text(s).font(Theme.serif(11.5)).lineLimit(3).foregroundStyle(Theme.ink.opacity(0.8)) }
            HStack(spacing: 14) {
                Button(L.t("setWallpaper")) { Task { await model.apply(art) } }.buttonStyle(QuietButtonStyle(active: true))
                if art.imageURL.isFileURL {
                    Button(L.lang == .zh ? "编辑信息" : "Edit info") { editing.value = true }.buttonStyle(QuietButtonStyle())
                } else {
                    Button(L.t("save")) { Task { await model.save(art) } }.buttonStyle(QuietButtonStyle())
                }
                Spacer()
                Button { model.selected = nil } label: { Image(systemName: "xmark") }.buttonStyle(QuietButtonStyle())
            }
            .padding(.top, 4)
        }
        .padding(14)
        .frame(width: 320, alignment: .leading)
        .background(Theme.paper)
        .overlay(Rectangle().stroke(Theme.ink, lineWidth: 1))
        .shadow(color: .black.opacity(0.3), radius: 16, y: 6)
        .sheet(isPresented: $editing.value) {
            NoteEditor(art: art) { n in Task { await model.saveNote(n, for: art) } }
        }
    }
}
