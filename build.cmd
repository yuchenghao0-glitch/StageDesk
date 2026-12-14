@echo off
cd /d "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /out:StageDesk.exe /win32manifest:app.manifest /win32icon:assets\StageDesk.ico *.cs
