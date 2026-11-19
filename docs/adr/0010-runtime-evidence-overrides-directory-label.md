# ADR-0010: Runtime evidence outranks a missing patch directory

## Status

Accepted on 2026-11-19 for the `0.113.1` re-adaptation route.

## Context

The current Workshop snapshot labels `P3MakotoMod` and `STS2-RitsuLib` with `0.113.0` compatibility information while the actual `0.113.1` game process can load them, run them, and complete a full run. `RandomForeseer` also exposes package build directories that are not game patch identities. Treating every directory label as an exact game target created a false `SNAPSHOT-VARIANT-UNSUPPORTED` stop.

## Decision

1. Keep exact directory selection as the default. A missing exact directory remains unsupported when no runtime observation exists.
2. Add `mod-runtime-compatibility-evidence/v1`. The evidence is bound to the canonical profile, runtime family, data profile, snapshot digests, observed Mod IDs, selected directory, file digests, collector, and run terminal.
3. Allow the resolver to select an existing family variant only when that evidence validates and names one cataloged directory uniquely. The result uses `SelectionMode=runtime-evidence`, keeps the original directory label in `SourceVariantTargetGameVersion`, and records the evidence ID.
4. Do not treat runtime evidence as complete content compatibility. Role-bearing Mods still require flow, content, and stability gates. Patch-level data correctness remains bound to the data profile.
5. Preserve old unsupported reports as historical evidence. They describe the earlier preflight input that lacked a runtime observation and are not rewritten.

## Consequences

The actual runtime result becomes authoritative for deciding whether a directory label blocks execution. Future package updates still fail closed until a new profile-bound observation or an exact directory is recorded. A directory cannot be silently renamed, substituted by nearest-version matching, or accepted from a mismatched profile.
