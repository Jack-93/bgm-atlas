@echo off
setlocal
cd /d "%~dp0"
if not exist dist mkdir dist
"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /reference:System.Windows.Forms.dll /resource:BGM-Atlas.html,atlas.html /out:dist\BGM-Atlas.exe Launcher.cs
exit /b %errorlevel%
