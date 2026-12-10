using GumiTranscribe.Data;

namespace GumiTranscribe.Controllers;

public sealed class HotKeyController(ISettingsStore settings, IKeyboardHook hook, IAppLog log) : IHotKeyController
{
    public event EventHandler? Changed;

    public Shortcut Default { get; } = ToShortcut(HotKey.Default);

    public Task<Shortcut> GetCurrentAsync() => Task.Run(() => ToShortcut(settings.Load().HotKey));

    public Task<bool> TrySetAsync(Shortcut shortcut)
    {
        if (!shortcut.IsValid)
        {
            return Task.FromResult(false);
        }

        return Task.Run(() =>
        {
            Save(hotKey => new HotKey((HotKeyModifiers)shortcut.Modifiers, shortcut.VirtualKey, hotKey.Consume));
            log.Write($"Hotkey set to {shortcut.Display}");

            return true;
        });
    }

    public Task<bool> GetConsumeAsync() => Task.Run(() => settings.Load().HotKey.Consume);

    public Task SetConsumeAsync(bool consume) => Task.Run(() =>
    {
        Save(hotKey => hotKey with { Consume = consume });
        log.Write(consume ? "The hotkey's key press is now kept from other apps" : "The hotkey's key press now also reaches other apps");
    });

    private void Save(Func<HotKey, HotKey> change)
    {
        var saved = settings.Update(current => current with { HotKey = change(current.HotKey) });

        hook.SetCombo(saved.HotKey);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Pause() => hook.Pause();

    public void Resume() => hook.Resume();

    internal static Shortcut ToShortcut(HotKey hotKey) => new((ShortcutModifiers)hotKey.Modifiers, hotKey.VirtualKey);
}
