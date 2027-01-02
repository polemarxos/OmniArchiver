# Changelog

## 1.6.0

- 7z: choose whether the archive is solid (all files together, smaller) or not (each by itself, quicker to take out a single file)

## 1.5.0

- RAR without installing WinRAR: download WinRAR from its official page and give OmniArchiver that file once (Settings > RAR, or Compress > Others > RAR). It keeps a copy of Rar.exe in its own folder. An installed WinRAR still works too
- EXE with RAR: choose "Made with RAR" and set everything WinRAR offers: folder, programs to run before and after, silent and temporary mode, updating, texts, license, icon and logo, shortcuts, files to delete, administrator rights, kind of EXE. The choices can be saved and opened again
- RAR archives: solid, recovery record, dictionary, identical files once, BLAKE2 and lock
- Time left: the program remembers how long each format took on this computer and how its percent moved, so from the second time on the time is shown at once and is much closer. Only sizes, kinds of files and times are kept (speeds.txt in the settings folder), no names
- Several archives in one job: each part of the bar is as long as its archive is big
- .omni: much faster on computers with many cores, which were mostly idle before. Archives made with this version need this version; older archives open as before (engine 0.8.0)
- For other programs: docs/omni.md explains how to make and open .omni, and --pack and --extract return an exit code
- Converting several files: the percent no longer goes back to the start at every file

## 1.4.1

- The progress window shows the percent and the time left from the start, for every format. ZPAQ, ARC, PEA and PAQ show them too, and PAQ8O tells exactly how far it is
- While a big folder is searched, it shows how many files have been found
- The time left follows the speed of the last while instead of the average since the start
- .omni: the percent goes up evenly with the time, and the engine itself tells the time left
- .omni: much faster with many small files (7700 files of 170 MB: 78 s instead of 170 s)

## 1.4.0

- New format .omni, made by OmniArchiver's own engine. It is experimental: the format may still change, so don't keep files you need only in .omni
- .omni: four levels, solid on or off, password that hides the names too, recovery record, number of cores
- .omni archives open like the others: search, extract all or some, drag out, add, delete, rename, comment, test, convert
- Files added to an .omni archive, and deleting from it, keep its own level, solid setting and recovery record
- Tools: repair a damaged .omni that has a recovery record, with percent and pause
- Right click: all the commands are now under one line, "OmniArchiver", and open to the right

## 1.2.0

- Setup asks who it is for (only you or everyone on the computer) and in which folder to install
- While it compresses, extracts or converts, only the progress window is on the screen. It can be minimized, and the main window comes back at the end
- The progress window shows how much time has passed, next to the time that is left
- X, Cancel and Esc ask before they stop the work

## 1.1.0

- Right click on any file or folder: compress at once to the formats chosen in the settings (7z Ultra at first)
- Right click on archives and programs (.exe): open, extract here, extract to…
- Windows 11: one tick brings the commands into the first menu
- New formats: ZPAQ, ARC (FreeArc), PEA, PAQ8O and LPAQ8, and opening of ACE

## 1.0.0

- First version
