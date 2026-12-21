@echo off
rem Lanca a versao do topo do CHANGELOG.md (valida tudo e pede confirmacao antes de publicar).
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Lancar-Release.ps1" %*
echo.
pause
