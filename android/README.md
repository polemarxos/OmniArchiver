# OmniArchiver for Android

Opens archives and makes them, on the phone. The little brother of [OmniArchiver for Windows](../README.md), with the same version numbers. Download: `OmniArchiver.apk` in the [releases](https://github.com/polemarxos/OmniArchiver/releases).

<img src="../docs/android-home-en.png" width="200" alt="Home"> <img src="../docs/android-pack-en.png" width="200" alt="Compress"> <img src="../docs/android-archive-en.png" width="200" alt="Archive">

- **Makes** .omni, ZIP and 7z, with password (AES-256) and hidden names for .omni and 7z. .omni starts at Fast.
- **Opens** these and RAR, ACE, ZPAQ, LPAQ8, PAQ8O, TAR, GZ, BZ2, XZ, ZST, Brotli, LZMA, ISO, CAB, ARJ, LZH, WIM, DEB, RPM, VHD, DMG and everything else 7-Zip reads, split ones too.
- Take out everything or only what you choose, here or elsewhere. Nothing is ever overwritten: what exists already stays, the new one gets a number.
- Goes on in the background, with percent, time left, pause and cancel. A stopped job leaves nothing behind.
- Open with, and Share > Compress with OmniArchiver, from other apps.
- Greek and English, light and dark. No internet permission, no ads.

**.omni is experimental:** its format may still change before version 1.0 of the engine. Keep the originals too.

Android 10 or newer, 64 bit. It needs the permission for all files, because it works in your folders.

## Build

`./gradlew assembleRelease` (Android SDK 36). The key is not in the repository: `keystore/release.jks` and `keystore/password.txt`, or the variable `ANDROID_KEYSTORE_PASSWORD`. Tests: `OMNI_TOOLS=<folder with the programs built for the PC> ./gradlew testDebugUnitTest`.

`app/src/main/jniLibs` holds 7-Zip, zpaq, lpaq8 and paq8o as separate programs, and libomni.so, the engine of .omni, whose source is not public. Licences: [licences.txt](app/src/main/assets/licences.txt).
