@echo off
setlocal
cd /d "%~dp0key-service"
if not defined PORT set PORT=8787
if not defined BASE_URL set BASE_URL=http://127.0.0.1:%PORT%
if not defined KEYS_FILE set KEYS_FILE=%~dp0key-service\keys.json
python key_service.py
endlocal
