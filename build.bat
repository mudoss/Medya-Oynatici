@echo off
rem Medya Oynatici - portable exe ve setup exe olusturur (sonuc: dist klasoru)
setlocal
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 (
  echo.
  echo Derleme basarisiz oldu. Yukaridaki hata mesajina bakin.
  pause
  exit /b 1
)
echo.
echo Hazir:
echo   dist\MedyaOynatici-Setup.exe     ^(kurulum^)
echo   dist\MedyaOynatici-Portable.exe  ^(tasinabilir, tek dosya^)
start "" explorer "%~dp0dist"
pause
