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
        PackClass.Text = L10n.T("packClass");
        ToolClass.Text = L10n.T("toolClass");
        Studio.Text = L10n.T("studio");
        StudioIntro.Text = L10n.T("studioIntro");
        StudioGuide.Text = L10n.T("studioGuide");
        Examples.Header = L10n.T("promptTitle");
        Prompts.Items.Clear();
        foreach (var (title, key) in new[] { ("snowTitle", "snowPrompt"), ("coastTitle", "studioPrompt"), ("editTitle", "editPrompt") })
            Prompts.Items.Add(new ComboBoxItem { Content = L10n.T(title), Tag = key });
        Prompts.SelectedIndex = 0;
        FolderButton.Content = L10n.T("openStudio");
        SkillLink.Content = L10n.T("studioDocs");
        SectionsList.Children.Clear();
        foreach (var section in LocalSection.Catalog.Sections)
        {
            var button = new Button { Content = $"{section.Title}  ·  {section.Works.Length}" };
            button.Click += async (_, _) => await BrowseAsync(section.Id);
            SectionsList.Children.Add(button);
        }
        if (LocalSection.Catalog.Rejected.Length > 0)
            StudioError.Text = L10n.T("studioError") + "\n" + L10n.T("studioSkipped") + " · " + string.Join(", ", LocalSection.Catalog.Rejected);
        Heading.Text = L10n.T("extensions");
        Edition.Text = L10n.T("packEdition");
        Artist.Text = L10n.T("swiftGallery");
        Intro.Text = L10n.T("packIntro");
        Notice.Text = L10n.T("packNotice");
        SourcesLink.Content = L10n.T("packSources");
        RefreshAlbums();
    }

    private void ChoosePrompt(object sender, SelectionChangedEventArgs e)
    {
        if (Prompts.SelectedItem is not ComboBoxItem { Tag: string key }) return;
        PromptText.Text = L10n.T(key);
        CopyPrompt.Content = L10n.T("copyStudio");
    }

    private void CopyInstructions(object sender, RoutedEventArgs e)
    {
        var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
        data.SetText(PromptText.Text + "\n" + L10n.T("promptTail") + "\n" + SkillLink.NavigateUri + "\n" + LocalSection.Root);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
        CopyPrompt.Content = L10n.T("copiedStudio");
    }

    private async void OpenFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(LocalSection.Root);
            if (!await Windows.System.Launcher.LaunchFolderPathAsync(LocalSection.Root))
                StudioError.Text = L10n.T("studioError");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Runtime.InteropServices.COMException)
        {
            StudioError.Text = L10n.T("studioError");
        }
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

    private async Task BrowseAsync(string id)
    {
        if (_controller == null) return;
        await _controller.ChangeSettingsAsync(_controller.Settings with { Source = SourceID.Local, Album = id }, reloadSource: true);
        (Application.Current as App)?.Main?.BrowseAlbums();
    }

    private async void OpenPack(object sender, RoutedEventArgs e)
    {
        if (_controller == null) return;
        if (SwiftAlbum.All.Count > 0)
        {
            if (AlbumBox.SelectedItem is not ComboBoxItem { Tag: string id }) return;
            await BrowseAsync(id);
            return;
        }
        ActionButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        ErrorText.Visibility = Visibility.Collapsed;
        try
        {
            await AlbumPack.DownloadAsync();
            RefreshAlbums();
            (Application.Current as App)?.Main?.RefreshSections();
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
