@echo off
rem Rebuilds both programs with the C# compiler that ships with Windows. The mod is built into MyUsage.exe.
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
"%CSC%" /nologo /optimize /utf8output /codepage:65001 /target:winexe /win32icon:app.ico /resource:app.ico,app.ico /resource:mod\.claude-plugin\plugin.json,mod.plugin.json /resource:mod\hooks\hooks.json,mod.hooks.json /resource:mod\hooks\register.ts,mod.register.ts /out:MyUsage.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll src\App.cs src\Core.cs src\Render.cs src\Connect.cs src\Donate.cs src\Settings.cs src\SettingsForm.cs
"%CSC%" /nologo /optimize /codepage:65001 /target:exe /out:MyUsageStatus.exe /r:System.Web.Extensions.dll src\Status.cs src\Core.cs
if not "%~1"=="nopause" pause
