using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Interop.UIAutomationClient;

namespace GumikoTranscribe.Data;

/// <summary>
/// Reads the focused control through UI Automation, which Office, browsers, WPF, WinUI and classic edit
/// boxes expose. Custom-drawn apps expose nothing, and an app running as administrator can't be read from
/// this one.
/// </summary>
public sealed class FocusedText : IFocusedText
{
    private const int TextPatternId = 10014;
    private const int TextPattern2Id = 10024;
    private const int ValuePatternId = 10002;

    /// <summary>How long one call may wait for a slow or hung app before it gives up.</summary>
    private const uint TimeoutMs = 400;

    private readonly Lazy<IUIAutomation> _automation = new(Create);

    public TextContext? Read(PasteTarget target, int maxChars)
    {
        if (target.Window == 0 || !IsWindow(target.Window))
        {
            return null;
        }

        GetWindowThreadProcessId(target.Window, out var processId);
        var context = new TextContext(ProcessName(processId), WindowTitle(target.Window), null, TextSource.None);

        try
        {
            var element = _automation.Value.GetFocusedElement();

            // Focus may already have moved to another app, whose text isn't the context.
            if (element is null || element.CurrentProcessId != processId)
            {
                return context;
            }

            if (element.CurrentIsPassword != 0)
            {
                return context with { Source = TextSource.Password };
            }

            context = context with { Element = Describe(element) };

            return ReadText(element, maxChars) is ({ } text, var source)
                ? context with { TextBeforeCaret = text, Source = source }
                : context;
        }
        catch (COMException)
        {
            // The app timed out, closed, or refused the call.
            return context;
        }
    }

    /// <summary>The element's control type, class, name and whether it is read-only, such as "Edit class=ProseMirror editable".</summary>
    private static string Describe(IUIAutomationElement element)
    {
        var type = element.CurrentControlType switch
        {
            50004 => "Edit",
            50030 => "Document",
            50026 => "Group",
            50020 => "Text",
            var other => other.ToString(),
        };

        var editable = element.GetCurrentPattern(ValuePatternId) is IUIAutomationValuePattern { CurrentIsReadOnly: 0 }
            ? "editable"
            : "read-only";

        return $"{type} class={element.CurrentClassName} name=\"{element.CurrentName}\" {editable}";
    }

    private static (string? Text, TextSource Source) ReadText(IUIAutomationElement element, int maxChars)
    {
        if (element.GetCurrentPattern(TextPattern2Id) is IUIAutomationTextPattern2 pattern2)
        {
            var caret = pattern2.GetCaretRange(out _);

            if (caret is not null)
            {
                return (Before(caret, maxChars), TextSource.Caret);
            }
        }

        if (element.GetCurrentPattern(TextPatternId) is IUIAutomationTextPattern pattern)
        {
            var selection = pattern.GetSelection();

            if (selection is { Length: > 0 })
            {
                return (Before(selection.GetElement(0), maxChars), TextSource.Selection);
            }
        }

        if (element.GetCurrentPattern(ValuePatternId) is IUIAutomationValuePattern value)
        {
            var text = value.CurrentValue ?? "";

            return (Clean(text.Length > maxChars ? text[^maxChars..] : text), TextSource.Value);
        }

        return (null, TextSource.None);
    }

    /// <summary>The text from up to <paramref name="maxChars"/> characters before the range's start, to its start.</summary>
    private static string Before(IUIAutomationTextRange range, int maxChars)
    {
        var before = range.Clone();
        before.MoveEndpointByRange(TextPatternRangeEndpoint.TextPatternRangeEndpoint_End, range, TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start);
        before.MoveEndpointByUnit(TextPatternRangeEndpoint.TextPatternRangeEndpoint_Start, TextUnit.TextUnit_Character, -maxChars);
        var text = before.GetText(maxChars) ?? "";

        return Clean(text.Length > maxChars ? text[^maxChars..] : text);
    }

    /// <summary>
    /// Drops what UI Automation puts in for things that aren't text: U+FFFC for each image or button, and
    /// zero-width marks. The blank lines they leave are collapsed to at most one.
    /// </summary>
    internal static string Clean(string text)
    {
        var lines = new List<string>();

        foreach (var raw in text.ReplaceLineEndings("\n").Split('\n'))
        {
            var line = raw
                .Replace("\uFFFC", "")
                .Replace("\u200B", "")
                .Replace("\u200E", "")
                .Replace("\u200F", "")
                .Replace("\uFEFF", "")
                .Trim();

            // A line that held only markers is gone; a line that was blank to begin with is a paragraph break.
            if (line.Length == 0 && raw.Trim().Length > 0)
            {
                continue;
            }

            if (line.Length > 0 || (lines.Count > 0 && lines[^1].Length > 0))
            {
                lines.Add(line);
            }
        }

        return string.Join('\n', lines).Trim();
    }

    private static IUIAutomation Create()
    {
        var automation = new CUIAutomation8();
        automation.ConnectionTimeout = TimeoutMs;
        automation.TransactionTimeout = TimeoutMs;

        return automation;
    }

    private static string ProcessName(uint processId)
    {
        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            return "";
        }
    }

    private static string WindowTitle(nint window)
    {
        var title = new StringBuilder(256);
        GetWindowText(window, title, title.Capacity);

        return title.ToString();
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindow(nint window);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder text, int maxCount);
}
