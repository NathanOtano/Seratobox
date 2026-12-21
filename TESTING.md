# Alpha test checklist

Run `build.cmd` in a fresh checkout. The tests generate temporary catalogs and
check drive choice, replacement, Unicode, tempo, order, nesting and invalid inputs.
Run `Seratobox.exe --self-test` and check exit code zero for .NET binding and mutex
creation. Neither check mounts anything.

For a separate live test, use a spare export and a disposable Serato profile.

- Record OS, app versions, format and approximate track count. Start with Preview.
- Test both connection orders. Compare names and BPM before import. Load, seek
  and unload. Compare original file hashes before and after the session.
- Try Full only after Preview passes. Compare nested playlists, counts and track
  order. Time the first usable crate separately from the conversion.
- Test a busy R drive, an ambiguous pair of exports and safe disconnection.
- Quit and verify the virtual drive disappears. Report only anonymized results.

[WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos](https://github.com/winfsp/winfsp)
