@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Exportar.ps1" %*
if errorlevel 1 echo A exportacao falhou. Confira a mensagem acima.
pause
