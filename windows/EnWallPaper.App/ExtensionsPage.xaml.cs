using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EnWallPaper.App;

public sealed partial class ExtensionsPage : Page
{
    private WallpaperController? _controller;
    public ExtensionsPage() { InitializeComponent(); }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        Heading.Text = L10n.T("extensions");
        Edition.Text = L10n.T("packEdition");
        Artist.Text = L10n.T("swiftGallery");
        Intro.Text = L10n.T("packIntro");
        Notice.Text = L10n.T("packNotice");
        SourcesLink.Content = L10n.T("packSources");
        RefreshAlbums();
    }

    private void RefreshAlbums()
    {
        if (_controller == null) return;
        var albums = SwiftAlbum.All;
        AlbumBox.Items.Clear();
        AlbumBox.Header = L10n.T("album");
        AlbumBox.Visibility = albums.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        ActionButton.Content = L10n.T(albums.Count == 0 ? "packInstall" : "packBrowse");
        foreach (var album in albums)
            AlbumBox.Items.Add(new ComboBoxItem { Content = album.Title, Tag = album.Id });
        var options = AlbumBox.Items.OfType<ComboBoxItem>();
        AlbumBox.SelectedItem = options.FirstOrDefault(item => Equals(item.Tag, _controller.Settings.Album))
            ?? options.FirstOrDefault(item => Equals(item.Tag, "1989tv")) ?? options.FirstOrDefault();
    }

    private async void OpenPack(object sender, RoutedEventArgs e)
    {
        if (_controller == null) return;
        if (SwiftAlbum.All.Count > 0)
        {
            if (AlbumBox.SelectedItem is not ComboBoxItem { Tag: string id }) return;
            await _controller.ChangeSettingsAsync(_controller.Settings with { Source = SourceID.Local, Album = id }, reloadSource: true);
            (Application.Current as App)?.Main?.BrowseAlbums();
            return;
        }
        ActionButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        ErrorText.Visibility = Visibility.Collapsed;
        try
        {
            await AlbumPack.DownloadAsync();
            RefreshAlbums();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or SourceException or HttpRequestException
            or OperationCanceledException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            ErrorText.Text = L10n.T("packError");
            ErrorText.Visibility = Visibility.Visible;
        }
        finally
        {
            ActionButton.IsEnabled = true;
            Progress.Visibility = Visibility.Collapsed;
        }
    }
}
