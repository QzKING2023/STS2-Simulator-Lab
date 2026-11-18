# STS2 0.113.0 game input research

- Wayfinder map: [#23](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/23)
- Research ticket: [#24](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/24)
- Scope: determine the exact locally available `0.113.0` game identity and whether the local inputs are ready to become a new canonical-input profile.
- Method: local primary files only; no game launch, Workshop mutation, snapshot copy, or code change.

## Findings

### Exact game identity is locally available

The installed public-beta game root is `D:\SteamLibrary\steamapps\common\Slay the Spire 2`. Its `release_info.json` reports:

| Field | Value |
| --- | --- |
| version | `v0.113.0` |
| commit | `16ac0fe3` |
| branch | `v0.113.0` |
| release date | `2026-11-12T18:09:24+00:00` |
| main assembly hash | `2138858832` |
| `release_info.json` SHA-256 | `11F45A10FF1975DD6D6E2D520BAA53A3C686DA0CA9A2DBC14265135B47ADF573` |

Source: [`D:\SteamLibrary\steamapps\common\Slay the Spire 2\release_info.json`](D:/SteamLibrary/steamapps/common/Slay%20the%20Spire%202/release_info.json).

Steam's app manifest identifies AppID `2868840`, app name `Slay the Spire 2`, `buildid` `26625880`, and the selected branch `public-beta` in both `UserConfig.BetaKey` and `MountedConfig.BetaKey`.

Source: [`D:\SteamLibrary\steamapps\appmanifest_2868840.acf`](D:/SteamLibrary/steamapps/appmanifest_2868840.acf). The manifest SHA-256 at inspection was `6545F99ABEC52B866B2AA9A46BE6A578998EE796D4DAD78FB63D3F7FD9EFFB43`.

### Repository does not yet contain a pinned 0.113.0 game input

The only repository game pin is `.build/pinned-inputs/sts2-0.111.0/release_info.json`, reporting `v0.111.0`, commit `41cef1ea`, and main assembly hash `222455745`. There is no `.build/pinned-inputs/sts2-0.113.0/release_info.json`.

Sources:

- [`D:\STS2-Simulator-Lab\.build\pinned-inputs\sts2-0.111.0\release_info.json`](../../.build/pinned-inputs/sts2-0.111.0/release_info.json)
- The absence of `D:\STS2-Simulator-Lab\.build\pinned-inputs\sts2-0.113.0\release_info.json` was checked directly.

The repository's retained Mod snapshots are `workshop-snapshot-20261106-163352` and the separate Ryoshu beta snapshot from `2026-11-10`; neither is a `0.113.0` snapshot.

Sources:

- [`local-mods/`](../../local-mods)
- [`docs/mods/stage-reports/m2-8-acceptance-and-next-route-20261113.md`](../mods/stage-reports/m2-8-acceptance-and-next-route-20261113.md)

### Workshop inputs exist, but are not stable enough to freeze yet

The local Workshop root is `D:\SteamLibrary\steamapps\workshop\content\2868840` and currently contains 23 installed item directories. The Workshop state file reports `SizeOnDisk=7182549433`, `LastBuildID=26625880`, `NeedsDownload=0`, but **`NeedsUpdate=1`**.

Source: [`D:\SteamLibrary\steamapps\workshop\appworkshop_2868840.acf`](D:/SteamLibrary/steamapps/workshop/appworkshop_2868840.acf), SHA-256 at inspection `C3BBBFF333F225F8C056B8375C9B516CEF00FA40D2ED5D4AD5529BCA004C78B2`.

The state file also shows manifest drift between `WorkshopItemsInstalled` and `WorkshopItemDetails` for at least some subscriptions. For example, item `3737336234` has installed manifest `706513069222962315` while its latest manifest is `8033321200757554807`. This makes the live Workshop root unsuitable as a canonical input until updates settle and a read-only snapshot is captured.

Representative updated item directories include:

- `3747602295` (RitsuLib files updated `2026-11-13`)
- `3747952763` (ATA_IronClad files updated `2026-11-13`)
- `3763951274` (Ryoshu files updated `2026-11-13`)

These are observations of the live Workshop cache, not acceptance evidence.

## Readiness and blocking conclusion

- **Game identity:** ready to seed a profile with `v0.113.0 / 16ac0fe3 / 2138858832`, Steam AppID `2868840`, build `26625880`, and the recorded input-file hashes.
- **Repository pin:** blocked; a new `.build/pinned-inputs/sts2-0.113.0` profile does not exist.
- **Mod snapshot:** blocked for canonical use while Steam reports `NeedsUpdate=1` and installed/latest Workshop manifests differ. Do not point runners at the live Workshop directory.
- **Next safe step:** wait for the beta/Workshop update state to settle, then capture a read-only `0.113.0` game input profile and a new Mod snapshot/manifest with dependency closure, configuration, collector/adapter versions, and digests. Keep all `0.111.0` inputs append-only.

This ticket supplies the exact game identity and the environmental blocker; it does not claim that the new canonical profile has been created.
