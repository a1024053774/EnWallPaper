import Foundation

/// The countries a painter is filed under, for browsing by country and on the map.
///
/// Rule: the national school art history files them under, using today's countries; a painter strongly tied to a
/// second country (born there, or made their career there) is listed under both, first one first. Examples: Picasso →
/// Spain, France; Chagall → Belarus, France; Rubens → Belgium (Flemish school). Painters of the Russian Empire born in
/// today's Ukraine are listed under Russia and Ukraine.
public enum Countries {
    public struct Country: Sendable, Hashable, Identifiable {
        public var id: String           // ISO 3166-1 alpha-2
        public var zh: String, en: String
        public var lat: Double, lon: Double  // where the map marker goes (the capital, or the art centre)
    }

    public static let all: [Country] = [
        .init(id: "IT", zh: "意大利", en: "Italy", lat: 43.77, lon: 11.25),
        .init(id: "FR", zh: "法国", en: "France", lat: 48.86, lon: 2.35),
        .init(id: "NL", zh: "荷兰", en: "Netherlands", lat: 52.37, lon: 4.90),
        .init(id: "BE", zh: "比利时", en: "Belgium", lat: 51.22, lon: 4.40),
        .init(id: "ES", zh: "西班牙", en: "Spain", lat: 40.42, lon: -3.70),
        .init(id: "DE", zh: "德国", en: "Germany", lat: 52.52, lon: 13.40),
        .init(id: "AT", zh: "奥地利", en: "Austria", lat: 48.21, lon: 16.37),
        .init(id: "CH", zh: "瑞士", en: "Switzerland", lat: 47.56, lon: 7.59),
        .init(id: "GB", zh: "英国", en: "United Kingdom", lat: 51.51, lon: -0.13),
        .init(id: "US", zh: "美国", en: "United States", lat: 40.71, lon: -74.01),
        .init(id: "RU", zh: "俄罗斯", en: "Russia", lat: 59.94, lon: 30.31),
        .init(id: "UA", zh: "乌克兰", en: "Ukraine", lat: 50.45, lon: 30.52),
        .init(id: "BY", zh: "白俄罗斯", en: "Belarus", lat: 55.19, lon: 30.20),
        .init(id: "PL", zh: "波兰", en: "Poland", lat: 52.23, lon: 21.01),
        .init(id: "CZ", zh: "捷克", en: "Czechia", lat: 50.08, lon: 14.44),
        .init(id: "GR", zh: "希腊", en: "Greece", lat: 35.34, lon: 25.13),
        .init(id: "NO", zh: "挪威", en: "Norway", lat: 59.91, lon: 10.75),
        .init(id: "SE", zh: "瑞典", en: "Sweden", lat: 59.33, lon: 18.07),
        .init(id: "DK", zh: "丹麦", en: "Denmark", lat: 55.68, lon: 12.57),
        .init(id: "FI", zh: "芬兰", en: "Finland", lat: 60.17, lon: 24.94),
        .init(id: "JP", zh: "日本", en: "Japan", lat: 35.68, lon: 139.69),
        .init(id: "CN", zh: "中国", en: "China", lat: 39.90, lon: 116.40),
    ]

    public static func country(_ id: String) -> Country? { all.first { $0.id == id } }

