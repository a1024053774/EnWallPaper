namespace EnWallPaper.Core;

/// The countries a painter is filed under, using the same national-school rules as the macOS app.
public static class Countries
{
    public sealed record Country(string Id, string Zh, string En, double Lat, double Lon);

    public static readonly IReadOnlyList<Country> All =
    [
        new("IT", "意大利", "Italy", 43.77, 11.25), new("FR", "法国", "France", 48.86, 2.35),
        new("NL", "荷兰", "Netherlands", 52.37, 4.90), new("BE", "比利时", "Belgium", 51.22, 4.40),
        new("ES", "西班牙", "Spain", 40.42, -3.70), new("DE", "德国", "Germany", 52.52, 13.40),
        new("AT", "奥地利", "Austria", 48.21, 16.37), new("CH", "瑞士", "Switzerland", 47.56, 7.59),
        new("GB", "英国", "United Kingdom", 51.51, -0.13), new("US", "美国", "United States", 40.71, -74.01),
        new("RU", "俄罗斯", "Russia", 59.94, 30.31), new("UA", "乌克兰", "Ukraine", 50.45, 30.52),
        new("BY", "白俄罗斯", "Belarus", 55.19, 30.20), new("PL", "波兰", "Poland", 52.23, 21.01),
        new("CZ", "捷克", "Czechia", 50.08, 14.44), new("GR", "希腊", "Greece", 35.34, 25.13),
        new("NO", "挪威", "Norway", 59.91, 10.75), new("SE", "瑞典", "Sweden", 59.33, 18.07),
        new("DK", "丹麦", "Denmark", 55.68, 12.57), new("FI", "芬兰", "Finland", 60.17, 24.94),
        new("JP", "日本", "Japan", 35.68, 139.69), new("CN", "中国", "China", 39.90, 116.40),
    ];

