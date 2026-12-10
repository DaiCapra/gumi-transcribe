using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Presentation;

/// <summary>
/// The app's text in the current display language, for bindings that follow a change of language. XAML reads it
/// through <see cref="TextExtension"/>; code that builds text itself listens to <see cref="LanguageChanged"/>.
/// </summary>
public sealed class Translator : INotifyPropertyChanged
{
    public static Translator Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised on the UI thread after the display language changed, once bindings have the new text.</summary>
    public event EventHandler? LanguageChanged;

    /// <summary>The text named <paramref name="key"/> in Strings.resx, or the key when there is none.</summary>
    public string this[string key] => Strings.ResourceManager.GetString(key, Strings.Culture) ?? key;

    /// <summary>Shows every text in the display language just set. Call it on the UI thread.</summary>
    public void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(System.Windows.Data.Binding.IndexerName));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Binds a property to a text, such as nameof(Strings.Log_CopyAll), so it follows the language.</summary>
    public static void Bind(DependencyObject target, DependencyProperty property, string key) =>
        BindingOperations.SetBinding(target, property, Binding(key));

    internal static Binding Binding(string key) => new($"[{key}]") { Source = Instance, Mode = BindingMode.OneWay };
}
