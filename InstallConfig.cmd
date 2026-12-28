@echo off
chcp 65001 >nul
setlocal
set "ROOT=%~dp0"
if not "%~1"=="" (
  set "GAME=%~1"
) else if exist "%ROOT%gamepath.txt" (
  set /p GAME=<"%ROOT%gamepath.txt"
) else (
  set "GAME=C:\SteamLibrary\steamapps\common\APB Reloaded"
)

if not exist "%GAME%\Binaries\APB.exe" (
  echo Не найдена игра: %GAME%
  echo Укажите папку при запуске: InstallConfig.cmd "D:\Games\APB Reloaded"
  pause
  exit /b 1
)

tasklist /FI "IMAGENAME eq APB.exe" | find /I "APB.exe" >nul
if not errorlevel 1 (
  echo Сначала закройте APB Reloaded.
  pause
  exit /b 1
)

echo Ставлю конфиг в %GAME%

if exist "%GAME%\APBGame\Localization\GER" rmdir /S /Q "%GAME%\APBGame\Localization\GER"
mkdir "%GAME%\APBGame\Localization\GER" >nul 2>&1
mkdir "%GAME%\APBGame\Localization\INT" >nul 2>&1
mkdir "%GAME%\Engine\Config" >nul 2>&1

copy /Y "%ROOT%Engine\Config\BaseEngine.ini" "%GAME%\Engine\Config\BaseEngine.ini" >nul
copy /Y "%ROOT%APBGame\Config\*.ini" "%GAME%\APBGame\Config\" >nul
copy /Y "%ROOT%APBGame\Localization\INT\Options.int" "%GAME%\APBGame\Localization\INT\Options.int" >nul
copy /Y "%ROOT%APBGame\Localization\GER\*" "%GAME%\APBGame\Localization\GER\" >nul

> "%ROOT%gamepath.txt" echo %GAME%
powershell -NoProfile -Command "$g=$env:GAME; $exe=Join-Path $g 'Binaries\APB.exe'; $a=New-ScheduledTaskAction -Execute $exe -Argument '-language=1031 -nomovies -nosplash' -WorkingDirectory (Join-Path $g 'Binaries'); $p=New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest; $s=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero); Register-ScheduledTask -TaskName 'APB Reloaded' -Action $a -Principal $p -Settings $s -Force | Out-Null; $lnk=(New-Object -ComObject WScript.Shell).CreateShortcut([Environment]::GetFolderPath('Desktop')+'\APB Reloaded.lnk'); $lnk.TargetPath=(Join-Path $env:SystemRoot 'System32\schtasks.exe'); $lnk.Arguments='/run /tn \"APB Reloaded\"'; $lnk.WorkingDirectory=(Join-Path $g 'Binaries'); $lnk.IconLocation=$exe+',0'; $lnk.Save()"

echo Готово. Запускайте игру ярлыком APB Reloaded на рабочем столе.
pause
