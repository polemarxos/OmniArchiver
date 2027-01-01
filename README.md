<img src="docs/icon.png" width="96" alt="">

# OmniArchiver (beta)

**Beta version:** it is still being tested, so expect bugs. Keep a copy of files you cannot lose. Found a bug? [Tell me](https://github.com/polemarxos/OmniArchiver/issues).

Windows app (VB.NET, .NET 10) that opens, makes and converts archives. Two big targets on the first page: drop an archive to take things out, drop files to pack them.

![Home](docs/home.png)

- **Opens** ZIP, 7z, RAR, TAR, GZ, BZ2, XZ, ZST, Brotli, ISO, CAB, ARJ, LZH, WIM, DEB, RPM, VHD, DMG and everything else 7-Zip reads, split ones too. Also ACE, ARC (FreeArc), ZPAQ, PEA, PAQ8O and LPAQ8, and programs (.exe) that carry an archive.
- **Makes** ZIP, 7z, EXE that opens by itself, TAR, TAR.GZ, TAR.XZ, TAR.ZST, TAR.BZ2, TAR.BR, WIM, ZPAQ, ARC, PEA, LPAQ8, PAQ8O, and RAR when WinRAR is installed. ACE can only be opened: nobody else may make it.
- Extracts without mess: a folder of its own only when the archive needs one. If files exist it asks once: keep both, replace or leave.
- Shows an archive like a folder: search, open, drag out, add, delete, rename, new folder. A file edited from inside can go back in.
- Passwords (AES-256), hidden names, a key file as second key, saved passwords locked with the Windows account and tried by themselves.
- Convert, test, checksums with compare, split and join, duplicate files, delete for good.
- One small progress window with the time passed and the time left, pause, minimize and a gentle mode. It asks before it stops. New archives are written aside and take their place only when they are complete.
- Right click: open, extract here, extract to…, and compress at once to the formats you choose in the settings (7z Ultra at first). On Windows 11 it can bring back the full menu, so that one right click is enough. No administrator needed.
- Greek and English, light and dark.

![Archive](docs/archive.png)
![Compress](docs/compress.png)

## Install

Download it from the [releases](https://github.com/polemarxos/OmniArchiver/releases). `OmniArchiver-Setup-x.y.z.exe`: choose whether it is only for you (no administrator needed) or for everyone, and the folder. Or unzip `OmniArchiver-win-x64.zip` anywhere and run `OmniArchiver.exe`. Windows 10/11 x64, nothing else to install.

## Build

`build.cmd` (needs the .NET 10 SDK; Inno Setup 6 for the Setup). Tests: set `SEVEN_EXE` to a 7z.exe and run `dotnet test tests/OmniArchiver.Tests`.

OmniArchiver is MIT licensed. The programs in its `tools` folder (7-Zip, FreeArc, zpaq, PEA, lpaq8, paq8o) have their own licences: [THIRD-PARTY.txt](installer/THIRD-PARTY.txt).
