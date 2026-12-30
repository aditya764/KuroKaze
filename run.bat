@echo off
setlocal EnableExtensions

:: ---------------------------------------------------------------------------
:: KuroKaze - Offline Smart Launcher
:: 1. Fast path: If KuroKazeSvc local helper service is running, launch the UI
::    directly as the normal user (ZERO UAC prompt, ZERO PsExec, ZERO SMB).
:: 2. Admin path: Start KuroKazeSvc if installed but stopped.
:: 3. Portable fallback: If WinIO DLL + PsExec are present, run hardened PsExec;
::    otherwise launch directly via native ATKACPI (zero errors on public portable).
:: ---------------------------------------------------------------------------

set "APPDIR=%~dp0"
set "APPDIR=%APPDIR:~0,-1%"
set "LOGFILE=%APPDIR%\launch.log"

if not exist "%APPDIR%\AsusFanControlGUI.exe" goto :missing_gui

:: Fast path: service already running -> zero elevation, zero PsExec!
sc.exe query KuroKazeSvc 2>nul | findstr /I "RUNNING" >nul 2>&1
if not errorlevel 1 goto :launch_via_service

:: Pure portable path without service or PsExec/WinIO -> launch directly (native ATKACPI)
sc.exe query KuroKazeSvc >nul 2>&1
if errorlevel 1 goto :check_portable_direct

:: Service exists but is stopped -> need admin to start it
fltmc >nul 2>&1
if errorlevel 1 goto :elevate
goto :admin_ok

:check_portable_direct
if not exist "%APPDIR%\AsusWinIO64.dll" goto :launch_direct_atkacpi
if not exist "%APPDIR%\PsExec.exe" goto :launch_direct_atkacpi
fltmc >nul 2>&1
if errorlevel 1 goto :elevate
goto :admin_ok

:launch_direct_atkacpi
start "" "%APPDIR%\AsusFanControlGUI.exe"
exit /b 0

:elevate
echo Requesting administrative privileges...
powershell -NoProfile -Command "Start-Process -FilePath 'cmd.exe' -ArgumentList '/c', '\"%~f0\"' -Verb RunAs"
exit /b

:admin_ok
echo [%DATE% %TIME%] Launcher started in "%APPDIR%" > "%LOGFILE%"

:: If KuroKazeSvc is installed, start it and avoid PsExec completely
sc.exe query KuroKazeSvc >nul 2>&1
if errorlevel 1 goto :try_psexec

echo Starting KuroKazeSvc local helper service...
echo [%DATE% %TIME%] Starting KuroKazeSvc... >> "%LOGFILE%"
sc.exe start KuroKazeSvc >> "%LOGFILE%" 2>&1

set "SVC_WAIT=0"
:wait_service
sc.exe query KuroKazeSvc 2>nul | findstr /I "RUNNING" >nul 2>&1
if not errorlevel 1 goto :launch_via_service
set /a SVC_WAIT+=1
if %SVC_WAIT% GEQ 12 goto :try_psexec
ping 127.0.0.1 -n 2 >nul
goto :wait_service

:launch_via_service
start "" "%APPDIR%\AsusFanControlGUI.exe" --winio
exit /b 0

:try_psexec
if not exist "%APPDIR%\AsusWinIO64.dll" goto :launch_direct_atkacpi
if not exist "%APPDIR%\PsExec.exe" goto :launch_direct_atkacpi

echo KuroKazeSvc not active. Launching WinIO backend as SYSTEM via PsExec...
echo [%DATE% %TIME%] Launching WinIO backend as SYSTEM via PsExec >> "%LOGFILE%"

:: Ensure local services required by PsExec are running (harmless if already started)
sc.exe start LanmanServer >nul 2>&1
sc.exe start LanmanWorkstation >nul 2>&1

set "ATTEMPT=0"
set "PSEXIT=1"

:psexec_retry
set /a ATTEMPT+=1
echo [%DATE% %TIME%] PsExec attempt %ATTEMPT% of 3... >> "%LOGFILE%"

:: Clear any stale PSEXESVC left from a prior failed/standby run
sc.exe query PSEXESVC 2>nul | findstr /I "RUNNING START_PENDING STOP_PENDING" >nul 2>&1
if not errorlevel 1 goto :stop_stale_psexesvc
goto :run_psexec_now

:stop_stale_psexesvc
echo Clearing stale PSEXESVC service...
echo [%DATE% %TIME%] Stopping stale PSEXESVC... >> "%LOGFILE%"
sc.exe stop PSEXESVC >nul 2>&1
ping 127.0.0.1 -n 3 >nul

:run_psexec_now
set "TMPLOG=%TEMP%\kurokaze_psexec_%ATTEMPT%.log"
if exist "%TMPLOG%" del /f /q "%TMPLOG%" >nul 2>&1

"%APPDIR%\PsExec.exe" -accepteula -nobanner -i -s -d -w "%APPDIR%" "%APPDIR%\AsusFanControlGUI.exe" --winio > "%TMPLOG%" 2>&1
set "PSEXIT=%ERRORLEVEL%"

if exist "%TMPLOG%" type "%TMPLOG%" >> "%LOGFILE%"
echo [%DATE% %TIME%] PsExec attempt %ATTEMPT% exit code: %PSEXIT% >> "%LOGFILE%"

if "%PSEXIT%"=="0" goto :psexec_ok
if exist "%TMPLOG%" findstr /I /C:"with process ID" "%TMPLOG%" >nul 2>&1
if not errorlevel 1 goto :psexec_ok

if exist "%TMPLOG%" del /f /q "%TMPLOG%" >nul 2>&1
if %ATTEMPT% LSS 3 goto :psexec_backoff
goto :psexec_failed

:psexec_backoff
echo PsExec attempt %ATTEMPT% failed (code %PSEXIT%). Retrying...
ping 127.0.0.1 -n 3 >nul
goto :psexec_retry

:psexec_ok
if exist "%TMPLOG%" del /f /q "%TMPLOG%" >nul 2>&1
exit /b 0

:psexec_failed
echo.
echo PsExec exited with code %PSEXIT% after %ATTEMPT% attempts.
echo Checking log: "%LOGFILE%"
echo.
type "%LOGFILE%"
echo.
echo Tip: Run KuroKaze-Setup to register KuroKazeSvc and bypass PsExec completely.
echo Press any key to close this window.
pause >nul
exit /b %PSEXIT%

:missing_gui
echo Error: AsusFanControlGUI.exe not found in "%APPDIR%"
echo [%DATE% %TIME%] ERROR: AsusFanControlGUI.exe missing >> "%LOGFILE%"
pause
exit /b 1
