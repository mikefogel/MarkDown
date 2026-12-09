using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace MarkDownViewer;

/// <summary>Lesezeichen setzen oder bearbeiten: Notiz eingeben, speichern oder (bei einem vorhandenen) entfernen.</summary>
public sealed class BookmarkDialog : Window
{
    public enum Choice { Cancel, Save, Remove }

    private readonly TextBox _note;
    public Choice Result { get; private set; } = Choice.Cancel;
    public string Note => _note.Text?.Trim() ?? "";

    public BookmarkDialog(string label, string note, bool existing)
    {
        Title = existing ? "Lesezeichen bearbeiten" : "Lesezeichen setzen";
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _note = new TextBox { Text = note, PlaceholderText = "Notiz (optional)", MinWidth = 420, AcceptsReturn = false };
        _note.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Finish(Choice.Save); } else if (e.Key == Key.Escape) { e.Handled = true; Finish(Choice.Cancel); } };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
        var cancel = new Button { Content = "Abbrechen" }; cancel.Click += (_, _) => Finish(Choice.Cancel);
        buttons.Children.Add(cancel);
        if (existing)
        {
            var rm = new Button { Content = "Lesezeichen entfernen" }; rm.Click += (_, _) => Finish(Choice.Remove);
            buttons.Children.Add(rm);
        }
        var ok = new Button { Content = "Speichern", IsDefault = true }; ok.Classes.Add("accent"); ok.Click += (_, _) => Finish(Choice.Save);
        buttons.Children.Add(ok);

        Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 12,
            Children = { new TextBlock { Text = label, FontWeight = Avalonia.Media.FontWeight.SemiBold, TextWrapping = Avalonia.Media.TextWrapping.Wrap, MaxWidth = 460 }, _note, buttons }
        };
        Opened += (_, _) => { _note.Focus(); _note.SelectAll(); };
    }

    private void Finish(Choice c) { Result = c; Close(); }
}
