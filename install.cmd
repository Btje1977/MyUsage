@echo off
rem Installs MyUsage into Program Files. Asks for administrator rights once.
if "%~1"=="elevated" goto copyfiles

set "STARTUP=no"
choice /c YN /m "Start MyUsage automatically when Windows starts"
if errorlevel 2 goto elevate
if errorlevel 1 set "STARTUP=yes"

:elevate
set "SELF=%~f0"
powershell -NoProfile -Command "try { $p = Start-Process -FilePath $env:SELF -ArgumentList 'elevated' -Verb RunAs -Wait -PassThru; exit $p.ExitCode } catch { exit 1 }"
if errorlevel 1 goto failed

rem Done without administrator rights, so the setting lands in your own account.
set "KEY=HKCU\Software\Microsoft\Windows\CurrentVersion\Run"
if "%STARTUP%"=="yes" (
  reg add "%KEY%" /v MyUsage /t REG_SZ /d "\"%ProgramFiles%\MyUsage\MyUsage.exe\"" /f >nul || goto failed
) else (
  reg delete "%KEY%" /v MyUsage /f >nul 2>&1
)
rem Starting it through Explorer keeps the app itself without administrator rights.
explorer.exe "%ProgramFiles%\MyUsage\MyUsage.exe"
echo Installed in %ProgramFiles%\MyUsage. Start with Windows: %STARTUP%
timeout /t 5 >nul
exit /b 0

:copyfiles
set "DEST=%ProgramFiles%\MyUsage"
taskkill /im MyUsage.exe /f >nul 2>&1
timeout /t 2 /nobreak >nul
if not exist "%DEST%" mkdir "%DEST%"
for %%F in (MyUsage.exe MyUsageStatus.exe README.txt uninstall.cmd) do (
  copy /y "%~dp0%%F" "%DEST%\" >nul || goto failed
)
powershell -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut($env:ProgramData+'\Microsoft\Windows\Start Menu\Programs\MyUsage.lnk'); $s.TargetPath=$env:ProgramFiles+'\MyUsage\MyUsage.exe'; $s.Save()"
exit 0

:failed
echo Installation failed.
pause
exit 1
