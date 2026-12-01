@echo off
setlocal
rem Builds bin\NvWriteWatch.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
rem No SDK or Visual Studio needed.
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Could not find "%CSC%". .NET Framework 4.x is required.
  exit /b 1
)
cd /d "%~dp0"
if not exist bin mkdir bin
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /win32icon:assets\app.ico /resource:assets\alert_voice.wav,alert_voice.wav /out:bin\NvWriteWatch.exe src\*.cs
if errorlevel 1 exit /b 1
echo Built bin\NvWriteWatch.exe
