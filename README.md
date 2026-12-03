# Legion Go AMD Driver Installer (GUI)

A small Windows GUI that installs the **official AMD Adrenalin driver** on Lenovo Legion handhelds
and avoids the **Code 43** error caused by the GPU missing from the driver's `amdgcf.dat` allow-list.

It wraps a PowerShell script (embedded in the exe) and shows progress and a live log.

If this saved you a headache, you can [buy me a coffee via PayPal](https://www.paypal.me/omarrana652).

## Devices

| Device | Status |
|---|---|
| Legion Go 2 (Z2 Extreme) | Works (original target) |
| Legion Go (Z1 / Z1 Extreme) | Reported working |
| Legion Go S (Z2 Go) | **Untested** - uses the same generic path; reports welcome |

The device is auto-detected (BIOS model + AMD GPU ID) and can be changed manually.

## What it does

1. Verifies the AMD digital signature of the installer you selected.
2. Unpacks it and force-installs the matching driver entry on your GPU.
3. Adds your GPU's DEV/REV to `amdgcf.dat` (backup is kept, `Revert` restores it).
4. Optionally installs AMD Software (Adrenalin).
5. Restart Windows.

No AMD files are included in this repository.

## Use

1. Get `LegionGo2-Installer.exe` from [Releases](../../releases), or build it (below).
2. Run it (needs administrator). Use **Browse** to select an installer you downloaded, or
   **AMD releases** to choose and save one of up to five recent full Windows 11 installers.
3. Press **Install**, then restart.

In full-install mode, **Force reinstall even if already installed** reinstalls the driver.
AMD Settings and AMD DVR are skipped when their exact version is installed. DVR is also
checked for health (the `StartDVR` scheduled task and `AMDRSServ.exe`); if either is
missing, DVR is reinstalled automatically, with or without Force reinstall. A DVR
reinstall may affect its settings.

The Go 2 patch enables AMD hotkeys by setting `HotkeysDisabled` to `0`, even if they
were previously disabled.

The release list comes from AMD's RX 9070 XT current and previous driver pages, not an
AMD API or a handheld compatibility list. A listed release is not guaranteed to support
your device. Downloads come from AMD, are checked for a valid Windows signature and an
AMD signer, and do not overwrite existing files. The installer checks the signature again
before extraction. If AMD changes its pages or a download fails, use **Browse** instead.

After a full install or patch-only operation, the GUI schedules a report-only check at
the next login following a Windows restart. It checks the selected GPU's Windows problem
code and whether its active driver INF matches the expected package. It does not verify
AMD Software or every driver function, and it does not change or restore the driver.
The check runs for the Windows account that launched the elevated installer; signing out
without restarting leaves it pending. The GUI warns if the check cannot be scheduled.
It uses a temporary current-user Windows startup entry, removed after the report is closed.
Verification details are kept in `%LOCALAPPDATA%\AMDHandheldDriverInstaller\Postboot`.
Revert and software-only operations do not schedule this check.

Logs: `C:\ProgramData\AMDHandheldDriverInstaller\last-run.log`

## Build

No SDK needed, only Windows' built-in .NET Framework compiler:

```
Build-And-Start-GUI.cmd
```

CI builds the exe on every push (see `.github/workflows/build.yml`); tagging `v*` creates a release.

## Troubleshooting

- **Code 43 after install:** restart; if it persists, open an issue with the log and the GPU Hardware ID
  (Device Manager > Display adapters > Properties > Details > Hardware Ids).
- **"AMD INF has no entry for DEV_xxxx":** that Adrenalin version does not include your GPU.
- **Undo:** use *Revert patch*, or Device Manager > Roll Back Driver.

## Disclaimer

This modifies a graphics driver package on your system. Use at your own risk. Not affiliated with or
endorsed by AMD or Lenovo. Create a restore point first.

## License

MIT - see `LICENSE`.
