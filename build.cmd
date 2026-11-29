@echo off
setlocal EnableExtensions
cd /d "%~dp0"

set "CONFIG=Release"
set "PROFILE=FolderProfile"
set "PUBLISH_DIR=E:\Desktop\CrimsonOnionAvalonia\Release"
if defined CRIMSONONION_PUBLISH_DIR set "PUBLISH_DIR=%CRIMSONONION_PUBLISH_DIR%"

set "NOPAUSE="
:parse
if "%~1"=="" goto :parsed
if /I "%~1"=="/nopause" set "NOPAUSE=1"
shift
goto :parse
:parsed

echo ============================================
echo  CrimsonOnion Release build
echo ============================================

where dotnet >nul 2>nul
if errorlevel 1 goto :no_dotnet

for /f "delims=" %%V in ('dotnet --version') do set "SDK=%%V"
echo SDK %SDK%   (global.json pins 10.0.401)
echo Output: %PUBLISH_DIR%
echo.

echo [1/5] Restoring packages...
dotnet restore "CrimsonOnion.csproj" || goto :failed

echo [2/5] Building Release...
dotnet build "CrimsonOnion.csproj" -c %CONFIG% --no-restore || goto :failed

echo [3/5] Publishing single-file Release...
if not exist "%PUBLISH_DIR%" mkdir "%PUBLISH_DIR%"
dotnet publish "CrimsonOnion.csproj" -c %CONFIG% -p:PublishProfile=%PROFILE% -p:PublishDir="%PUBLISH_DIR%" -p:DebugType=none -p:DebugSymbols=false || goto :failed

echo [4/5] Verifying publish output...
if not exist "%PUBLISH_DIR%\CrimsonOnion.exe" goto :missing_exe
if not exist "%PUBLISH_DIR%\av_libglesv2.dll" goto :missing_native
if not exist "%PUBLISH_DIR%\libHarfBuzzSharp.dll" goto :missing_native
if not exist "%PUBLISH_DIR%\libSkiaSharp.dll" goto :missing_native

echo [5/5] Dropping debug files...
del /q "%PUBLISH_DIR%\*.pdb" >nul 2>nul
for /r "%PUBLISH_DIR%" %%P in (*.pdb) do goto :pdb_left

echo.
echo Published:
for %%F in ("%PUBLISH_DIR%\CrimsonOnion.exe" "%PUBLISH_DIR%\av_libglesv2.dll" "%PUBLISH_DIR%\libHarfBuzzSharp.dll" "%PUBLISH_DIR%\libSkiaSharp.dll") do echo   %%~nxF  %%~zF bytes
echo.
echo Build complete.
goto :success

:no_dotnet
echo ERROR: dotnet was not found in PATH.
goto :failed

:missing_exe
echo ERROR: Publish did not produce "%PUBLISH_DIR%\CrimsonOnion.exe".
goto :failed

:missing_native
echo ERROR: The publish is missing one of its native libraries (av_libglesv2, libHarfBuzzSharp, libSkiaSharp).
goto :failed

:pdb_left
echo ERROR: PDB files are still present in "%PUBLISH_DIR%".
dir /s /b "%PUBLISH_DIR%\*.pdb"
goto :failed

:failed
echo.
echo BUILD FAILED.
if not defined NOPAUSE pause
exit /b 1

:success
if not defined NOPAUSE pause
exit /b 0
