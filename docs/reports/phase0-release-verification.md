# Phase 0 release verification — STS2 `0.113.1`

Date: 2026-11-16 (Asia/Shanghai)

This read-only check binds the game side of the canonical input profile. The live installation was not modified; the separate ignored `.build/pinned-inputs/sts2-0.113.1` directory contains only the 21 files required by the local input lock and is not submitted to Git.

| Input | Observed value | Evidence |
|---|---|---|
| Game root | `D:\SteamLibrary\steamapps\common\Slay the Spire 2` | Local installed game root |
| Release | `v0.113.1` | `D:\SteamLibrary\steamapps\common\Slay the Spire 2\release_info.json` |
| Branch | `v0.113.1` | `release_info.json` |
| Game commit | `d09d48e5` | `release_info.json` |
| Main assembly hash | `358281912` | `release_info.json` |
| `release_info.json` SHA-256 | `8157F563549C40A03AC60487954B3D3FD6C1177A089D0D4097105D525E776AE6` | `Get-FileHash -Algorithm SHA256` |
| Main assembly | `data_sts2_windows_x86_64\sts2.dll` | Installed game root |
| `sts2.dll` SHA-256 | `62ECBE91093E1FA862DE4329AAC865209DCB297804CAF0F0520D92D8C0B4A9C3` | `Get-FileHash -Algorithm SHA256` |
| Steam AppID | `2868840` | `D:\SteamLibrary\steamapps\appmanifest_2868840.acf` |
| Steam BuildID | `26660232` | `appmanifest_2868840.acf` (`buildid`) |
| Steam depot manifest | `8445808044584180628` | `appmanifest_2868840.acf` (`InstalledDepots.2868841.manifest`) |
| Steam app manifest SHA-256 | `3CBBADA5EC8D552D2ECE9C7B08737640875871EF6B4BA5FDA863B65A3AD2B84B` | `Get-FileHash -Algorithm SHA256` |

The checked values agree with the existing phase-zero recheck at [`docs/research/STS2_01131_PHASE0_RECHECK_20261116.md`](../research/STS2_01131_PHASE0_RECHECK_20261116.md). The older `0.111.0` and stale `0.113.0` records remain historical/affected evidence and are not renamed or reused.

## Reproduction

```powershell
$game = 'D:\SteamLibrary\steamapps\common\Slay the Spire 2'
Get-Content (Join-Path $game 'release_info.json')
Get-FileHash (Join-Path $game 'release_info.json') -Algorithm SHA256
Get-FileHash (Join-Path $game 'data_sts2_windows_x86_64\sts2.dll') -Algorithm SHA256
Get-Content 'D:\SteamLibrary\steamapps\appmanifest_2868840.acf'
```

Status: **PASS** for release identity verification. This report does not by itself certify Workshop snapshot completeness or runtime compatibility; those are separate phase-zero inputs.
