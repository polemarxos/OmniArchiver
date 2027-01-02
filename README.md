<img src="docs/icon.png" width="96" alt="">

# OmniArchiver (beta)

**Beta version:** it is still being tested, so expect bugs. Keep a copy of files you cannot lose. Found a bug? [Tell me](https://github.com/polemarxos/OmniArchiver/issues).

Windows app (VB.NET, .NET 10) that opens, makes and converts archives. Two big targets on the first page: drop an archive to take things out, drop files to pack them.

![Home](docs/home.png)

- **Opens** ZIP, 7z, RAR, TAR, GZ, BZ2, XZ, ZST, Brotli, ISO, CAB, ARJ, LZH, WIM, DEB, RPM, VHD, DMG and everything else 7-Zip reads, split ones too. Also ACE, ARC (FreeArc), ZPAQ, PEA, PAQ8O and LPAQ8, its own .omni, and programs (.exe) that carry an archive.
- **Makes** ZIP, 7z, EXE that opens by itself, TAR, TAR.GZ, TAR.XZ, TAR.ZST, TAR.BZ2, TAR.BR, WIM, ZPAQ, ARC, PEA, LPAQ8, PAQ8O, and with your own copy of Rar.exe also RAR and EXE with all the options of WinRAR (RAR is not free and does not come with this program; Settings > RAR shows how to add it). ACE can only be opened: nobody else may make it.
- **.omni (experimental):** OmniArchiver's own engine. It opens what is already packed (docx, pdf, png, jpg, zip) and packs it again smaller. Solid or not, password that hides the names, a recovery record and a repair tool, a comment, every block checked while it is made. Deleted files really leave the archive, and renaming packs nothing again. Extracting from the Normal and Highest levels takes about as long as packing. **The format may still change before version 1.0 of the engine: don't keep files you need only in .omni.**
- Extracts without mess: a folder of its own only when the archive needs one. If files exist it asks once: keep both, replace or leave.
- Shows an archive like a folder: search, open, drag out, add, delete, rename, new folder. A file edited from inside can go back in.
- Passwords (AES-256), hidden names, a key file as second key, saved passwords locked with the Windows account and tried by themselves.
- Convert, test, checksums with compare, split and join, duplicate files, delete for good.
- One small progress window with the time passed and the time left, which gets closer with every job because it remembers the speed of your computer, pause, minimize and a gentle mode. It asks before it stops. New archives are written aside and take their place only when they are complete.
- Right click > OmniArchiver: open, extract here, extract to…, and compress at once to the formats you choose in the settings (7z Ultra at first). On Windows 11 it can bring back the full menu, so that one right click is enough. No administrator needed.
- Greek and English, light and dark.

![Archive](docs/archive.png)
![Compress](docs/compress.png)
![Compress to .omni](docs/omni.png)

## How small, how fast

Measured on GitHub's Windows (4 threads of a Xeon Platinum 8573C), every file unpacked and compared, with files anyone can download: [compare.yml](.github/workflows/compare.yml) makes this table again.

| | [Silesia corpus](https://data-compression.info/Corpora/SilesiaCorpus/index.html)<br>212 MB, texts, programs, databases | 656 Office files<br>58 MB, docx, xlsx, pptx | 44 photos from cameras<br>105 MB, jpg |
|---|---|---|---|
| ZIP, normal | 65.6 MB · 12 s / 1 s | 49.8 MB · 1 s / 1 s | 104.4 MB · 1 s / 1 s |
| ZIP, highest | 64.7 MB · 72 s / 1 s | 49.7 MB · 8 s / 1 s | 104.2 MB · 14 s / 1 s |
| RAR 7.30, highest | 53.1 MB · 17 s / 1 s | 47.9 MB · 3 s / 1 s | 104.5 MB · 5 s / 1 s |
| 7-Zip 26.07, Ultra | 48.7 MB · 69 s / 2 s | 43.1 MB · 5 s / 1 s | 104.2 MB · 10 s / 2 s |
| **.omni, Fast** | **43.7 MB** · 56 s / 8 s | **25.6 MB** · 61 s / 10 s | **82.0 MB** · 31 s / 15 s |
| **.omni, Normal** | **38.0 MB** · 231 s / 121 s | **23.1 MB** · 245 s / 121 s | **82.0 MB** · 31 s / 16 s |
| **.omni, Highest** | **35.9 MB** · 421 s / 231 s | **22.0 MB** · 459 s / 256 s | **80.7 MB** · 157 s / 81 s |

Size, then time to pack / to unpack. So .omni makes the smallest files, and most of all with Office files and photos, which the others hardly shrink. It pays with time: with Office files it is many times slower than the others, and everything unpacks slower. ZIP and 7z open everywhere, .omni only here.

## For other programs

Any program can make and open .omni: start `OmniArchiver.exe --pack omni:1 <files>` or `--extract <archive>`, or call `engine.dll` from VB.NET, C#, Python, C or anything else. Functions, examples and error codes: [docs/omni.md](docs/omni.md).

## Install

Download it from the [releases](https://github.com/polemarxos/OmniArchiver/releases). `OmniArchiver-Setup-x.y.z.exe`: choose whether it is only for you (no administrator needed) or for everyone, and the folder. Or unzip `OmniArchiver-win-x64.zip` anywhere and run `OmniArchiver.exe`. Windows 10/11 x64, nothing else to install.

## Build

`build.cmd` (needs the .NET 10 SDK; Inno Setup 6 for the Setup). Tests: set `SEVEN_EXE` to a 7z.exe and run `dotnet test tests/OmniArchiver.Tests`.

OmniArchiver is MIT licensed. The programs in its `tools` folder (7-Zip, FreeArc, zpaq, PEA, lpaq8, paq8o) have their own licences. `engine.dll`, the engine of .omni, is included compiled, its source is not public: [THIRD-PARTY.txt](installer/THIRD-PARTY.txt).
