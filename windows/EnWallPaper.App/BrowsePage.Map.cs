using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace EnWallPaper.App;

public sealed partial class BrowsePage
{
    // A print atlas inset enlarges Europe, where the national schools are closely spaced.
    private void ToggleMap(object sender, RoutedEventArgs e)
    {
        ShowAtlas();
    }

    private void ShowAtlas()
    {
        var open = MapToggle.IsChecked == true;
        Atlas.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        Article.Visibility = ItemsList.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        ApplyButton.IsEnabled = !open;
        if (!open) return;
        var counts = _all.SelectMany(Countries.Of).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        MapHint.Text = L10n.T("map.pick");
        var countries = Countries.All.Where(c => counts.ContainsKey(c.Id)).OrderByDescending(c => counts[c.Id]).ToArray();
        MapCountries.Items.Clear();
        MapSheet.Children.Clear();
        var ink = MapHint.Foreground;
        void Land(params (double lon, double lat)[] coast)
        {
            var shape = new Polygon { Points = new PointCollection(), Fill = ink, Opacity = 0.15, IsHitTestVisible = false };
            foreach (var (lon, lat) in coast) shape.Points.Add(Project(lon, lat));
            MapSheet.Children.Add(shape);
        }
        static Point Project(double lon, double lat) => new(64 + (lon + 12) * 15, 32 + (64 - lat) * 15);
        Land((-10,36),(-9,44),(-2,44),(-5,49),(1,50),(4,52),(9,54),(8,57),(11,58),(11,54),
            (15,54),(19,55),(24,57),(23,59),(29,60),(22,60),(26,65),(38,65),(38,46),(32,46),
            (30,45),(29,42),(24,41),(23,37),(20,38),(18,42),(14,45),(12,44),(17,40),(16,38),
            (13,41),(8,44),(4,43),(2,41),(-1,38),(-5,36));
        Land((5,58),(6,61),(13,65),(23,65),(18,61),(19,59),(15,56),(13,55),(11,59));
        Land((-6,50),(1,51),(1,53),(-2,55),(-3,59),(-6,58),(-5,55),(-3,53),(-5,52));
        Land((-11,52),(-9,55),(-6,55),(-6,52));
        Land((23,36),(26,38),(24,39),(27,41),(34,42),(38,40),(38,36));
        Land((23,35),(26,35),(24,34.6));
        foreach (var country in countries)
        {
            var title = Countries.Label(country.Id, L10n.Chinese);
            var label = title + "  ·  " + counts[country.Id];
            MapCountries.Items.Add(new ComboBoxItem { Tag = country.Id, Content = label });
            var center = Project(country.Lon, country.Lat);
            var external = country.Lon is < -12 or > 38;
            var diameter = 15 + 18 * Math.Sqrt((double)counts[country.Id] / counts[countries[0].Id]);
            var marker = new Button
            {
                Content = external ? (country.Lon < 0 ? "← " + title : title + " →") : "",
                MinWidth = 0, MinHeight = 0, Height = external ? 32 : diameter, Padding = new Thickness(external ? 8 : 0),
                CornerRadius = new CornerRadius(18), HorizontalAlignment = HorizontalAlignment.Center
            };
            if (!external)
            {
                marker.Width = diameter;
                marker.Background = ink;
                marker.Opacity = 0.82;
            }
            ToolTipService.SetToolTip(marker, label);
            AutomationProperties.SetName(marker, label);
            var index = MapCountries.Items.Count - 1;
            marker.Click += (_, _) => MapCountries.SelectedIndex = index;
            Canvas.SetLeft(marker, external ? (country.Lon < 0 ? 8 : 742) : center.X - diameter / 2);
            Canvas.SetTop(marker, external ? (country.Lon < 0 ? 390 : country.Lon > 130 ? 400 : 334) : center.Y - diameter / 2);
            MapSheet.Children.Add(marker);
        }
        MapCountries.SelectedItem = MapCountries.Items.OfType<ComboBoxItem>().FirstOrDefault(i =>
            Countries.Label((string)i.Tag, L10n.Chinese) == CountryBox.SelectedItem as string) ?? MapCountries.Items.FirstOrDefault();
    }

    private void PickCountry(object sender, SelectionChangedEventArgs e)
    {
        Painters.Children.Clear();
        if (MapCountries.SelectedItem is not ComboBoxItem { Tag: string id }) return;
        var painters = _all.Where(a => Countries.Of(a).Contains(id)).GroupBy(ArtistLabel)
            .Where(g => !string.IsNullOrEmpty(g.Key)).OrderByDescending(g => g.Count()).ToArray();
        PainterCount.Text = painters.Length + " " + L10n.T("map.painters");
        void Entry(string title, string? painter)
        {
            var link = new Button { Content = title, HorizontalAlignment = HorizontalAlignment.Stretch };
            link.Click += (_, _) =>
            {
                _ready = false;
                SearchBox.Text = "";
                UserOnlyButton.IsChecked = false;
                GenreBox.SelectedIndex = MovementBox.SelectedIndex = CenturyBox.SelectedIndex = 0;
                CountryBox.SelectedItem = Countries.Label(id, L10n.Chinese);
                if (painter == null) ArtistBox.SelectedIndex = 0;
                else ArtistBox.SelectedItem = painter;
                MapToggle.IsChecked = false;
                ShowAtlas();
                _ready = true;
                ApplyFilters();
            };
            Painters.Children.Add(link);
        }
        Entry(L10n.T("map.seeAll"), null);
        foreach (var group in painters) Entry(group.Key + "  ·  " + group.Count(), group.Key);
    }

    private static string? ArtistLabel(Artwork art) => L10n.Chinese ? art.ArtistZh ?? art.Artist : art.Artist;
}
