@echo off
setlocal
pushd "%~dp0.."
set "FX=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
if not exist build\aha.exe exit /b 1
if not exist build\fixtures mkdir build\fixtures
copy /y build\aha.exe build\fixtures\aha.exe >nul
for %%N in (StarRailLauncher StarRail) do (
 "%FX%\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /r:build\aha.exe /r:System.Xaml.dll /r:System.Runtime.Serialization.dll /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" /out:build\fixtures\%%N.exe tests\ForegroundFixture.cs
 if errorlevel 1 exit /b 1
)
popd
exit /b 0
