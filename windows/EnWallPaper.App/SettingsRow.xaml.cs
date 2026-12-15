using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EnWallPaper.App;

public sealed class SettingsRow : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(SettingsRow), new PropertyMetadata(""));
    public static readonly DependencyProperty NoteProperty = DependencyProperty.Register(nameof(Note), typeof(string), typeof(SettingsRow), new PropertyMetadata(""));
    public static readonly DependencyProperty TitleKeyProperty = DependencyProperty.Register(nameof(TitleKey), typeof(string), typeof(SettingsRow), new PropertyMetadata("", OnTitleKeyChanged));
    public static readonly DependencyProperty NoteKeyProperty = DependencyProperty.Register(nameof(NoteKey), typeof(string), typeof(SettingsRow), new PropertyMetadata("", OnNoteKeyChanged));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Note
    {
        get => (string)GetValue(NoteProperty);
        set => SetValue(NoteProperty, value);
    }

    public string TitleKey
    {
        get => (string)GetValue(TitleKeyProperty);
        set => SetValue(TitleKeyProperty, value);
    }

    public string NoteKey
    {
        get => (string)GetValue(NoteKeyProperty);
        set => SetValue(NoteKeyProperty, value);
    }

    private static void OnTitleKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SettingsRow row && e.NewValue is string key && key.Length > 0) row.Title = L10n.T(key);
    }

    private static void OnNoteKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SettingsRow row && e.NewValue is string key && key.Length > 0) row.Note = L10n.T(key);
    }

    public SettingsRow()
    {
        DefaultStyleKey = typeof(SettingsRow);
    }
}
