MYUSAGE - a usage notch for the right edge of your Windows screen

NEEDS
  Windows 10 or 11 (64-bit). Claude Code. Nothing else to install.
  The two limits need a Pro or Max plan. Everything else works without one.

START
  1. Run MyUsageSetup.exe and follow the steps. It installs into C:\Program Files\MyUsage
     and asks whether it should start with Windows.
  2. A small strip (light on dark backgrounds, dark on light ones) appears on the right edge
     (and an icon in the system tray). Rest the mouse on it and three tiles slide out. Click a tile
     for its card. Esc or moving away hides it.
  3. Right-click a tile or the tray icon: "Connect to Claude Code". Restart Claude Code sessions
     that are open. Your limits appear after Claude's next reply.
  To change the start-with-Windows choice, run the setup again.

SETTINGS
  Tray icon, Settings (or double-click it): transparency of the cards and of the strip, and extra
  info to show. Model and project figures come from the logs Claude Code still has.

WHERE THE NUMBERS COME FROM
  Tokens, streaks, sessions: the logs in %USERPROFILE%\.claude\projects.
  Current session and All models limits: Claude Code itself, after each of Claude's replies.
  Use of claude.ai or the Claude app chats is not counted in the tokens. It does count
  against your limits, which update the next time Claude Code replies.
  The app and the mod make no network connections and read no login token.
  "Donate" opens a web page in your browser, only when you click it.

WHAT "CONNECT" CHANGES
  - Adds a small Claude Code mod in %USERPROFILE%\.claude\skills\myusage. It saves the two limits to
    %LOCALAPPDATA%\MyUsage\limits.json. It works in the Claude desktop app and in a terminal.
  - If you have no status line yet: copies MyUsageStatus.exe to %LOCALAPPDATA%\MyUsage and adds a
    "statusLine" entry to %USERPROFILE%\.claude\settings.json (a copy of the old file is kept next
    to it). This is for Claude Code versions that don't run mods. Your own status line is left alone.
  "Disconnect" removes both again.

REMOVE
  Windows Settings, Apps, Installed apps, MyUsage, Uninstall. That also disconnects it from
  Claude Code. Saved history stays in %LOCALAPPDATA%\MyUsage.

MyUsage is an independent project, not made or endorsed by Anthropic.
