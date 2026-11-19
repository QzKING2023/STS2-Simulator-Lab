# Evidence retention and workspace storage policy

> **Superseded notice:** Sidecar `retention-manifest.json` generation, `backfill-run-retention-manifests.ps1` / `write-run-retention-manifest.ps1` / `test-evidence-retention.ps1`, scheduled cleanup wrappers, doc-reference scans, and hard byte/directory count blocks have been removed under [Defense Boundary Policy](DEFENSE_BOUNDARY_POLICY.md). `cleanup-workspace.ps1` now performs lightweight time-window cleanup under `.build/` with `-LiteralPath` and reparse-point safety. The text below is retained as historical M2 context.

This policy applies after the M2-6 fixed roster matrix and M2-8 acceptance report are published. It preserves the irreversible M2 boundary and keeps failed, partial, blocked, unsupported, runtime-failure, and unrun outcomes auditable.

## Evidence classes

| Class | Retain condition | Recovery pointer | Deletion condition |
| --- | --- | --- | --- |
| `canonical/retained` | The fixed game version, snapshot, dependency closure, configuration, collector, and producer identity are part of an accepted report or frozen input. | The producer `run-manifest.json`, build manifest, and the report path. | Never removed by routine cleanup. Replace only through a new canonical input and an append-only report. |
| `active revalidation` | The evidence is being rechecked against a new adapter, collector, game version, or dependency closure. | The current run manifest and the revalidation issue or handoff. | Retain until the revalidation closes and a superseded record has a replacement pointer.
| `superseded` | A newer compatible record exists and the old record is explicitly linked to it. | `replacementManifest` plus a local `recoveryPointer`. | Eligible only after the retention cutoff, reference scan, and explicit review. Failure classifications remain in the replacement history.
| `scratch/disposable` | Intermediate diagnostics, generated controls, failed staging, or other outputs that are reproducible from pinned inputs. | The command, issue, or source input used to regenerate it. | Eligible after the cutoff when unreferenced and within the cleanup limits.

The sidecar `retention-manifest.json` uses schema `evidence-retention-manifest/v1`. It records the class, terminal status, producer manifest, minimum evidence files, and recovery pointer. A producer manifest remains authoritative for execution facts. The sidecar never upgrades a terminal status.

Existing producer runs can be reviewed and migrated independently.

```powershell
pwsh -NoProfile -File tools/maintenance/backfill-run-retention-manifests.ps1
pwsh -NoProfile -File tools/maintenance/backfill-run-retention-manifests.ps1 -Apply -Confirm:$false
```

Backfill never overwrites an existing sidecar and does not delete evidence.

## Minimum retained evidence set

Every Mod/version run keeps the following files or an equivalent report reference.

- canonical input identity with game version, commit, snapshot digest, dependency closure, configuration, seed, adapter, and collector
- producer `run-manifest.json` and `build-manifest.json` when a native build was used
- process/result record, raw exit, and the evidence required by the declared flow/content gate
- failure, `Partial`, `Blocked`, `Unsupported`, `RuntimeFailure`, and `Unrun` records
- the report or handoff that explains the scope, status, and replay command

Logs and traces may be reduced to the files named by the manifest after the report is stable. A run must remain replayable from its canonical input, build manifest, declared command, and retained evidence set without preserving every generated intermediate file.

## Workspace inventory and cleanup

Generate a read-only inventory before cleanup.

```powershell
pwsh -NoProfile -File tools/maintenance/inventory-workspace.ps1
```

The inventory reports `run`, `native-build`, `snapshot`, `logs`, and `planning-docs` bytes and file counts. The cleanup command is review-first.

```powershell
pwsh -NoProfile -File tools/maintenance/cleanup-workspace.ps1 -DryRun
pwsh -NoProfile -File tools/maintenance/cleanup-workspace.ps1 -Apply -Confirm:$false
```

Cleanup protects `.build/runs`, `.build/pinned-inputs`, `local-mods`, source trees, Git metadata, paths referenced by tracked reports, and paths referenced by ignored run evidence. It only considers direct children of approved generated-output roots, skips reparse points, applies age and size limits, and stops when the candidate count exceeds `-MaxDeleteCount`. `-Force` acknowledges a reviewed size or count limit. `-Apply` is the explicit deletion action. A dry-run writes `.build/cleanup-workspace-last.json` and deletes nothing.

The scheduled task runs inventory before and after cleanup with a seven-day scratch/build cutoff, a 100 GiB logical deletion ceiling, a 200-directory count ceiling, and explicit `-Force` for that bounded automated window. Canonical and active evidence remain protected by path references and retention metadata. A failed inventory or cleanup leaves the log and returns a non-zero task result.

Cleanup is independent of M2 acceptance. It must not be run as part of the acceptance commit, and it must never be used to remove a failed or blocked row from a report.

## Verification after cleanup

Run the inventory again and execute the retention validator. The validator checks the fixed matrix, M2 report links, retention sidecars, and Core checks.

```powershell
pwsh -NoProfile -File tools/maintenance/inventory-workspace.ps1
pwsh -NoProfile -File tools/maintenance/test-evidence-retention.ps1
```

For a migration period, omit `-RequireRetentionManifests`. Enable it once all producer runs have a sidecar. A superseded record is invalid without both a replacement manifest and a recovery pointer.

## Version and input changes

Changing game version, snapshot digest, dependency closure, adapter, collector, or runtime condition creates affected evidence. The old evidence remains append-only and is classified `active revalidation` or `superseded` only when the replacement and recovery pointer are recorded. The 0.111.0 M2 evidence and Eleanor baseline remain separate from the 0.113.0 route.
