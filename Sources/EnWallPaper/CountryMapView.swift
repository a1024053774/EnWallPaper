import MapKit
import SwiftUI
import WallCore

/// Browse by country: a map with a marker per country (sized by its number of works) and, beside it, the chosen
/// country's painters and works. Picking a painter or "all works" goes back to the page with the filter set.
struct CountryMapView: View {
    @EnvironmentObject var model: AppModel
    @StateObject private var hover = Box<String?>(nil)

    var body: some View {
        let countries = model.countries
        let most = CGFloat(countries.first?.1 ?? 1)
        HStack(spacing: 0) {
            Map(initialPosition: .rect(Self.fit(countries.map(\.0)))) {
                ForEach(countries, id: \.0.id) { c, n in
                    Annotation("", coordinate: CLLocationCoordinate2D(latitude: c.lat, longitude: c.lon), anchor: .center) {
                        marker(c, n, most: most)
                    }
                }
            }
            .mapStyle(.standard(elevation: .flat, emphasis: .muted, pointsOfInterest: .excludingAll))
            .mapControls { MapZoomStepper(); MapCompass() }
            Rectangle().fill(Theme.hairline).frame(width: 1)
            panel(countries).frame(width: 330)
        }
    }

    /// A dot whose area grows with the number of works; the name shows when chosen or hovered.
    func marker(_ c: Countries.Country, _ n: Int, most: CGFloat) -> some View {
        let on = model.countryFilter == c.id, hot = hover.value == c.id
        let d = 14 + 30 * sqrt(CGFloat(n) / most)
        return VStack(spacing: 3) {
            ZStack {
                Circle().fill(on ? Theme.ink : Theme.paper.opacity(0.92))
                Circle().stroke(Theme.ink, lineWidth: on || hot ? 1.6 : 0.8)
                Text("\(n)").font(.system(size: d > 26 ? 10 : 8.5, weight: .semibold).monospacedDigit())
                    .foregroundStyle(on ? Theme.paper : Theme.ink)
            }
            .frame(width: d, height: d)
            if on || hot {
                Text(name(c)).font(Theme.serif(12, weight: .semibold))
                    .padding(.horizontal, 5).padding(.vertical, 1).background(Theme.paper.opacity(0.92))
            }
        }
        .contentShape(Circle())
        .onHover { hover.value = $0 ? c.id : (hover.value == c.id ? nil : hover.value) }
        .onTapGesture { model.countryFilter = on ? nil : c.id }
        .help("\(name(c)) · \(n) \(L.t("works"))")
        .animation(.spring(duration: 0.25), value: on)
    }

    /// The smallest map rectangle holding every marker, with a margin: New York to Tokyo for the catalogue.
    static func fit(_ cs: [Countries.Country]) -> MKMapRect {
        let pts = cs.map { MKMapPoint(CLLocationCoordinate2D(latitude: $0.lat, longitude: $0.lon)) }
        guard let x0 = pts.map(\.x).min(), let x1 = pts.map(\.x).max(), let y0 = pts.map(\.y).min(), let y1 = pts.map(\.y).max() else { return .world }
        let w = x1 - x0, h = y1 - y0
        return MKMapRect(x: x0 - w * 0.06, y: y0 - h * 0.35, width: w * 1.12, height: h * 1.7)
    }

    func name(_ c: Countries.Country) -> String { L.lang == .zh ? c.zh : c.en }

    @ViewBuilder func panel(_ countries: [(Countries.Country, Int)]) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                if let id = model.countryFilter, let c = Countries.country(id) {
                    chosen(c)
                } else {
                    Text(L.t("map.pick")).font(Theme.serif(13, italic: true)).foregroundStyle(Theme.muted)
                }
                // Every country as a list too: Europe is crowded on a world map.
                Text(L.t("map.all").uppercased()).font(Theme.caps(9)).tracking(1.4).foregroundStyle(Theme.muted).padding(.top, 8)
                Hairline()
                ForEach(countries, id: \.0.id) { c, n in
                    row(name(c), n, on: model.countryFilter == c.id) { model.countryFilter = model.countryFilter == c.id ? nil : c.id }
                }
            }
            .padding(18)
        }
        .scrollIndicators(.never)
    }

    @ViewBuilder func chosen(_ c: Countries.Country) -> some View {
        let painters = model.painters(of: c.id)
        let works = painters.reduce(0) { $0 + $1.1 }
        VStack(alignment: .leading, spacing: 4) {
            Text(name(c)).font(Theme.serif(26, weight: .bold))
            Text("\(works) \(L.t("works")) · \(painters.count) \(L.t("map.painters"))").font(Theme.serif(12, italic: true)).foregroundStyle(Theme.muted)
        }
        let samples = model.visible.prefix(6)
        LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 6), count: 3), spacing: 6) {
            ForEach(Array(samples)) { a in
                Color.clear.aspectRatio(1, contentMode: .fit)
                    .overlay(Thumb(url: a.thumbURL ?? a.imageURL, maxPixel: 300)).clipped()
                    .contentShape(Rectangle())
                    .onTapGesture { model.selected = a; model.showMap = false }
                    .help(a.titleZh.flatMap { L.lang == .zh ? $0 : nil } ?? a.title)
            }
        }
        Button(L.t("map.seeAll")) { model.artistFilter = nil; model.showMap = false }.buttonStyle(QuietButtonStyle(active: true))
        Text(L.t("artist").uppercased()).font(Theme.caps(9)).tracking(1.4).foregroundStyle(Theme.muted).padding(.top, 6)
        Hairline()
        ForEach(painters, id: \.0) { p, n in
            let zh = model.artistName(p)
            row(zh == p ? p : "\(zh) · \(p)", n, on: false) { model.artistFilter = p; model.showMap = false }
        }
    }

    func row(_ title: String, _ n: Int, on: Bool, action: @escaping () -> Void) -> some View {
        HStack {
            Text(title).font(Theme.serif(13, weight: on ? .semibold : .regular)).lineLimit(1)
            Spacer(minLength: 6)
            Text("\(n)").font(.system(size: 11).monospacedDigit()).foregroundStyle(Theme.faint)
        }
        .contentShape(Rectangle())
        .onTapGesture(perform: action)
    }
}
