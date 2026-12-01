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

1. Verifies the AMD digital signature of the installer **you** downloaded from amd.com.
2. Unpacks it and force-installs the matching driver entry on your GPU.
3. Adds your GPU's DEV/REV to `amdgcf.dat` (backup is kept, `Revert` restores it).
4. Optionally installs AMD Software (Adrenalin).
5. Restart Windows.

No AMD files are included in this repository - you supply the installer.

## Use

1. Download the official `whql-amd-software-adrenalin-edition-*.exe` from amd.com.
2. Get `LegionGo2-Installer.exe` from [Releases](../../releases), or build it (below).
3. Run it (needs administrator), pick the installer, press **Install**, restart.

Logs: `C:\ProgramData\LegionGo2-ForceBind\last-run.log`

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
