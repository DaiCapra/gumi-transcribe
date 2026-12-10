using GumikoTranscribe.Controllers;

namespace GumikoTranscribe.Tests.Controllers;

public class ShortcutTests
{
    [Fact]
    public void Formats_Display()
    {
        var shortcut = new Shortcut(ShortcutModifiers.Ctrl | ShortcutModifiers.Alt, 0x20);

        Assert.Equal("Ctrl+Alt+Space", shortcut.Display);
    }

    [Fact]
    public void Shows_Unfinished_Combo()
    {
        Assert.Equal("Ctrl+…", new Shortcut(ShortcutModifiers.Ctrl, 0).Display);
    }

    [Fact]
    public void Shows_Digit_Key()
    {
        Assert.Equal("Win+5", new Shortcut(ShortcutModifiers.Win, 0x35).Display);
    }

    [Fact]
    public void Allows_Key_Alone()
    {
        Assert.True(new Shortcut(ShortcutModifiers.None, 0xE2).IsValid);
    }

    [Fact]
    public void Rejects_Missing_Key()
    {
        Assert.False(new Shortcut(ShortcutModifiers.Ctrl, 0).IsValid);
    }

    [Fact]
    public void Rejects_Modifier_Alone()
    {
        Assert.False(new Shortcut(ShortcutModifiers.Ctrl, 0x11).IsValid);
    }
}
