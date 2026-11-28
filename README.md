# MixerSpeed v2.0.0 — by Kisoon

Faster (or slower) mixing for the Mixing Station and Mixing Station Mk2 in Schedule I (IL2CPP, MelonLoader).
One setting covers both mixer types. Nothing else in the game is affected.

## Install
Download `MixerSpeed.dll` from the Releases page and put it in your Mods folder. Requires MelonLoader 0.7+ on the IL2CPP (default) branch of Schedule I. No other mods needed; Mod Manager & Phone App is optional (gives in-game controls).

## Settings
Shown as proper controls in **Mod Manager & Phone App** (category "MixerSpeed"), or edit
`UserData\MelonPreferences.cfg` with the game closed:

```toml
[MixerSpeed]
Enabled = true
MixTime = 0.5
```

| MixTime | Effect |
|---------|--------|
| `1`    | normal speed |
| `0.5`  | half the time |
| `0.25` | a quarter of the time |
| `0`    | instant (done on the next in-game minute, about 1 second) |
| up to `10` | slower than normal |

Changes made in the phone app apply straight away, including to batches already running.
Sped-up batches take about one extra in-game minute, because the game always takes the final step itself.
The Mk2's screen still counts from the normal time (e.g. down 2 per minute at 0.5); the batch finishes at your chosen speed.

Upgrading from v1.x: your `MixerSpeed.json` value is imported once (Mk1 value), and the file is renamed to `MixerSpeed.json.imported`.
Single-player.

## Build from source
`dotnet build -c Release`. References are read from your MelonLoader folder (default: the Gale profile at
`%APPDATA%\com.kesomannen.gale\schedule-i\profiles\Default\MelonLoader`); override with
`-p:MelonLoaderDir="C:\path\to\MelonLoader"`.

## Licence
Copyright (C) 2026 Kisoon.

MixerSpeed is free software: you can redistribute it and/or modify it under the terms of the
GNU General Public License as published by the Free Software Foundation, either version 3
of the License, or (at your option) any later version. See [LICENSE](LICENSE).

Schedule I, MelonLoader and the game's assemblies are not part of this project and are not
included in this repository.

A.I Disclosure

I didnt write this mod, i prompted claude to make it for me.
