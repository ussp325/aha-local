@echo off
setlocal
pushd "%~dp0"
if /i not "%1"=="--built" (
  call build.cmd
  if errorlevel 1 exit /b 1
)
set "FX=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
"%FX%\csc.exe" /nologo /codepage:65001 /target:exe /optimize+ /out:build\OnlineCheck.exe /r:build\aha.exe /r:System.Xaml.dll /r:System.Runtime.Serialization.dll /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" tests\OnlineCheck.cs
if errorlevel 1 exit /b 1
build\OnlineCheck.exe build\online-results.txt
if errorlevel 1 exit /b 1
popd
exit /b 0
