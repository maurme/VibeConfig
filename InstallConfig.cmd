@echo off
setlocal
if not exist "%~dp0VibeConfig.exe" (
  echo VibeConfig.exe not found. Download and extract the release ZIP.
  pause
  exit /b 1
)
start "" "%~dp0VibeConfig.exe"
