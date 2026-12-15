@echo off
setlocal
cd /d "%~dp0"

set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
if not exist "%FW%\csc.exe" (
  echo Could not find the C# compiler that ships with Windows.
  pause
  exit /b 1
)

"%FW%\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 ^
  /out:"TaskbarStack.exe" /win32icon:app.ico ^
  /lib:"%FW%\WPF" ^
  /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll ^
  /r:System.Xaml.dll /r:System.Core.dll /r:Microsoft.CSharp.dll ^
  src\*.cs

if errorlevel 1 (
  echo.
  echo BUILD FAILED - copy the messages above and send them back.
) else (
  echo.
  echo Done: "TaskbarStack.exe" is ready in this folder.
)
pause
