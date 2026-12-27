@echo off
rem Offline tests only. Uses synthetic profiles and no HID device.
setlocal
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set WPF=%FW%\WPF
"%FW%\csc.exe" /nologo /target:exe /main:OnboardLite.TransferTest /platform:anycpu /optimize+ /warn:4 ^
  /out:TransferTest.exe   ^
  /r:"%WPF%\PresentationFramework.dll" /r:"%WPF%\PresentationCore.dll" /r:"%WPF%\WindowsBase.dll" /r:System.Xaml.dll ^
  /resource:ui\theme.xaml,OnboardLite.theme.xaml /resource:ui\shell.xaml,OnboardLite.shell.xaml ^
  /resource:ui\home.xaml,OnboardLite.home.xaml /resource:ui\device.xaml,OnboardLite.device.xaml ^
  src\*.cs debug\TransferTest.cs debug\SaveTest.cs
if errorlevel 1 exit /b 1
echo Built %CD%\TransferTest.exe
TransferTest.exe
exit /b %errorlevel%
