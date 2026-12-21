# Seratobox

**Browse a classic rekordbox USB export as temporary Serato crates on Windows.**

Experimental alpha for Serato DJ Pro. Seratobox reads the playlist database and serves
audio from the original drive on demand. No audio transcoding, library export or
background Windows service. The tray interface is in French.

> Test on a spare drive before a show. The generated database includes title, artist,
> key and BPM where available. Which fields appear before import depends on Serato
> and still needs live verification. Serato may remember paths or create duplicates.

## First use

1. Use Windows x64 with .NET Framework 4.8 and install [WinFsp](https://winfsp.dev/rel/)
   with .NET support. Unpack the Windows ZIP on your PC.
2. Run **Seratobox.exe** and start Serato DJ Pro. Insert one trusted removable drive
   with a finished export. Either order works. Check the tray icon under **État**.
3. Look for **Preview** followed by eight characters and open its Preview subcrate.
   Compare up to three tracks with the source, including BPM, before loading or importing.
4. Unload the decks and choose **Quitter**. Run **Full.cmd** from the extracted ZIP
   to request all playlists. Full mode applies to subsequent drives until you quit.
   The parent crate starts with **Seratobox**. Its suffix changes when the catalog changes.
5. Before ejecting, unload all tracks, select **Déconnecter et suspendre**, wait for
   the virtual drive to disappear, then safely eject the USB in Windows. Use
   **Reprendre / actualiser** to resume or reload after an export.

Closing Serato unmounts the virtual drive. Quit the tray app to stop monitoring.
If two compatible drives are present at detection, remove one safely and resume.
The app prefers R and uses another free letter when necessary. A read-only lock
can appear. Other apps can still access the original drive independently.

## Compatibility

- Windows removable FAT, FAT32 and exFAT volumes with drive letters and
  `PIONEER/rekordbox/export.pdb` (classic 4096-byte pages). No fixed disks,
  network shares, NTFS or OneLibrary-only exports.
- AIFF, AIF, WAV, MP3, FLAC and M4A under `Contents`. Actual playback depends on
  Serato. Missing files can fail on first read. Only use trusted, stable media.
- The snapshot preserves playlist membership and track order. Choose playlist order
  in Serato. Reserved names and collisions are adapted. Empty crate visibility varies.
  A blank BPM stays blank. There is no cue, grid, loop or PRO DJ LINK conversion.
- Unsupported entries can stop conversion. Limits include 128 MiB of export data,
  100,000 tracks, 20,000 playlist nodes and one million entries. Deep paths may fail.
  A volume serial check helps detect replacement but cannot distinguish exact clones.
- [Guide français](GUIDE.fr.md) · [Test checklist](TESTING.md) · [Changes](CHANGELOG.md)

## Build from source

On Windows x64 with the prerequisites above, run `build.cmd` from a local checkout.
It uses the .NET Framework compiler, outputs `out/Seratobox.exe` and runs the
synthetic tests. Copy the executable next to Full.cmd in a separate folder for use.
Include the guides, license and notices when redistributing. No music or USB needed
for the tests.

Independent project. No affiliation with or endorsement by AlphaTheta or Serato.
All product names belong to their respective owners.

[WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos](https://github.com/winfsp/winfsp)
