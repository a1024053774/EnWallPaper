using EnWallPaper.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Navigation;

namespace EnWallPaper.App;

public sealed partial class SettingsPage : Page
{
    private WallpaperController? _controller;
    private bool _loading;

    public SettingsPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _controller = (WallpaperController)e.Parameter;
        _loading = true;
        FillEnums(SourceCombo, Enum.GetValues<SourceID>());
        FillEnums(FitCombo, Enum.GetValues<FitMode>());
        FillEnums(LightingCombo, Enum.GetValues<Lighting>());
        FillEnums(CaptionCombo, Enum.GetValues<CaptionPosition>());
        FillEnums(IntervalCombo, Enum.GetValues<ChangeInterval>());
        FillWalls(LightWallCombo);
        FillWalls(DarkWallCombo);
        var s = _controller.Settings;
        SelectTag(SourceCombo, s.Source);
        SelectTag(FitCombo, s.Fit);
        SelectTag(LightWallCombo, s.LightWall);
        SelectTag(DarkWallCombo, s.DarkWall);
        SelectTag(LightingCombo, s.Lighting);
        SelectTag(CaptionCombo, s.CaptionPosition);
        ScaleSlider.Value = Math.Clamp(s.Scale, .7, 1.4);
        SelectTag(IntervalCombo, s.Interval);
        StartupToggle.IsOn = WindowsIntegration.LaunchAtLogin();
        SaveFolderBox.Text = s.SaveFolder;
        _loading = false;
    }

    private static void SelectTag(ComboBox box, object? value)
    {
        box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, value)) ?? box.Items.FirstOrDefault();
    }

    private static void FillEnums<T>(ComboBox box, T[] values) where T : struct
    {
        box.Items.Clear();
        foreach (var v in values) box.Items.Add(new ComboBoxItem { Content = v.ToString(), Tag = v });
    }

    private static void FillWalls(ComboBox box)
    {
        box.Items.Clear();
        box.Items.Add(new ComboBoxItem { Content = "Auto", Tag = null });
        foreach (var style in Enum.GetValues<GalleryStyle>()) box.Items.Add(new ComboBoxItem { Content = style.ToString(), Tag = style });
    }

    private async void SettingChanged(object sender, SelectionChangedEventArgs e) => await Save();
    private async void ScaleChanged(object sender, RangeBaseValueChangedEventArgs e) => await Save();

    private async Task Save()
    {
        if (_loading || _controller == null) return;
        static T EnumValue<T>(ComboBox box, T fallback) where T : struct => box.SelectedItem is ComboBoxItem { Tag: T v } ? v : fallback;
        static GalleryStyle? WallValue(ComboBox box) => box.SelectedItem is ComboBoxItem { Tag: GalleryStyle v } ? v : null;
        var old = _controller.Settings;
        var next = old with
        {
            Source = EnumValue(SourceCombo, old.Source),
            Fit = EnumValue(FitCombo, old.Fit),
            LightWall = WallValue(LightWallCombo),
            DarkWall = WallValue(DarkWallCombo),
            Lighting = EnumValue(LightingCombo, old.Lighting),
            CaptionPosition = EnumValue(CaptionCombo, old.CaptionPosition),
            Scale = Math.Round(ScaleSlider.Value, 2),
            Interval = EnumValue(IntervalCombo, old.Interval),
        };
        await _controller.ChangeSettingsAsync(next, reloadSource: next.Source != old.Source);
        (Application.Current as App)?.Main?.SettingsChanged();
    }

    private void StartupToggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        WindowsIntegration.SetLaunchAtLogin(StartupToggle.IsOn);
    }

    private async void SaveFolderChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || _controller == null || string.IsNullOrWhiteSpace(SaveFolderBox.Text)) return;
        await _controller.ChangeSettingsAsync(_controller.Settings with { SaveFolder = SaveFolderBox.Text.Trim() });
    }

    private async void ApplyClicked(object sender, RoutedEventArgs e)
    {
        if ((Application.Current as App)?.Main is { } main) await main.ApplyArtworkAsync();
    }
}
