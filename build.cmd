@echo off
setlocal
pushd "%~dp0"
set "FX=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%FX%\csc.exe" (
  echo Missing .NET Framework C# compiler.
  exit /b 1
)
if not exist build mkdir build
"%FX%\csc.exe" /nologo /codepage:65001 /optimize+ /target:exe /r:System.Drawing.dll /out:build\MakeIcon.exe tools\Icon.cs
if errorlevel 1 exit /b 1
build\MakeIcon.exe build\aha.ico
if errorlevel 1 exit /b 1
"%FX%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /out:build\aha.exe /win32icon:build\aha.ico /win32manifest:src\aha.manifest /main:Aha.Program /r:System.dll /r:System.Core.dll /r:System.Xaml.dll /r:System.Xml.dll /r:System.Runtime.Serialization.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" /resource:ui\Theme.xaml,Theme.xaml /resource:ui\Main.xaml,Main.xaml /resource:ui\Home.xaml,Home.xaml /resource:ui\Guide.xaml,Guide.xaml /resource:ui\List.xaml,List.xaml /resource:ui\Import.xaml,Import.xaml /resource:ui\Edit.xaml,Edit.xaml /resource:build\aha.ico,aha.ico /resource:ui\Calendar.xaml,Calendar.xaml /resource:ui\Gallery.xaml,Gallery.xaml /resource:assets\voyage.jpg,voyage.jpg /resource:assets\snow.jpg,snow.jpg /resource:assets\trailblazer.jpg,trailblazer.jpg /resource:assets\classic.png,classic.png /resource:assets\film.jpg,film.jpg /resource:assets\ellen.jpg,ellen.jpg /resource:assets\astra.jpg,astra.jpg src\*.cs
if errorlevel 1 exit /b 1
echo Built build\aha.exe
popd
exit /b 0
