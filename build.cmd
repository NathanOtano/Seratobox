@echo off
setlocal
cd /d "%~dp0"
set "cs=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "fsp=%ProgramFiles(x86)%\WinFsp\bin\winfsp-msil.dll"
if not exist "%cs%" (echo Requires .NET Framework x64 & exit /b 1)
if not exist "%fsp%" (echo Requires WinFsp with .NET support & exit /b 1)
if not exist out mkdir out
"%cs%" /nologo /codepage:65001 /platform:x64 /optimize+ /target:winexe /out:out\Seratobox.exe /r:"%fsp%" /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs
if errorlevel 1 exit /b 1
"%cs%" /nologo /codepage:65001 /platform:x64 /out:out\Tests.exe src\Library.cs src\Key.cs src\Fleet.cs tests\Tests.cs
if errorlevel 1 exit /b 1
out\Tests.exe
exit /b %errorlevel%
