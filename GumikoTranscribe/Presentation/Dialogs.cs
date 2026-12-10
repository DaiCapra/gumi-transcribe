using System.Windows;
using GumikoTranscribe.Controllers;
using GumikoTranscribe.Presentation.Controls;

namespace GumikoTranscribe.Presentation;

/// <summary>Asks the user something in a window over the main one. A substitute stands in for it in tests.</summary>
public interface IDialogs
{
    /// <summary>
    /// Returns true when the user chose <paramref name="confirm"/>, false when they cancelled. The cancel
    /// button says <paramref name="cancel"/>, or Cancel when it is null.
    /// </summary>
    bool Confirm(string message, string confirm, string? cancel = null);

    /// <summary>Asks for a WAV file. Returns its path, or null when the user cancelled.</summary>
    string? PickSoundFile();
}

public sealed class Dialogs : IDialogs
{
    public bool Confirm(string message, string confirm, string? cancel = null)
    {
        var owner = Application.Current?.MainWindow;
        var dialog = new ConfirmDialog(message, confirm, cancel);

        if (owner is { IsVisible: true })
        {
            dialog.Owner = owner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        return dialog.ShowDialog() == true;
    }

    public string? PickSoundFile()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = $"{Strings.Sounds_FileType}|*.wav",
            Title = Strings.Sounds_ChooseTitle,
        };

        return dialog.ShowDialog(Application.Current?.MainWindow) == true ? dialog.FileName : null;
    }
}
