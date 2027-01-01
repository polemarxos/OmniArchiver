<img src="docs/icon.png" width="96" alt="">

# OmniArchiver

Windows app (VB.NET, .NET 10) that opens, makes and converts archives. Two big targets on the first page: drop an archive to take things out, drop files to pack them.

![Home](docs/home.png)

- **Opens** ZIP, 7z, RAR, TAR, GZ, BZ2, XZ, ZST, Brotli, ISO, CAB, ARJ, LZH, WIM, DEB, RPM, VHD, DMG and everything else 7-Zip reads, split ones too.
- **Makes** ZIP, 7z, EXE that opens by itself, TAR, TAR.GZ, TAR.XZ, TAR.ZST, TAR.BZ2, TAR.BR, WIM, and RAR when WinRAR is installed.
- Extracts without mess: a folder of its own only when the archive needs one. If files exist it asks once: keep both, replace or leave.
- Shows an archive like a folder: search, open, drag out, add, delete, rename, new folder. A file edited from inside can go back in.
- Passwords (AES-256), hidden names, a key file as second key, saved passwords locked with the Windows account and tried by themselves.
- Convert, test, checksums with compare, split and join, duplicate files, delete for good.
- Progress with time left, pause, and a gentle mode. New archives are written aside and take their place only when they are complete.
- Right-click menu and double click, both on and off in the settings. No administrator needed.
- Greek and English, light and dark.

![Archive](docs/archive.png)
![Compress](docs/compress.png)

## Install

`OmniArchiver-Setup-x.y.z.exe`: one page of choices and done. Or unzip `OmniArchiver-win-x64.zip` anywhere and run `OmniArchiver.exe`. Windows 10/11 x64, nothing else to install.

## Build

`build.cmd` (needs the .NET 10 SDK; Inno Setup 6 for the Setup). Tests: set `SEVEN_EXE` to a 7z.exe and run `dotnet test tests/OmniArchiver.Tests`.

The work with archives is done by [7-Zip](https://www.7-zip.org) by Igor Pavlov (GNU LGPL, with the unRAR restriction), unchanged, in `tools\7zip`. Its licence is next to it. OmniArchiver itself: MIT.
