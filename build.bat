@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] .NET Framework csc.exe not found.
    exit /b 1
)

set "ROOT=%~dp0"
set "OUT=%ROOT%dist"
if not exist "%OUT%" mkdir "%OUT%"

echo [1/2] Compiling FrostDock.exe ...
set "ICONARG="
if exist "%ROOT%assets\FrostDock.ico" set "ICONARG=/win32icon:"%ROOT%assets\FrostDock.ico""
"%CSC%" /target:winexe /nologo /optimize %ICONARG% /reference:System.dll,System.Drawing.dll,System.Windows.Forms.dll /out:"%OUT%\FrostDock.exe" "%ROOT%src\M32.cs" "%ROOT%src\MacIconFactory.cs" "%ROOT%src\DockModel.cs" "%ROOT%src\BlurEngine.cs" "%ROOT%src\ToolboxForm.cs" "%ROOT%src\FrostDockForm.cs"
if errorlevel 1 exit /b 1

echo [2/2] Compiling ClockWidget.exe ...
"%CSC%" /target:winexe /nologo /optimize /reference:System.dll,System.Drawing.dll,System.Windows.Forms.dll /out:"%OUT%\ClockWidget.exe" "%ROOT%src\ClockWidget.cs"
if errorlevel 1 exit /b 1

echo Build succeeded. Executables are in: %OUT%
endlocal
