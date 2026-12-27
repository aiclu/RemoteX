@echo off
setlocal EnableExtensions DisableDelayedExpansion
if /i "%VSCMD_ARG_TGT_ARCH%"=="x64" if defined VCToolsInstallDir goto :cargo

set "VCVARS="
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if exist "%VSWHERE%" (
    for /f "usebackq delims=" %%I in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do (
        if exist "%%I\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS=%%I\VC\Auxiliary\Build\vcvars64.bat"
    )
)
rem Keep the VS 2022 fallback for installations without vswhere.
for %%I in (
    "%ProgramFiles%\Microsoft Visual Studio\2022\Enterprise"
    "%ProgramFiles%\Microsoft Visual Studio\2022\BuildTools"
    "%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools"
) do if not defined VCVARS if exist "%%~I\VC\Auxiliary\Build\vcvars64.bat" set "VCVARS=%%~I\VC\Auxiliary\Build\vcvars64.bat"
if not defined VCVARS (
    echo Install the Visual Studio C++ x64 build tools or use an x64 developer prompt. 1>&2
    exit /b 1
)
call "%VCVARS%" >nul
if errorlevel 1 (
    echo Could not initialize the x64 build environment with "%VCVARS%". 1>&2
    exit /b 1
)

:cargo
cargo %*
exit /b %errorlevel%
