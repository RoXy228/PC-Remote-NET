@echo off
setlocal

REM ======================================
REM PATHS
REM ======================================

set ROOT=%~dp0..
for %%i in ("%ROOT%") do set ROOT=%%~fi
set INSTALLER=%ROOT%\installer
set PUBLISH=%INSTALLER%\publish
set OUTPUT=%INSTALLER%\output
set SETUP_HOST=%ROOT%\PCRemote.SetupHost
set UNINSTALL_HOST=%ROOT%\PCRemote.UninstallHost
set INNER_SETUP=%OUTPUT%\PCRemoteInnerSetup.exe

REM ======================================
REM CERTIFICATE
REM ======================================

set CERT=C:\cert\PCRemote.pfx
set CERTPASS=1926

REM ======================================
REM TOOLS
REM ======================================

set SIGNTOOL="C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe"
set ISCC="C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
set POWERSHELL="C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe"

REM ======================================
REM CLEAN
REM ======================================

echo ======================
echo CLEAN
echo ======================

if exist "%PUBLISH%" (
    del /s /q "%PUBLISH%\*" 2>nul
    for /d %%i in ("%PUBLISH%\*") do rmdir /s /q "%%i"
)

if exist "%OUTPUT%" (
    del /s /q "%OUTPUT%\*" 2>nul
    for /d %%i in ("%OUTPUT%\*") do rmdir /s /q "%%i"
)

REM ======================================
REM RESTORE RUNTIME ASSETS
REM ======================================

echo ======================
echo RESTORE RUNTIME ASSETS
echo ======================

dotnet restore "%ROOT%\PCRemote.WPF\PCRemote.WPF.csproj" ^
 -r win-x64
if errorlevel 1 goto fail

dotnet restore "%ROOT%\PCRemote.Service\PCRemote.Service.csproj" ^
 -r win-x64
if errorlevel 1 goto fail

REM ======================================
REM BUILD UI
REM ======================================

echo ======================
echo BUILD UI
echo ======================

dotnet publish "%ROOT%\PCRemote.WPF\PCRemote.WPF.csproj" ^
 -c Release ^
 -r win-x64 ^
 --self-contained true ^
 -o "%PUBLISH%" ^
 /p:PublishSingleFile=true ^
 /p:IncludeNativeLibrariesForSelfExtract=true
if errorlevel 1 goto fail

REM ======================================
REM BUILD SERVICE
REM ======================================

echo ======================
echo BUILD SERVICE
echo ======================

dotnet publish "%ROOT%\PCRemote.Service\PCRemote.Service.csproj" ^
 -c Release ^
 -r win-x64 ^
 --self-contained true ^
 -o "%PUBLISH%" ^
 /p:PublishSingleFile=true ^
 /p:IncludeNativeLibrariesForSelfExtract=true
if errorlevel 1 goto fail

REM ======================================
REM BUILD UNINSTALL HOST
REM ======================================

echo ======================
echo BUILD UNINSTALL HOST
echo ======================

dotnet build "%UNINSTALL_HOST%\PCRemote.UninstallHost.csproj" ^
 -c Release ^
 -o "%PUBLISH%\uninstall-host-build"
if errorlevel 1 goto fail

copy /y "%PUBLISH%\uninstall-host-build\PCRemote.UninstallHost.exe" "%PUBLISH%\PCRemote.UninstallHost.exe" >nul
if errorlevel 1 goto fail

if exist "%PUBLISH%\uninstall-host-build\PCRemote.UninstallHost.exe.config" (
    copy /y "%PUBLISH%\uninstall-host-build\PCRemote.UninstallHost.exe.config" "%PUBLISH%\PCRemote.UninstallHost.exe.config" >nul
)

del "%PUBLISH%\uninstall-host-build\*.pdb" /q 2>nul
rmdir /s /q "%PUBLISH%\uninstall-host-build" 2>nul

REM ======================================
REM REMOVE DEBUG FILES
REM ======================================

echo ======================
echo CLEAN DEBUG FILES
echo ======================

del "%PUBLISH%\*.pdb" /q 2>nul
del "%PUBLISH%\appsettings*.json" /q 2>nul

REM ======================================
REM SIGN EXE FILES
REM ======================================

echo ======================
echo SIGN EXE
echo ======================

%SIGNTOOL% sign ^
 /f "%CERT%" ^
 /p %CERTPASS% ^
 /fd SHA256 ^
 /tr http://timestamp.digicert.com ^
 /td SHA256 ^
 "%PUBLISH%\PCRemote.exe"
if errorlevel 1 goto fail

%SIGNTOOL% sign ^
 /f "%CERT%" ^
 /p %CERTPASS% ^
 /fd SHA256 ^
 /tr http://timestamp.digicert.com ^
 /td SHA256 ^
 "%PUBLISH%\PCRemote.Service.exe"
if errorlevel 1 goto fail

%SIGNTOOL% sign ^
 /f "%CERT%" ^
 /p %CERTPASS% ^
 /fd SHA256 ^
 /tr http://timestamp.digicert.com ^
 /td SHA256 ^
 "%PUBLISH%\PCRemote.UninstallHost.exe"
if errorlevel 1 goto fail

echo ======================
echo BUILD INNER INSTALLER
echo ======================

%ISCC% "%INSTALLER%\PCRemote.iss"
if errorlevel 1 goto fail

echo ======================
echo SIGN INNER INSTALLER
echo ======================

%SIGNTOOL% sign ^
 /f "%CERT%" ^
 /p %CERTPASS% ^
 /fd SHA256 ^
 /tr http://timestamp.digicert.com ^
 /td SHA256 ^
 "%INNER_SETUP%"
if errorlevel 1 goto fail

echo ======================
echo BUILD SETUP HOST
echo ======================

dotnet build "%SETUP_HOST%\PCRemote.SetupHost.csproj" ^
 -c Release ^
 -o "%OUTPUT%\setup-host-build"
if errorlevel 1 goto fail

copy /y "%OUTPUT%\setup-host-build\PCRemoteSetup.exe" "%OUTPUT%\PCRemoteSetup.exe" >nul
if errorlevel 1 goto fail

if exist "%OUTPUT%\setup-host-build\PCRemoteSetup.exe.config" (
    del /q "%OUTPUT%\setup-host-build\PCRemoteSetup.exe.config" 2>nul
)

del "%OUTPUT%\setup-host-build\*.pdb" /q 2>nul
rmdir /s /q "%OUTPUT%\setup-host-build" 2>nul

REM ======================================
REM SIGN INSTALLER
REM ======================================

echo ======================
echo SIGN INSTALLER
echo ======================

%SIGNTOOL% sign ^
 /f "%CERT%" ^
 /p %CERTPASS% ^
 /fd SHA256 ^
 /tr http://timestamp.digicert.com ^
 /td SHA256 ^
 "%OUTPUT%\PCRemoteSetup.exe"
if errorlevel 1 goto fail

echo ======================
echo DONE
echo ======================

pause
exit /b 0

:fail
echo ======================
echo FAILED
echo ======================
pause
exit /b 1
