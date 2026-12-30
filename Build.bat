@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>&1
if errorlevel 1 (
    echo ERROR: .NET SDK 10 is required to build this mod.
    set "BUILD_EXIT_CODE=1"
    goto :finish
)

dotnet --list-sdks | findstr /R "^10\." >nul
if errorlevel 1 (
    echo ERROR: .NET SDK 10 was not found.
    set "BUILD_EXIT_CODE=1"
    goto :finish
)

set "GAME_ROOT=..\.."
set "HARMONY_PATH=%GAME_ROOT%\..\..\workshop\content\294100\2009463077\1.7\Assemblies\0Harmony.dll"
if not defined FRAMEWORK_PATH set "FRAMEWORK_PATH=%GAME_ROOT%\Mods\Lilly-Framework\Assemblies\Lilly.Framework.dll"

if not exist "%GAME_ROOT%\Assembly-CSharp.dll" (
    echo ERROR: Could not find "%GAME_ROOT%\Assembly-CSharp.dll".
    set "BUILD_EXIT_CODE=1"
    goto :finish
)
if not exist "%GAME_ROOT%\UnityStubs.dll" (
    echo ERROR: Could not find "%GAME_ROOT%\UnityStubs.dll".
    set "BUILD_EXIT_CODE=1"
    goto :finish
)
if not exist "%HARMONY_PATH%" (
    echo ERROR: Could not find "%HARMONY_PATH%".
    set "BUILD_EXIT_CODE=1"
    goto :finish
)
if not exist "%FRAMEWORK_PATH%" (
    echo ERROR: Could not find "%FRAMEWORK_PATH%".
    echo Install or clone Lilly-Framework under the RimWorld Mods folder,
    echo or set FRAMEWORK_PATH to Lilly.Framework.dll before running Build.bat.
    set "BUILD_EXIT_CODE=1"
    goto :finish
)

dotnet build "Source\LillyTraderTradeControl.csproj" --configuration Release --nologo "-p:FrameworkPath=%FRAMEWORK_PATH%"
set "BUILD_EXIT_CODE=%ERRORLEVEL%"

if "%BUILD_EXIT_CODE%"=="0" (
    echo.
    echo Build succeeded: "Assemblies\LillyTraderTradeControl.dll"
)

:finish
if not "%BUILD_EXIT_CODE%"=="0" echo Build failed with exit code %BUILD_EXIT_CODE%.
exit /b %BUILD_EXIT_CODE%
