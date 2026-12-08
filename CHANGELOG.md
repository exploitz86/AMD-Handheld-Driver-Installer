This fork is based on [`omarrana/Legion-go-Amd-Drivers-installer`](https://github.com/omarrana/Legion-go-Amd-Drivers-installer), compared with its `upstream/main` at `63a9fdf` (`Create main.yml`). The upstream driver installation and patch/revert workflow is retained; the changes below describe additions and modifications in this fork.

# Changes in version 3.0.0.1

- Adapted upstream's Legion Go resolution fix: apply Lenovo display-mode and brightness settings to AMD GPUs with subsystem `381217AA`.

# Changes in version 3.0.0.0

- Added opt-in installation of application updates from the latest GitHub release, with a startup check, SHA-256 verification and temporary recovery of the previous executable.
- Made automatic device detection more conservative by requiring a matching Lenovo model and a single present AMD GPU with a known device, subsystem and revision ID. Unknown or conflicting devices require manual selection.
- Improved generic Legion Go and Go S driver selection to match Windows hardware and compatible IDs. Installation stops if no entry matches or the match is ambiguous instead of falling back to an arbitrary entry. Driver selection is checked before changing Windows Update settings.
- Added an optional device information export for unrecognised devices, with a review and save dialog and guidance for sharing the report in a GitHub issue. Reports are not uploaded automatically and intentionally exclude serial numbers and device instance IDs.
- Added GitHub issue templates for device support requests, bug reports and feature requests.

# Changes compared with upstream in version 2.0.0.0

## Driver acquisition

- Added an AMD release picker that reads the current and previous Windows 11 driver listings for AMD's support page and offers up to five recent full installer releases.
- Added direct downloads from AMD with HTTPS host and redirect checks, size validation, no-overwrite behavior, and Windows signature plus AMD signer verification. The installer verifies the selected package again before extraction.
- Kept manual installer selection available. A listed release is not a guarantee of handheld compatibility.

## Installation and verification

- Added a report-only check at the next login after a restart for full-install and patch-only operations. It reports the selected GPU's Windows problem code and compares the active driver INF with the expected package. It does not repair or roll back the driver.
- Added automatic AMD DVR health checks. A matching registered DVR is skipped only when both the `StartDVR` scheduled task and `AMDRSServ.exe` are present; missing components cause a reinstall. A different package version is replaced with the selected package version.
- Changed AMD hotkey configuration to set `HotkeysDisabled` to `0`.
- Added an option, enabled by default for full install and patch-only, to set `ExcludeWUDriversInQualityUpdate=1` and `SearchOrderConfig=0`. These settings affect all devices. Revert patch removes `ExcludeWUDriversInQualityUpdate` and sets `SearchOrderConfig=0`; previous values are not restored or backed up.
- Moved the installer's logs and backups to `%ProgramData%\AMDHandheldDriverInstaller`.

## Interface and packaging

- Rebranded the application as **AMD Handheld Driver Installer** and replaced the header badge with the supplied multi-resolution application icon.
- Added a setup view and a focused progress/log view during operations, with a way back to setup after completion.
- Improved DPI scaling and fit-to-screen behavior.
- Updated build scripts to embed the application icon and installer resources.
- Added Windows File version and Product version metadata, generated from the version in `app.manifest`.

## Device scope

The current supported device choices remain Legion Go 2, Legion Go, and Legion Go S; the latter two have limited or untested status as documented in `README.md`. ROG Ally and MSI Claw support planned in a future update.
