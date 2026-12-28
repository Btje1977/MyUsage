# MyUsage

**See your Claude Code 5-hour and weekly limits on your Windows desktop.** MyUsage is a small strip on the right edge of your screen. Rest the mouse on it to see how much of your plan limits you have used, when they reset, your tokens per day, and your streak.

![The three MyUsage cards: streak, last 30 days, and today with the 5-hour and weekly limits](docs/screenshot.png)

<sub>Example data. The three cards are shown side by side here; in the app you open one at a time.</sub>

[![Support me on Ko-fi](https://img.shields.io/badge/Support_me_on-Ko--fi-72a4f2?logo=kofi&logoColor=white)](https://ko-fi.com/btje1977)

## Install

1. Download `MyUsageSetup.exe` from the [latest release](../../releases/latest) and run it.
2. Right-click the MyUsage icon in the system tray and choose **Connect to Claude Code**.
3. Restart any Claude Code sessions that are open. Your limits appear after Claude's next reply.

The setup is not code-signed, so Windows SmartScreen may warn about it. If you prefer, build it yourself from the source below.

**You need:** Windows 10 or 11 (64-bit) and Claude Code. The two limits need a Pro or Max plan; everything else works without one.

## What it does on your PC

- **Reads** the Claude Code logs in `%USERPROFILE%\.claude\projects` to count tokens, and the brightness of the screen next to the strip to pick a light or dark strip.
- **Connect** adds a small [Claude Code mod](mod/hooks/register.ts) in `%USERPROFILE%\.claude\skills\myusage`. It saves your two limits to `%LOCALAPPDATA%\MyUsage\limits.json`. If you have no status line yet, it also adds one, for Claude Code versions that don't run mods. **Disconnect** removes both.
- **No network connections, and no login tokens read.** The Donate button opens a page in your browser, only when you click it.

More in [README.txt](README.txt).

## Build

Run `build.cmd`. It uses the C# compiler that ships with Windows. For the setup program, install [NSIS 3](https://nsis.sourceforge.io/) and run `makensis installer.nsi`.

## Donate

MyUsage is free. If you like it, you can support it on Ko-fi:

[![Support me on Ko-fi](https://img.shields.io/badge/Support_me_on-Ko--fi-72a4f2?logo=kofi&logoColor=white)](https://ko-fi.com/btje1977)

---

[MIT license](LICENSE). MyUsage is an independent project, not made or endorsed by Anthropic.
