@echo off
setlocal
set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF
set FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319

echo [1/2] Rebuilding app binaries...
call "%~dp0build.bat"
if errorlevel 1 goto :fail

echo [2/2] Bundling standalone offline AsusFanControl-Setup.exe...
"%CSC%" /nologo /optimize+ /platform:x64 /target:winexe /win32icon:"%~dp0assets\app.ico" ^
  /win32manifest:"%~dp0src\Installer\app.manifest" ^
  /r:"%WPF%\PresentationCore.dll" ^
  /r:"%WPF%\PresentationFramework.dll" ^
  /r:"%WPF%\WindowsBase.dll" ^
  /r:"%FX%\System.Xaml.dll" ^
  /r:"%FX%\System.Windows.Forms.dll" ^
  /r:"%FX%\System.Drawing.dll" ^
  /resource:"%~dp0AsusFanControl.exe",AsusFanControl.exe ^
  /resource:"%~dp0AsusFanControl.exe.config",AsusFanControl.exe.config ^
  /resource:"%~dp0AsusFanControlGUI.exe",AsusFanControlGUI.exe ^
  /resource:"%~dp0AsusFanControlGUI.exe.config",AsusFanControlGUI.exe.config ^
  /resource:"%~dp0AsusWinIO64.dll",AsusWinIO64.dll ^
  /resource:"%~dp0PsExec.exe",PsExec.exe ^
  /resource:"%~dp0run.bat",run.bat ^
  /resource:"%~dp0assets\app.ico",app.ico ^
  /resource:"%~dp0assets\icon_256.png",icon_256.png ^
  /resource:"%~dp0assets\eclipse_warrior.jpg",eclipse_warrior.jpg ^
  /resource:"%~dp0README.md",README.md ^
  /out:"%~dp0KuroKaze-Setup.exe" ^
  "%~dp0src\Installer\AssemblyInfo.cs" ^
  "%~dp0src\Installer\InstallerEngine.cs" ^
  "%~dp0src\Installer\InstallerWindow.cs" ^
  "%~dp0src\Installer\InstallerProgram.cs"
if errorlevel 1 goto :fail

echo Installer built: %~dp0KuroKaze-Setup.exe
exit /b 0

:fail
echo Installer build FAILED.
exit /b 1
