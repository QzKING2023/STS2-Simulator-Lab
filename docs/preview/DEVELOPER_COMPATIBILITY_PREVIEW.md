# Developer Compatibility Preview

The Developer Compatibility Preview is a local, profile-bound run and
diagnostic tool for Mod authors. The first preview targets the current
canonical-input profile:

`sts2-0.113.1-workshop-snapshot-20261116-135113`

The profile document is
[`docs/reports/phase0-canonical-input-profile-01131-current.json`](../reports/phase0-canonical-input-profile-01131-current.json).
It names the game input, Workshop snapshot, dependency closure, configuration,
seeds, collector, and adapter that give a result its meaning. A changed game
input, snapshot, collector, or adapter is a new preview/report version; it does
not rewrite earlier reports.

## What the package contains

The release package contains the Lab source, the prebuilt preview runner, this
instruction set, the local export command, [`LICENSE`](../../LICENSE), and
[`THIRD_PARTY_NOTICES.md`](../../THIRD_PARTY_NOTICES.md). Users supply their
own legally obtained game files and Mods. The package never contains game
files, Mod DLL/PCK/resource payloads, saves, decompiled sources, or private
research artifacts. See [`PREVIEW_PACKAGE_MANIFEST.json`](PREVIEW_PACKAGE_MANIFEST.json)
for the included and excluded paths.

Maintainers can assemble the package with the bundled packaging command:

```powershell
pwsh -NoProfile -File tools/community-preview/package-preview.ps1 `
  -OutputDirectory .build/community-preview-package
```

The command publishes the community preview as a single-file Windows runner
when `-RunnerPath` is omitted. An already-built runner can be supplied with
`-RunnerPath`; either way, only that runner executable is copied into the
package.

## Run and export locally

Run the preview with the supplied runner and your own game/Mod inputs. The
runner executes the selected Mod in an isolated process and writes local run
evidence under `.build/`. The process boundary is an execution boundary, not
an operating-system sandbox for hostile code. Choose only Mods you trust.

To export one completed native or Mod-worker run, use the bundled command from
the repository root:

```powershell
pwsh -NoProfile -File tools/community-preview/export-community-diagnostic.ps1 `
  -Source native -InputDirectory .build/runs/<run> `
  -OutputDirectory .build/community-diagnostic/<run>
```

For a Mod-worker result, set `-Source mod-worker` and point
`-InputDirectory` at that worker output directory. The output directory must
be below `.build/`. The command writes only
`community-diagnostic-bundle.json` and
`community-diagnostic-summary.txt`; it never archives the source run
directory. Inspect the bundle before attaching it to an Issue:

```powershell
pwsh -NoProfile -File tools/community-preview/export-community-diagnostic.ps1 `
  -InspectPath .build/community-diagnostic/<run>
```

The summary shows the profile, Mod and dependency metadata, classification,
reproduction parameters, lineage, and counts for excluded content. Excluded
content includes absolute paths, user/account identifiers, Steam/save data,
source, binaries/resources, and arbitrary unapproved files. A permitted
relative evidence reference can remain, but the original file is not copied.

## Result vocabulary

The bundle keeps these outcomes distinct:

- `PASS` means a completed run produced the observed result. A native
  `RunVictory` or `Death` is retained separately as the terminal observation.
- `PARTIAL` means an acceptance surface or declared content unit remains
  incomplete.
- `UNSUPPORTED` means the required semantics are outside the preview boundary.
- `RuntimeFailure` means the native or worker process failed.
- `EnvironmentBlocked` means the local boundary prevented the run.
- `Unrun` means the selected input did not execute.

Budget, invalid-action, data, engine, cancellation, and interruption stops are
retained as stop reasons. None of these stops is relabeled as a native terminal
or as accepted compatibility evidence.

`Telemetry` in the preview means local measurements and classifications used
for diagnosis. The runner and exporter make no network request, automatic
upload, background collection, or anonymous usage report.

## Submit a diagnostic bundle

Use the fixed **Community diagnostic bundle** Issue form. Attach the inspected
`community-diagnostic-bundle.json`, name the profile and collector, identify the
Mod and dependency closure, and include the seed, scenario, configuration, and
steps that reproduce the result. Select one handling category: collection,
reproduction, or classification. The form asks for `needs-triage` handling;
the workflow promises triage activity and does not promise a repair-time SLA.

A submitted bundle is a **Triage submission**. Maintainers preserve it as
received and may classify it for follow-up. It enters the evidence matrix only
after a maintainer reproduces it with the same canonical-input profile and
collector. The original submission and the reproduced result remain separate,
so a new profile or collector creates a new report version without rewriting
history.

## Release gate

Before publishing a package, the release maintainer records:

1. one current-profile native or Mod-worker vertical slice;
2. a successful export, inspection, and redaction check;
3. one maintainer reproduction of a known failure; and
4. passing Core contract checks.

The gate validates the preview surface. It does not claim broad compatibility,
retail UI/save equivalence, an OS sandbox, or a stable public Mod SDK.
