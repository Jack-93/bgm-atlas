@echo off
setlocal
cd /d "%~dp0"
if not exist dist mkdir dist
set "wpf=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\WPF"
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /resource:Theme.xaml,Theme.xaml /lib:"%wpf%" /reference:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Xml.Linq.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll /out:dist\BGM-Atlas.exe Launcher.cs
exit /b %errorlevel%
