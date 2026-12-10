# After changing code

A running copy keeps the old build, so after any change to the app:

1. Kill the running app: `taskkill /F /IM GumikoTranscribe.exe` (ignore "not found").
2. Rebuild: `dotnet build GumikoTranscribe/GumikoTranscribe.csproj -c Release`
3. Start it again: `start "" GumikoTranscribe/bin/Release/net10.0-windows/GumikoTranscribe.exe`
4. Check it is still running a few seconds later, and that `%LOCALAPPDATA%\GumikoTranscribe\logs\crash.log` has no new entry.

# Layers

The app is one project split into three folders, each its own namespace:

- `Data`: storage and outside-world access (settings, files, audio devices, speech models). Depends on nothing else in the app.
- `Controllers`: application logic. Depends on `Data` only.
- `Presentation`: windows, views and themes. Depends on `Controllers`, never on `Data` directly.

Each layer registers its own services in its `<Layer>Services.cs`. `App` and `ServiceCollectionExtensions` at the root only wire the layers together.

# Reference

- `docs/handy.md`: notes on [Handy](https://github.com/cjpais/Handy), a similar open-source app we borrow ideas from. Add to it when you look something up there.

# Tests

- Name tests in Train_Case: capitalized words joined by underscores, e.g. `Registers_Main_Window`.
- Keep names very short, about two to four words. Say what happens, not how: no method names, no `Should`, no `When_X_Then_Y` chains.
- Keep test bodies short and simple: one behavior per test, a few lines of setup, plain asserts.

# Issues

Give every new issue labels when you create it. Run `gh label list` first and pick from what is there; don't make new labels.

- One type: `bug` for something that's broken or wrong, `enhancement` for a new feature or an improvement, `documentation` when only the docs need to change.
- A slowdown is a `bug` when something got slower, and an `enhancement` when it makes something faster.
- Add `accessibility` too when it affects people using a screen reader, the keyboard only, or other assistive tools.

Title the issue with what goes wrong or what is wanted, not with the fix.

# Pull requests

Keep the description short: what changed and why, how it was tested, and what it still can't do.