    private static readonly (string Name, string[] Ids)[] PainterRows =
    [
        ("Leonardo da Vinci", ["IT"]), ("Michelangelo", ["IT"]), ("Raphael", ["IT"]), ("Titian", ["IT"]), ("Sandro Botticelli", ["IT"]),
        ("Caravaggio", ["IT"]), ("Giotto", ["IT"]), ("Fra Angelico", ["IT"]), ("Piero della Francesca", ["IT"]), ("Giorgione", ["IT"]),
        ("Tintoretto", ["IT"]), ("Paolo Veronese", ["IT"]), ("Canaletto", ["IT"]), ("Giovanni Battista Tiepolo", ["IT"]),
        ("Artemisia Gentileschi", ["IT"]), ("Giorgio de Chirico", ["IT", "GR"]), ("Amedeo Modigliani", ["IT", "FR"]),
        ("Claude Monet", ["FR"]), ("Pierre-Auguste Renoir", ["FR"]), ("Edgar Degas", ["FR"]), ("Édouard Manet", ["FR"]),
        ("Paul Cézanne", ["FR"]), ("Paul Gauguin", ["FR"]), ("Georges Seurat", ["FR"]), ("Paul Signac", ["FR"]),
        ("Henri de Toulouse-Lautrec", ["FR"]), ("Henri Matisse", ["FR"]), ("Henri Rousseau", ["FR"]), ("André Derain", ["FR"]),
        ("Eugène Delacroix", ["FR"]), ("Jean-Auguste-Dominique Ingres", ["FR"]), ("Jacques-Louis David", ["FR"]),
        ("Théodore Géricault", ["FR"]), ("Jean-Antoine Watteau", ["FR"]), ("François Boucher", ["FR"]), ("Jean-Honoré Fragonard", ["FR"]),
        ("Jean-Baptiste-Siméon Chardin", ["FR"]), ("Jean-François Millet", ["FR"]), ("Camille Corot", ["FR"]), ("Gustave Courbet", ["FR"]),
        ("Gustave Moreau", ["FR"]), ("Odilon Redon", ["FR"]), ("Gustave Caillebotte", ["FR"]), ("Berthe Morisot", ["FR"]),
        ("Nicolas Poussin", ["FR", "IT"]), ("Claude Lorrain", ["FR", "IT"]), ("Élisabeth Vigée Le Brun", ["FR"]),
        ("Camille Pissarro", ["FR"]), ("Alfred Sisley", ["FR", "GB"]),
        ("Vincent van Gogh", ["NL", "FR"]), ("Johannes Vermeer", ["NL"]), ("Rembrandt", ["NL"]), ("Frans Hals", ["NL"]),
        ("Jacob van Ruisdael", ["NL"]), ("Jan Steen", ["NL"]), ("Pieter de Hooch", ["NL"]), ("Piet Mondrian", ["NL"]),
        ("Hieronymus Bosch", ["NL"]), ("Jan van Eyck", ["BE"]), ("Pieter Bruegel the Elder", ["BE"]), ("Peter Paul Rubens", ["BE"]),
        ("Anthony van Dyck", ["BE", "GB"]), ("René Magritte", ["BE"]),
        ("Diego Velázquez", ["ES"]), ("Francisco Goya", ["ES"]), ("El Greco", ["ES", "GR"]), ("Joaquín Sorolla", ["ES"]),
        ("Salvador Dalí", ["ES"]), ("Joan Miró", ["ES"]), ("Pablo Picasso", ["ES", "FR"]),
        ("Albrecht Dürer", ["DE"]), ("Lucas Cranach the Elder", ["DE"]), ("Hans Holbein the Younger", ["DE", "GB"]),
        ("Caspar David Friedrich", ["DE"]), ("Franz Marc", ["DE"]), ("Paul Klee", ["CH", "DE"]), ("Arnold Böcklin", ["CH"]),
        ("Wassily Kandinsky", ["RU", "DE"]), ("Gustav Klimt", ["AT"]), ("Egon Schiele", ["AT"]),
        ("J. M. W. Turner", ["GB"]), ("John Constable", ["GB"]), ("Thomas Gainsborough", ["GB"]), ("Joshua Reynolds", ["GB"]),
        ("Dante Gabriel Rossetti", ["GB"]), ("John Everett Millais", ["GB"]), ("John William Waterhouse", ["GB"]),
        ("Edward Hopper", ["US"]), ("Grant Wood", ["US"]), ("Frederic Edwin Church", ["US"]), ("Thomas Cole", ["US", "GB"]),
        ("Albert Bierstadt", ["US", "DE"]), ("Winslow Homer", ["US"]), ("James McNeill Whistler", ["US", "GB"]),
        ("John Singer Sargent", ["US", "GB"]), ("Mary Cassatt", ["US", "FR"]),
        ("Ilya Repin", ["RU", "UA"]), ("Ivan Kramskoi", ["RU"]), ("Ivan Shishkin", ["RU"]), ("Isaac Levitan", ["RU"]),
        ("Ivan Aivazovsky", ["RU", "UA"]), ("Arkhip Kuindzhi", ["RU", "UA"]), ("Kazimir Malevich", ["UA", "RU"]),
        ("Marc Chagall", ["BY", "FR"]), ("Tamara de Lempicka", ["PL", "FR"]), ("Alphonse Mucha", ["CZ", "FR"]),
        ("Edvard Munch", ["NO"]), ("Vilhelm Hammershøi", ["DK"]), ("Carl Larsson", ["SE"]), ("Anders Zorn", ["SE"]),
        ("Akseli Gallen-Kallela", ["FI"]),
        ("Katsushika Hokusai", ["JP"]), ("Kitagawa Utamaro", ["JP"]), ("Ogata Kōrin", ["JP"]), ("Ito Jakuchu", ["JP"]),
        ("Utagawa Hiroshige", ["JP"]), ("Hasui Kawase", ["JP"]), ("Xu Beihong", ["CN"]),
    ];

    private static readonly Lazy<IReadOnlyDictionary<string, string[]>> Table = new(() =>
        PainterRows.ToDictionary(r => PainterNames.Key(r.Name), r => r.Ids, StringComparer.Ordinal));

    public static Country? CountryById(string id) => All.FirstOrDefault(c => c.Id == id);
    public static string[] Of(string? artist) => artist != null && Table.Value.TryGetValue(PainterNames.Key(artist), out var ids) ? ids : [];

    public static string[] Of(Artwork art)
    {
        var countries = Of(art.Artist);
        return countries.Length == 0 && art.Movement == "Chinese Painting" ? ["CN"] : countries;
    }

    public static string Label(string id, bool chinese) => CountryById(id) is { } c ? (chinese ? c.Zh : c.En) : id;
}
