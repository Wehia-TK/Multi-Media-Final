@echo off
rem Builds the speech helper with the C# compiler that ships with Windows.
cd /d "%~dp0..\.."
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" /nologo /platform:anycpu /r:"%FW%\WPF\System.Speech.dll" /r:System.Xml.dll /out:Assets\StreamingAssets\SpeechHelper.exe Tools\SpeechHelper\SpeechHelper.cs Tools\SpeechHelper\Whisper.cs
