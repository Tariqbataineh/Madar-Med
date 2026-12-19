@echo off
set "NOP_SETUP_DIR=%~dp0"
powershell.exe -NoProfile -Command "$credential = Import-Clixml -LiteralPath (Join-Path $env:NOP_SETUP_DIR 'nop4809-admin.credential.xml'); $credential.GetNetworkCredential().Password | Set-Clipboard; Write-Host 'Admin password copied to the clipboard.'"
pause
