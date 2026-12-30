@echo off
setlocal
pushd "%~dp0"
call build.cmd
if errorlevel 1 exit /b 1
set "FX=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
for %%T in (CoreTests CalendarTests ArtTests Views Smoke IconTests) do (
  "%FX%\csc.exe" /nologo /codepage:65001 /target:exe /optimize+ /out:build\%%T.exe /r:build\aha.exe /r:System.Drawing.dll /r:System.Xaml.dll /r:System.Runtime.Serialization.dll /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" tests\%%T.cs
  if errorlevel 1 exit /b 1
)
build\CoreTests.exe build\core-results.txt
if errorlevel 1 exit /b 1
build\CalendarTests.exe build\calendar-results.txt
if errorlevel 1 exit /b 1
build\ArtTests.exe build\art-results.txt
if errorlevel 1 exit /b 1
build\IconTests.exe build\icon-results.txt
if errorlevel 1 exit /b 1
build\Views.exe build\preview
if errorlevel 1 exit /b 1
if /i "%1"=="--ui" (
  build\Smoke.exe build\smoke-results.txt
  if errorlevel 1 exit /b 1
)
echo All selected tests passed.
popd
exit /b 0
