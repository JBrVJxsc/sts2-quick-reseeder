# Quick Reseed

A Slay the Spire 2 mod that adds two buttons to the in-run pause menu, right above Give Up:

- **Reseed** (换种子重开): start over with the **same character, game mode, ascension and custom modifiers** on a
  **new random seed**.
- **Replay Seed** (同种子重开): start the **same run again from the beginning**, on the same seed.

Each asks for one confirmation, then throws away the current run and starts the new one.

## Behaviour

| Run type | Available | Carried over |
|---|---|---|
| Standard | yes | character, ascension |
| Custom | yes | character, ascension, modifiers |
| Blitz | yes | character, ascension |
| Dread | yes | character, rotating-character choice (ascension is fixed by the mode) |
| Daily | **disabled** | — a daily is defined by its seed and its leaderboard; a restarted copy wouldn't count on it |
| Multiplayer | **disabled** | — |

**Reseed** rolls everything else fresh from the new seed: acts (rolled the same way the game does on embark),
deck, relics, gold and map. If the run began as "Random character", the character it rolled is kept.

**Replay Seed** reproduces the run exactly. The seed alone is not enough. `ActModel.GetRandomList` rolls acts
against current progress, and force-picks any act that was still undiscovered when the run began. Card and relic
pools come from the unlock state, which may have grown during the run. So Replay Seed reuses the run's original
seed (`RunRngSet.StringSeed`), its original act list, and the player's run-start `UnlockState` snapshot, which the
game keeps on the player for the whole run.

Either way, the abandoned run is not recorded as a loss or added to run history, and it doesn't break a win
streak.

## Languages

All 17 languages the game ships are supported. The button, title and body text are in `src/Strings.cs`. The word
for "seed" matches the game's own translation in each language. The character name, mode name and Yes/No buttons
come from the game's own localization, so they match the rest of the UI exactly. Changing language in Settings
mid-run takes effect the next time the pause menu opens.

The non-English text is machine-assisted. Corrections from native speakers are welcome. The tests keep every
language's placeholders in sync.

## Game versions

One DLL supports both the public and public-beta Steam branches:

- No dependency on BaseLib or any other mod.
- Game methods whose signatures vary between builds are resolved at runtime and called with arguments matched by
  parameter name (`src/Compat.cs`).
- Each Harmony patch is a guarded shell around a `[NoInlining]` worker. If a build is missing a member the mod
  uses, the error is caught and logged, the buttons stay disabled, and the vanilla pause menu keeps working.

## Building

The build needs three assemblies from your game install. They are the game's own files, so they aren't in this
repo:

```
<Steam>/steamapps/common/Slay the Spire 2/data_sts2_<platform>/
    sts2.dll  GodotSharp.dll  0Harmony.dll
```

Copy them into `./lib/` (gitignored) or point the build at the folder:

```sh
dotnet build -c Release -p:Sts2DataDir="/path/to/data_sts2_<platform>"
```

You need the .NET 9 SDK.

## Installing

Copy the `QuickReseed` folder (`QuickReseed.dll` + `QuickReseed.json`) into
`<Steam>/steamapps/common/Slay the Spire 2/mods/` and restart the game, or subscribe on the Steam Workshop.

Scripts:

- `./package.sh`: clean build, run the tests, then stage `dist/QuickReseed/` and `dist/QuickReseed-<version>.zip`.
- `./deploy.sh`: build and copy to a Steam Deck over SSH (`DECK=deck@<host>`, default `deck@steamdeck.local`).
- `workshop/publish.sh`: upload `dist/QuickReseed` to the Workshop with SteamCMD.

To check it loaded, look for `[QuickReseed] Initialized` in the game log. Every restart logs the seed and acts it
used: `[QuickReseed] Reseeding: ... acts=... seed=...` or `[QuickReseed] Replaying seed: ... acts=... seed=...`.

## Tests

```sh
cd tests && dotnet test
```

These cover the string table: every language has every key, no blank entries, and each body has exactly `{0}` and
`{1}` and formats without throwing. The rest of the mod drives live Godot nodes and is tested in-game.

## License

MIT. See `LICENSE`. Not affiliated with Mega Crit.
