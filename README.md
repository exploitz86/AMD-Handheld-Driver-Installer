# AMD Handheld Driver Installer (GUI)

A small Windows GUI that installs the **official AMD Adrenalin driver** on AMD handhelds
and avoids the **Code 43** error caused by the GPU missing from the driver's `amdgcf.dat` allow-list.

It wraps a PowerShell script (embedded in the exe) and shows progress and a live log.

## Devices

| Device | Status |
|---|---|
| Legion Go 2 (Z2 Extreme) | Works (original target) |
| Legion Go (Z1 / Z1 Extreme) | Reported working |
| Legion Go S (Z2 Go) | **Untested** - uses the same generic path; reports welcome |

Auto-detection requires a matching Lenovo BIOS model and a single present AMD GPU with a
known exact device, subsystem, and revision ID. Other variants, including Go S Z2 Go, may
require manual selection. If detection fails or is uncertain, select the device yourself;
check the model carefully before continuing. Auto-detection can also be changed manually.

When a device is not recognised, **Export device info** collects the BIOS manufacturer,
product, family and system-version strings; CPU name; Windows version; and present display
adapters' names, PCI hardware/compatible IDs, problem codes and driver details. Review and
edit the report before choosing where to save it. It is never uploaded automatically.
You can attach the reviewed report to a device support request using the
[issue templates](https://github.com/exploitz86/AMD-Handheld-Driver-Installer/issues/new/choose).
Templates for bug reports and feature requests are also available there.
Serial numbers, device instance IDs, usernames, file paths and full registry exports are
not intentionally included. Check the report for anything private before sharing it in
a public GitHub issue. A report helps investigate support but does not replace testing
on the device or necessarily include every device-specific driver setting.

## What it does

1. Verifies the AMD digital signature of the installer you selected.
2. Unpacks it and force-installs the matching driver entry on your GPU.
3. Adds your GPU's DEV/REV to `amdgcf.dat` (backup is kept, `Revert` restores it).
4. Optionally installs AMD Software (Adrenalin).
5. Optionally blocks windows driver updates, preventing windows to overwrite it.
6. Restart Windows.

For the generic Legion Go / Go S path, the installer selects a driver entry using
Windows' hardware and compatible IDs, not the GPU's marketing name. If no entry
matches or the matching entry is ambiguous, it stops rather than guessing. This
does not guarantee that every Z1 or Z2 Go variant has been tested.

For the original Legion Go GPU with Lenovo subsystem ID `381217AA`, the installer
also applies Lenovo display-mode and brightness settings, adapted from the upstream
project's resolution fix. Other generic devices do not receive these settings.

No AMD files are included in this repository.

## Use

1. Get `AMDHandheldDriverInstaller.exe` from [Releases](../../releases), or build it (below).
2. Run it (needs administrator). Use **Browse** to select an installer you downloaded, or
   **AMD releases** to choose and save one of up to five recent full Windows 11 installers.
3. Press **Install**, then restart.

During an operation, the setup options are replaced by progress and the live log.
After a successful driver operation, declining the restart prompt returns to the
options. For other results, use **Back to options** to return.

The app checks the latest stable GitHub release at startup; **Check updates** checks
again on demand. It asks before downloading or installing an update, then closes and
restarts itself. It checks the release executable's size, version and GitHub-provided
SHA-256 digest. These releases are not code-signed: the digest detects a corrupted
download but does not protect against a compromised GitHub account or repository.
Checking contacts GitHub even if you decline the update. The previous executable is
kept temporarily for recovery if the new app cannot start, and removed after it starts.
If cleanup fails or the update is interrupted, a temporary backup may remain next to
the app. The app must be able to write to its own folder.
If checking or updating fails, you can still download a release manually.
Existing releases that predate this feature must be updated manually once before
they can check for future updates.

In full-install mode, **Force reinstall even if already installed** reinstalls the driver.
AMD Settings and AMD DVR are skipped when their exact version is installed. DVR is also
checked for health (the `StartDVR` scheduled task and `AMDRSServ.exe`); if either is
missing, DVR is reinstalled automatically, with or without Force reinstall. A DVR
reinstall may affect its settings.

The **Exclude drivers from Windows Update (all devices)** option is checked by default and available
for full install and patch-only. It sets the machine-wide DWORD values
`HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\ExcludeWUDriversInQualityUpdate`
to `1` and `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching\SearchOrderConfig`
to `0`. It affects drivers for all devices, not just the GPU. Windows updates other than
drivers are not intentionally disabled; these settings are not a guarantee against every
driver installation or update mechanism. Managed policies or future Windows changes can
override them. Unticking the option later does not undo an earlier change.

The installer no longer saves the original Windows Update driver settings. After
successfully reverting the driver patch, **Revert patch** also removes
`ExcludeWUDriversInQualityUpdate` and sets `SearchOrderConfig` to `0`, even if they
were configured elsewhere or the option was never selected; it does not restore their
previous values. Removing the policy value does not guarantee Windows will offer driver updates.
Any XML backup created by an earlier version is left untouched and is not used.
The settings remain changed if an installation is cancelled or fails after they are set.

The driver patch enables AMD hotkeys by setting `HotkeysDisabled` to `0`, even if they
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

The executable's File version and Product version are read from the four-part
`assemblyIdentity` version in `app.manifest`. Update that value for a release;
both build scripts stamp it into the executable's Windows version details.

## Release

Commit and push the changes, including `app.manifest` and `CHANGELOG.md`. In GitHub's
**Actions** tab, run **Build and release** manually and select the branch to release.
The workflow builds the selected commit, checks the executable version, creates a
`v`-prefixed tag from the manifest (for example `v2.0.0.0`), and publishes the
executable with a link to that tag's changelog. It fails instead of moving an existing
tag. If publishing fails after tag creation, check the tag and release before retrying;
the build is also available as a workflow artifact.

## Troubleshooting

- **Code 43 after install:** restart; if it persists, open an issue with the log and the GPU Hardware ID
  (Device Manager > Display adapters > Properties > Details > Hardware Ids).
- **"AMD INF has no entry for DEV_xxxx":** that Adrenalin version does not include your GPU.
- **No matching or multiple matching GPU entries:** the installer cannot safely choose a
  driver entry from that package. Check the GPU hardware IDs and driver package before
  proceeding; the app will not automatically force an unrelated entry.
- **Undo:** use *Revert patch*, or Device Manager > Roll Back Driver.

## Disclaimer

This modifies a graphics driver package on your system. Use at your own risk. Not affiliated with or
endorsed by AMD or Lenovo. Create a restore point first.

## License

MIT - see `LICENSE`.
