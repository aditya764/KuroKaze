@echo off
setlocal
set CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set WPF=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\WPF
set FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319

echo [1/2] Building AsusFanControl.exe (x64 CLI + Local Service)...
"%CSC%" /nologo /optimize+ /platform:x64 /target:exe /win32icon:"%~dp0assets\app.ico" ^
  /r:"%FX%\System.ServiceProcess.dll" ^
  /out:"%~dp0AsusFanControl.exe" ^
  "%~dp0src\AsusFanControl\AsusAtkAcpi.cs" ^
  "%~dp0src\AsusFanControl\AsusWinIO64.cs" ^
  "%~dp0src\AsusFanControl\FanIpc.cs" ^
  "%~dp0src\AsusFanControl\AsusControl.cs" ^
  "%~dp0src\AsusFanControl\FanService.cs" ^
  "%~dp0src\AsusFanControl\Program.cs"
if errorlevel 1 goto :fail

echo [2/2] Building AsusFanControlGUI.exe (x64 WPF)...
"%CSC%" /nologo /optimize+ /platform:x64 /target:winexe /win32icon:"%~dp0assets\app.ico" ^
  /resource:"%~dp0assets\eclipse_warrior.jpg",eclipse_warrior.jpg ^
  /resource:"%~dp0assets\crimson_bg.jpg",crimson_bg.jpg ^
  /r:"%~dp0AsusFanControl.exe" ^
  /r:"%WPF%\PresentationCore.dll" ^
  /r:"%WPF%\PresentationFramework.dll" ^
  /r:"%WPF%\WindowsBase.dll" ^
  /r:"%FX%\System.Xaml.dll" ^
  /r:"%FX%\System.Web.Extensions.dll" ^
  /r:"%FX%\System.Windows.Forms.dll" ^
  /r:"%FX%\System.Drawing.dll" ^
  /out:"%~dp0AsusFanControlGUI.exe" ^
  "%~dp0src\AsusFanControlGUI\Theme.cs" ^
  "%~dp0src\AsusFanControlGUI\AppSettings.cs" ^
  "%~dp0src\AsusFanControlGUI\FanControls.cs" ^
  "%~dp0src\AsusFanControlGUI\SharinganIntro.cs" ^
  "%~dp0src\AsusFanControlGUI\MainWindow.cs" ^
  "%~dp0src\AsusFanControlGUI\Program.cs" ^
  "%~dp0src\AsusFanControlGUI\AssemblyInfo.cs"
if errorlevel 1 goto :fail

echo Build succeeded.
exit /b 0

:fail
echo Build FAILED.
exit /b 1
