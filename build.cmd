@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Could not find the .NET Framework 4 C# compiler:
  echo   %CSC%
  pause
  exit /b 1
)
echo Building AMDHandheldDriverInstaller.exe ...
set "VERSION_SOURCE=%TEMP%\AMDHandheldDriverInstaller.AssemblyInfo.%RANDOM%.cs"
"%WINDIR%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0Generate-AssemblyInfo.ps1" -ManifestPath "%~dp0app.manifest" -OutputPath "%VERSION_SOURCE%"
if errorlevel 1 (
  echo.
  echo Could not generate executable version information.
  pause
  exit /b 1
)
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /out:AMDHandheldDriverInstaller.exe ^
  /win32manifest:app.manifest /win32icon:app.ico ^
  /resource:app.ico,AppIcon.ico ^
  /resource:Driver-Installer.ps1,Installer.ps1 ^
  /resource:PostbootVerifier.ps1,PostbootVerifier.ps1 ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Management.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll ^
  Program.cs AmdReleasePicker.cs DeviceReport.cs AppUpdater.cs "%VERSION_SOURCE%"
set "BUILD_ERROR=%ERRORLEVEL%"
del /q "%VERSION_SOURCE%" >nul 2>nul
if not "%BUILD_ERROR%"=="0" (
  echo.
  echo BUILD FAILED - copy the messages above and send them to me.
  pause
  exit /b 1
)
echo.
echo Done: %~dp0AMDHandheldDriverInstaller.exe
pause