    static let painters: [String: [String]] = [
        // Italy
        "Leonardo da Vinci": ["IT"], "Michelangelo": ["IT"], "Raphael": ["IT"], "Titian": ["IT"], "Sandro Botticelli": ["IT"],
        "Caravaggio": ["IT"], "Giotto": ["IT"], "Fra Angelico": ["IT"], "Piero della Francesca": ["IT"], "Giorgione": ["IT"],
        "Tintoretto": ["IT"], "Paolo Veronese": ["IT"], "Canaletto": ["IT"], "Giovanni Battista Tiepolo": ["IT"],
        "Artemisia Gentileschi": ["IT"], "Giorgio de Chirico": ["IT", "GR"], "Amedeo Modigliani": ["IT", "FR"],
        // France
        "Claude Monet": ["FR"], "Pierre-Auguste Renoir": ["FR"], "Edgar Degas": ["FR"], "Édouard Manet": ["FR"],
        "Paul Cézanne": ["FR"], "Paul Gauguin": ["FR"], "Georges Seurat": ["FR"], "Paul Signac": ["FR"],
        "Henri de Toulouse-Lautrec": ["FR"], "Henri Matisse": ["FR"], "Henri Rousseau": ["FR"], "André Derain": ["FR"],
        "Eugène Delacroix": ["FR"], "Jean-Auguste-Dominique Ingres": ["FR"], "Jacques-Louis David": ["FR"],
        "Théodore Géricault": ["FR"], "Jean-Antoine Watteau": ["FR"], "François Boucher": ["FR"], "Jean-Honoré Fragonard": ["FR"],
        "Jean-Baptiste-Siméon Chardin": ["FR"], "Jean-François Millet": ["FR"], "Camille Corot": ["FR"], "Gustave Courbet": ["FR"],
        "Gustave Moreau": ["FR"], "Odilon Redon": ["FR"], "Gustave Caillebotte": ["FR"], "Berthe Morisot": ["FR"],
        "Nicolas Poussin": ["FR", "IT"], "Claude Lorrain": ["FR", "IT"], "Élisabeth Vigée Le Brun": ["FR"],
        "Camille Pissarro": ["FR"], "Alfred Sisley": ["FR", "GB"],
        // Low Countries
        "Vincent van Gogh": ["NL", "FR"], "Johannes Vermeer": ["NL"], "Rembrandt": ["NL"], "Frans Hals": ["NL"],
        "Jacob van Ruisdael": ["NL"], "Jan Steen": ["NL"], "Pieter de Hooch": ["NL"], "Piet Mondrian": ["NL"],
        "Hieronymus Bosch": ["NL"], "Jan van Eyck": ["BE"], "Pieter Bruegel the Elder": ["BE"], "Peter Paul Rubens": ["BE"],
        "Anthony van Dyck": ["BE", "GB"], "René Magritte": ["BE"],
        // Spain
        "Diego Velázquez": ["ES"], "Francisco Goya": ["ES"], "El Greco": ["ES", "GR"], "Joaquín Sorolla": ["ES"],
        "Salvador Dalí": ["ES"], "Joan Miró": ["ES"], "Pablo Picasso": ["ES", "FR"],
        // German-speaking lands
        "Albrecht Dürer": ["DE"], "Lucas Cranach the Elder": ["DE"], "Hans Holbein the Younger": ["DE", "GB"],
        "Caspar David Friedrich": ["DE"], "Franz Marc": ["DE"], "Paul Klee": ["CH", "DE"], "Arnold Böcklin": ["CH"],
        "Wassily Kandinsky": ["RU", "DE"], "Gustav Klimt": ["AT"], "Egon Schiele": ["AT"],
        // Britain
        "J. M. W. Turner": ["GB"], "John Constable": ["GB"], "Thomas Gainsborough": ["GB"], "Joshua Reynolds": ["GB"],
        "Dante Gabriel Rossetti": ["GB"], "John Everett Millais": ["GB"], "John William Waterhouse": ["GB"],
        // United States
        "Edward Hopper": ["US"], "Grant Wood": ["US"], "Frederic Edwin Church": ["US"], "Thomas Cole": ["US", "GB"],
        "Albert Bierstadt": ["US", "DE"], "Winslow Homer": ["US"], "James McNeill Whistler": ["US", "GB"],
        "John Singer Sargent": ["US", "GB"], "Mary Cassatt": ["US", "FR"],
        // Russia and its neighbours
        "Ilya Repin": ["RU", "UA"], "Ivan Kramskoi": ["RU"], "Ivan Shishkin": ["RU"], "Isaac Levitan": ["RU"],
        "Ivan Aivazovsky": ["RU", "UA"], "Arkhip Kuindzhi": ["RU", "UA"], "Kazimir Malevich": ["UA", "RU"],
        "Marc Chagall": ["BY", "FR"], "Tamara de Lempicka": ["PL", "FR"], "Alphonse Mucha": ["CZ", "FR"],
        // Nordic countries
        "Edvard Munch": ["NO"], "Vilhelm Hammershøi": ["DK"], "Carl Larsson": ["SE"], "Anders Zorn": ["SE"],
        "Akseli Gallen-Kallela": ["FI"],
        // East Asia
        "Katsushika Hokusai": ["JP"], "Kitagawa Utamaro": ["JP"], "Ogata Kōrin": ["JP"], "Ito Jakuchu": ["JP"],
        "Utagawa Hiroshige": ["JP"], "Hasui Kawase": ["JP"],
        "Xu Beihong": ["CN"],
    ]

    private static let table: [String: [String]] = Dictionary(uniqueKeysWithValues: painters.map { (PainterNames.key($0.key), $0.value) })

    /// Countries of a painter, by name as written in any source ("Vincent van Gogh", "vincent van gogh").
    public static func of(_ artist: String?) -> [String] { artist.flatMap { table[PainterNames.key($0)] } ?? [] }
}

extension Artwork {
    /// The painter's countries; works catalogued as Chinese painting (hundreds of painters, too many to list by name)
    /// are filed under China.
    public var countries: [String] {
        let c = Countries.of(artist)
        return c.isEmpty && movement == "Chinese Painting" ? ["CN"] : c
    }
}
