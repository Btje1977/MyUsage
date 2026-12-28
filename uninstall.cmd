@echo off
rem First use "Disconnect from Claude Code" in the app.
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v MyUsage /f >nul 2>&1
net session >nul 2>&1
if errorlevel 1 (
  powershell -NoProfile -Command "Start-Process -FilePath $env:ComSpec -ArgumentList '/c','\"%~f0\"' -Verb RunAs"
  exit /b
)
taskkill /im MyUsage.exe /f >nul 2>&1
del "%ProgramData%\Microsoft\Windows\Start Menu\Programs\MyUsage.lnk" >nul 2>&1
cd /d "%TEMP%"
rmdir /s /q "%ProgramFiles%\MyUsage"
