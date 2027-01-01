<div align="center">

<img src="docs/img/portada.webp" alt="EITO RGB, software for the Attack Shark R82 HE keyboard" width="100%">

# EITO RGB

**Free, open source Windows software for the Attack Shark R82 HE magnetic keyboard:**<br>
**RGB lighting, Rapid Trigger, SnapKey, macros, Fn layer and profiles. No GearHub, no browser.**

[![Download](https://img.shields.io/github/v/release/eito-tv/eito-rgb?include_prereleases&label=Download&style=for-the-badge&color=ffcb47&labelColor=161b28)](https://github.com/eito-tv/eito-rgb/releases)
![Windows 11](https://img.shields.io/badge/Windows-11-4fd8ff?style=for-the-badge&labelColor=161b28)
![License MIT](https://img.shields.io/badge/License-MIT-5bd69b?style=for-the-badge&labelColor=161b28)
[![Tests](https://img.shields.io/github/actions/workflow/status/eito-tv/eito-rgb/pruebas.yml?branch=main&label=Tests&style=for-the-badge&labelColor=161b28)](https://github.com/eito-tv/eito-rgb/actions/workflows/pruebas.yml)

[Project page](https://eito-tv.github.io/eito-rgb/en/) · [Español](README.md) · **English**

</div>

This keyboard is set up from a website, [GearHub](https://qmk.top/v4/). It works, but it does not explain what anything does. EITO RGB does almost everything GearHub does in a Windows app, offline and in plain words: every key on the drawing shows how far you have to press it and what it does.

**The app is in Spanish only for now.** The layout is visual enough to follow, and an English translation is welcome.

<img src="docs/img/efecto.webp" alt="EITO RGB preview of the Wave effect: a rainbow crossing the 80 keys of the R82 HE" width="100%">

## Download

1. Get `EITO-RGB.exe` from [Releases](https://github.com/eito-tv/eito-rgb/releases). It is a single 52 MB file. No installer, no administrator rights.
2. Plug the keyboard in **with its cable** and close GearHub.
3. Open the file. Windows may say it does not recognise it, because the app is not signed: choose **More info**, then **Run anyway**. You can check its SHA256 or build it yourself.

To look around without a keyboard, run it with `--simulador`.

> [!IMPORTANT]
> **This is a beta.** It only writes to a wired Attack Shark R82 HE (USB `3151:502D`, ID `2844`, firmware `V0507`). With any other keyboard it stays an editor and sends nothing. Read [what has really been tested](#what-has-really-been-tested) before saving changes.

## What it does

<table>
<tr>
<td width="50%"><img src="docs/img/pulsacion.webp" alt="Per-key actuation, Rapid Trigger and SnapKey for the Attack Shark R82 HE"><p align="center"><b>Actuation.</b> Millimetres per key, Rapid Trigger and SnapKey, with drawings that show what each one does and four ready-made setups: two for gaming, Coding and Typing</p></td>
<td width="50%"><img src="docs/img/teclas.webp" alt="Remapping keys and the Fn layer"><p align="center"><b>Keys.</b> Remap any key, alone or with Fn: type @ with Fn + 2, any other symbol, shortcuts, mouse clicks, open a program or shut down the PC</p></td>
</tr>
<tr>
<td><img src="docs/img/disenos.webp" alt="Per-key colour editor"><p align="center"><b>Designs.</b> Brush, one-click zones and gradient backgrounds such as Aurora. Paint, your name and the background switch off separately. Stored in the keyboard as a still picture</p></td>
<td><img src="docs/img/movimiento.webp" alt="Live lighting with a flames effect"><p align="center"><b>Motion.</b> Forty-three live lights, with ready-made mixes such as Aurora or Sunset; eleven react to your typing. It can also follow your music or your screen</p></td>
</tr>
<tr>
<td><img src="docs/img/macros.webp" alt="A macro that repeats a key while you hold it"><p align="center"><b>Macros.</b> A key that repeats while you hold it, a text in one tap, or several keys you record and rearrange. Try them in the window before saving</p></td>
<td><img src="docs/img/programa.webp" alt="The whole EITO RGB window"><p align="center"><b>One window.</b> Type what you want to do and it takes you there. Plus the 18 built-in effects, 16 gradients, the five stored pictures, four profiles and polling rate, 125 to 8000 Hz</p></td>
</tr>
<tr>
<td><img src="docs/img/probar.webp" alt="Key tester for the Attack Shark R82 HE: held, tested and pending keys"><p align="center"><b>Key tester.</b> Which keys are down, which already answered and how many at once. It also times side switching, tapping speed and typing mistakes</p></td>
<td><img src="docs/img/perfiles.webp" alt="Profiles for gaming and for coding"><p align="center"><b>Profiles.</b> One for gaming and one for coding, prepared in one click</p></td>
</tr>
</table>

## It looks after your keyboard

- Picking or painting sends nothing to the keyboard, and saving always asks you first.
- The key tester listens only while you are on that tab. Eleven lights react to your typing. Only while one is on, the app looks at which R82 HE key you press to move the light, and forgets it within seconds. Nothing is stored or sent.
- Before the first change it copies the current state to your PC, and one button brings it back.
- It reads the keyboard again after writing. If something does not match it tells you and does not retry.
- It never touches the firmware or the calibration. The app only knows a closed list of commands.
- No accounts, ads, telemetry or network access. Nothing keeps running after you close it.

SnapKey and macros may break the rules of a game. [Counter-Strike 2 bans](https://www.pcgamer.com/games/fps/valve-says-weve-decided-to-draw-a-clear-line-and-bans-snap-tap-keyboard-automation-from-counter-strike-2) Snap Tap style keys on its official servers.

## What has really been tested

| | On a real R82 HE | On the simulated keyboard |
|---|:---:|:---:|
| Reading everything the keyboard stores | Yes | Yes |
| Built-in effects and Music | Yes | Yes |
| Saving a design and going back | Yes | Yes |
| Actuation distance per key | Yes | Yes |
| Motion, Screen, SnapKey, tap-and-hold keys | Not yet | Yes |
| Fn layer, macros, profiles, polling rate | Not yet | Yes |
| Opening programs, sleep and shutdown from a key | Not yet | Yes |

If you own this keyboard, [telling me what worked](https://github.com/eito-tv/eito-rgb/issues/new/choose) is the best way to help.

## Questions

**Does it work with other keyboards?** Not today. Many magnetic keyboards share the RY5088 chip and speak almost the same protocol, but details change per model. For MonsGeek and Akko see [monsgeek-akko-linux](https://github.com/echtzeit-solutions/monsgeek-akko-linux).

**Can some keys stay still while the rest are animated?** Not on this model: its firmware has no command for it.

**Is it official?** No. It is a personal project, not related to Attack Shark or GearHub.

## If you design keyboards or their software

The hardware is great. The software is missing things that are not that hard, and I would love to see them copied:

1. **Explain each setting where it is used**, in one sentence with one tip.
2. **Show the value on every key.** You see what you changed at a glance.
3. **Back up before the first change and offer a way back.** People experiment when they are not afraid.
4. **Correct the colours.** LEDs read the number as an amount of light and screens do not, so red turns pink. [It is one formula](Protocolo.md#color-y-luz).
5. **Offer a per-key lighting command that is not written to flash**, or support [Windows Dynamic Lighting](https://learn.microsoft.com/windows-hardware/design/component-guidelines/dynamic-lighting-devices).
6. **Publish the firmware of every model**, so a failed update can be recovered.
7. **Work offline.**

What I learned about the protocol is in [Protocolo.md](Protocolo.md), in Spanish, with what is confirmed and what is inferred.

## Build

With the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\windows\Compilar.ps1
```

The app ends up in `dist`. C#, WinForms and WebView2, with a plain HTML, CSS and JavaScript interface.

## License

Code under the [MIT license](LICENSE). The EITO name and logo are not included. Third-party notices are in [AVISOS-DE-TERCEROS.txt](AVISOS-DE-TERCEROS.txt). All trademarks belong to their owners.

Made by [Eito](https://eito-tv.github.io/).
