@echo off
rem Uses the C# compiler that ships with Windows (.NET Framework 4.8). No SDK needed.
if not exist "%~dp0sercomd.ico" powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0icon.ps1" || exit /b 1
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ ^
  /win32icon:"%~dp0sercomd.ico" ^
  /out:"%~dp0sercomd.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%~dp0sercomd.cs"
