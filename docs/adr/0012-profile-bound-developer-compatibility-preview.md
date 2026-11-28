# ADR-0012: Publish a profile-bound developer compatibility preview

## Status

Accepted on 2026-11-21.

## Context

Waiting for every Mod author to publish an update makes compatibility coverage serial and expensive, while the Lab already has profile-bound evidence and isolated native execution. The repository also requires offline operation, disables real telemetry, and does not yet have a stable public Mod SDK.

## Decision

Publish a developer compatibility preview that anyone in the Mod community may download. The first preview is bound to the current `0.113.1` canonical-input profile and ships Lab source, a prebuilt runner, instructions, and an explicit diagnostic-bundle export command; users supply their own game and Mods. It does not promise compatibility for every Mod and does not promote the current internal boundary to a stable SDK.

The core remains offline. A user may explicitly export a sanitized community diagnostic bundle containing permitted profile, Mod/dependency metadata, classifications, reproduction parameters, and trace data, then upload it through the public Issue workflow. The bundle must exclude game or Mod binaries, source, saves, Steam identity, and absolute paths. `Telemetry` continues to mean local run measurement; it does not mean automatic upload.

Community submissions enter triage only. They can enter the evidence matrix only after maintainers reproduce them under the same canonical-input profile and collector. The runner may execute user-supplied Mods in an isolated process, but the preview is not an OS sandbox for hostile code.

Before public download, the preview must have one end-to-end vertical slice for the current profile, including runner execution, bundle export and redaction, one maintainer-reproduced known failure, and passing Core checks. Profile changes produce a new preview and report version; earlier reports are not rewritten. The public Issue workflow promises collection, reproduction, and classification, without a repair-time commitment for every Mod.

## Consequences

- Community authors can test in parallel and provide structured evidence without sending game or Mod artifacts to the project.
- Compatibility claims remain bounded by profile and maintainer reproduction instead of by anecdotal reports or download scope.
- The preview adds a support and triage surface, but it avoids a background service, a premature SDK contract, and a claim that arbitrary third-party code is sandboxed.
