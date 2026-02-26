# BeamMeUpScotty — OpenSpec Proposals

Proposal documents for the Phase 1 rewrite of BeamMeUpScotty, the Windows Autopilot Hardware Hash Uploader.

## Proposals

| # | File | Summary | Effort |
|---|---|---|---|
| 01 | [migrate-to-winui3.md](01-migrate-to-winui3.md) | Switch from Uno Platform to plain WinUI 3 / Windows App SDK | Large (3-5 days) |
| 02 | [adopt-mvvm-toolkit.md](02-adopt-mvvm-toolkit.md) | Replace MVUX with CommunityToolkit.Mvvm (ObservableProperty, RelayCommand) | Medium (2-3 days) |
| 03 | [certificate-auth.md](03-certificate-auth.md) | Replace client secret with certificate-based authentication | Medium (2 days) |
| 04 | [powershell-version-detection.md](04-powershell-version-detection.md) | Use PowerShell 7 when available, fallback to 5.1 | Small (2-4 hours) |
| 05 | [elevation-check.md](05-elevation-check.md) | Admin elevation check with specific error messages | Medium (1-2 days) |
| 06 | [json-export.md](06-json-export.md) | Add JSON export button for offline scenarios | Small (4-6 hours) |
| 07 | [polling-interval.md](07-polling-interval.md) | Change polling from 5s/60 iterations to 15s/20 iterations | Trivial (15 min) |
| 08 | [structured-logging.md](08-structured-logging.md) | Add Serilog file logging to %LOCALAPPDATA% | Medium (1-2 days) |
| 09 | [group-tag-phase1.md](09-group-tag-phase1.md) | Confirm Group Tag stays in Phase 1 (already implemented) | None |
| 10 | [powershell-setup-script.md](10-powershell-setup-script.md) | PowerShell script alternative for app registration setup | Medium (1 day) |
| 11 | [winget-distribution.md](11-winget-distribution.md) | Winget manifests, build script, sideload documentation | Medium (1-2 days) |
| 12 | [mdm-enrolled-detection.md](12-mdm-enrolled-detection.md) | Detect MDM enrollment and show specific error message | Medium (1-2 days) |

## Recommended Implementation Order

```
Phase A — Foundation (do together):
  01 Migrate to WinUI 3
  02 Adopt MVVM Toolkit

Phase B — Core improvements (parallel):
  03 Certificate auth
  04 PowerShell version detection
  05 Elevation check
  07 Polling interval

Phase C — Features:
  06 JSON export
  08 Structured logging
  12 MDM enrolled detection

Phase D — Distribution:
  10 PowerShell setup script
  11 Winget distribution

Already done:
  09 Group Tag (preserve through migration)
```

## Total Estimated Effort

**~15-20 developer days** for all proposals, assuming one developer working sequentially. Phases A+B can be parallelized across developers.

## Decision Log

All decisions made by project owner Kevin Kaminski on 2026-02-18. See individual proposals for rationale and implementation details.
