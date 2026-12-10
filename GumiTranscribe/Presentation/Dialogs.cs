using System.Windows;
using GumiTranscribe.Presentation.Controls;

namespace GumiTranscribe.Presentation;

/// <summary>Asks the user something in a window over the main one. A substitute stands in for it in tests.</summary>
public interface IDialogs
{
    /// <summary>Returns true when the user chose <paramref name="confirm"/>, false when they cancelled.</summary>
    bool Confirm(string message, string confirm);
}

public sealed class Dialogs : IDialogs
{
    public bool Confirm(string message, string confirm)
    {
        var owner = Application.Current?.MainWindow;
        var dialog = new ConfirmDialog(message, confirm);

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
}
