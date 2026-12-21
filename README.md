# Seratobox

**Browse multiple classic rekordbox USB exports as temporary Serato crates on Windows.**

Experimental alpha for Serato DJ Pro. Seratobox reads the playlist database and serves
audio from the original drive on demand. No audio transcoding, library export or
background Windows service. The tray interface is in French.

> Test on a spare drive before a show. The generated database includes title, artist,
> key and BPM where available. Which fields appear before import depends on Serato
> and still needs live verification. Serato may remember paths or create duplicates.

## First use

1. Use Windows x64 with .NET Framework 4.8 and install [WinFsp](https://winfsp.dev/rel/)
   with .NET support. Unpack the Windows ZIP on your PC.
2. Run **Seratobox.exe** and start Serato DJ Pro. Insert one or more trusted removable drives
   with completed exports. Either order works. Check the tray icon under **État**.
3. Open each **Preview** parent and its Preview subcrate. The source drive letter,
   volume label and catalog suffix distinguish drives, even with identical labels.
   Compare up to three tracks per drive with the source, including BPM, before loading or importing.
4. Unload all decks and choose **Quitter**. Run **Full.cmd** from the extracted ZIP
   to request all playlists. Full mode applies to subsequent drives until you quit.
   Each parent crate starts with **Seratobox**. Its suffix changes when the catalog changes.
5. Before ejecting a drive, unload its tracks. In **Déconnecter une clé**, choose
   the source letter. Wait for its virtual drive to disappear, then safely eject
   the USB in Windows. The other virtual drives stay mounted. **Reprendre**
   reconnects suspended drives. To refresh one export, disconnect it and resume.
   **Suspendre toutes les clés** disconnects everything.

Closing Serato unmounts all virtual drives. Quit the tray app to stop monitoring.
Each drive needs its own free virtual letter. The app starts at R and skips occupied
letters. Check **État** for per-drive errors. Adding a drive may take time for large
exports. A read-only lock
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

[MIT license](LICENSE). WinFsp is installed separately and has its own [license](https://github.com/winfsp/winfsp/blob/master/License.txt).

Independent project. No affiliation with or endorsement by AlphaTheta or Serato.
All product names belong to their respective owners.

[WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos](https://github.com/winfsp/winfsp)
