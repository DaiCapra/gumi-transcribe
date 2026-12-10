using System.Windows.Markup;

namespace GumikoTranscribe.Presentation;

/// <summary>
/// <c>{loc:Text Key}</c> in XAML: the text named Key in Strings.resx, which changes with the display language.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TextExtension : MarkupExtension
{
    public TextExtension()
    {
    }

    public TextExtension(string key)
    {
        Key = key;
    }

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Translator.Binding(Key).ProvideValue(serviceProvider);
}
