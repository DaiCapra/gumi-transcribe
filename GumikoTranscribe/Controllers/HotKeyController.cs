using GumikoTranscribe.Data;

namespace GumikoTranscribe.Controllers;

public sealed class HotKeyController : IHotKeyController
{
    private readonly ISettingsStore _settings;
    private readonly IKeyboardHook _hook;
    private readonly IAppLog _log;
    private readonly object _lock = new();
    private HotKey _applied;

    public HotKeyController(ISettingsStore settings, IKeyboardHook hook, IAppLog log)
    {
        _settings = settings;
        _hook = hook;
        _log = log;

        _applied = settings.Load().HotKey;

        // Picks up a combination saved elsewhere, such as by resetting all settings.
        settings.Changed += saved => Apply(saved.HotKey);
    }

    public event EventHandler? Changed;

    public Shortcut Default { get; } = ToShortcut(HotKey.Default);

    public Task<Shortcut> GetCurrentAsync() => Task.Run(() => ToShortcut(_settings.Load().HotKey));

    public Task<bool> TrySetAsync(Shortcut shortcut)
    {
        if (!shortcut.IsValid)
        {
            return Task.FromResult(false);
        }

        return Task.Run(() =>
        {
            Save(hotKey => new HotKey((HotKeyModifiers)shortcut.Modifiers, shortcut.VirtualKey, hotKey.Consume));
            _log.Write($"Hotkey set to {shortcut.Display}");

            return true;
        });
    }

    public Task<bool> GetConsumeAsync() => Task.Run(() => _settings.Load().HotKey.Consume);

    public Task SetConsumeAsync(bool consume) => Task.Run(() =>
    {
        Save(hotKey => hotKey with { Consume = consume });
        _log.Write(consume ? "The hotkey's key press is now kept from other apps" : "The hotkey's key press now also reaches other apps");
    });

    public void Pause() => _hook.Pause();

    public void Resume() => _hook.Resume();

    private static Shortcut ToShortcut(HotKey hotKey) => new((ShortcutModifiers)hotKey.Modifiers, hotKey.VirtualKey);

    private void Save(Func<HotKey, HotKey> change)
    {
        var saved = _settings.Update(current => current with { HotKey = change(current.HotKey) });

        Apply(saved.HotKey);
    }

    private void Apply(HotKey hotKey)
    {
        lock (_lock)
        {
            if (hotKey == _applied)
            {
                return;
            }

            _applied = hotKey;
        }

        _hook.SetCombo(hotKey);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
