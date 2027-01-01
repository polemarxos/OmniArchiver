@echo off
rem Builds dist\app, the portable zip and, if Inno Setup 6 is installed, the Setup. Needs the .NET 10 SDK.
cd /d "%~dp0"
if exist dist rmdir /s /q dist
dotnet publish OmniArchiver\OmniArchiver.vbproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist\app || exit /b 1
powershell -NoProfile -ExecutionPolicy Bypass -File installer\get-tools.ps1 -Target dist\app || exit /b 1
powershell -NoProfile -Command "Compress-Archive -Path dist\app\* -DestinationPath dist\OmniArchiver-win-x64.zip -Force" || exit /b 1
set ISCC="%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe"
if exist %ISCC% %ISCC% installer\OmniArchiver.iss
