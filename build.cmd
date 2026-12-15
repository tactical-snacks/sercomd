@echo off
rem Uses the C# compiler that ships with Windows (.NET Framework 4.8). No SDK needed.
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ ^
  /win32icon:"%~dp0sercomd.ico" ^
  /out:"%~dp0sercomd.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll "%~dp0sercomd.cs"
