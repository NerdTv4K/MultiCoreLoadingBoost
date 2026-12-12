# Multi-Core Loading Boost (Cities: Skylines)

Source code of **[Multi-Core Loading Boost](https://steamcommunity.com/sharedfiles/filedetails/?id=3851071811)**, a Cities: Skylines mod by NerdTV4K.

> The code is published so you can see exactly what the mod does. See [LICENSE](LICENSE) â€“ reading, building for yourself and reporting bugs is welcome; re-uploading the mod or reusing the code requires permission.

## What it does

Big cities load faster by using many CPU cores, and the loaded city is bit-for-bit identical to loading without the mod. Made to work together with Loading Screen Mod Revisited (it speeds up the game's own loading steps, LSMR loads assets).

- **Terrain** (`Teren.cs`, `Rownolegle.cs`) – the game fits the terrain in 81 map squares one by one on one thread; the mod computes them on several cores and commits the results in exactly the game's order.
- **Progress panel and timings** (`Okienko.cs`, `Etap.cs`, `Krok.cs`, `Profil.cs`) – shows what the game is doing on the loading screen and how long each step took.
- **Slow-mod report** (`Mody.cs`) – measures how long each mod takes when the game starts them at the end of loading and shows the slowest ones.

The mod only applies Harmony patches in memory while the game runs. Nothing is saved into your city and game files are never changed. Every part can be switched off in Options, and if another mod patches the same methods, that part turns itself off and the game's own code runs (the reason is written to `output_log.txt`).

## Repository layout

| Folder | Contents |
|---|---|
| `mod/` | The mod itself |
| `shared/` | Welcome/update window shared by all NerdTV mods |

Comments and identifiers are mostly in Polish.

## Building

Requirements: .NET SDK (6 or newer) and Cities: Skylines.

```
dotnet build mod -c Release -p:SteamLibrary="D:\SteamLibrary\steamapps"
```

`SteamLibrary` defaults to `C:\Program Files (x86)\Steam\steamapps` (see `Directory.Build.props`). Built files go to `wydanie/`: copy `Wczytywanie.dll` and `CitiesHarmony.API.dll` into a folder in `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods\` to test locally (disable the Workshop version first).

## Reporting bugs

Open an issue here, comment on the Workshop page or write on [Discord](https://discord.gg/WgwxpsVKrb). Please include what happened, your list of enabled mods and `output_log.txt` from `Cities_Data`.

## Support

The mod is and will stay completely free. If you like it and want to support further development:

[![Buy Me a Coffee](assets/bmc_srodek.png)](https://buymeacoffee.com/NerdTV) (card, Apple/Google Pay)

[![Donate via Tipply](assets/tipply_en_c.png)](https://tipply.pl/@NerdowniaTV) (BLIK, Polish bank transfer)