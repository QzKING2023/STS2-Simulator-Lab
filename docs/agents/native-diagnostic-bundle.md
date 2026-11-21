# Native diagnostic bundle work

Native-run diagnostic bundle adapters must read the producer records before
changing the Core projection. The producer writes are in
[`tools/native-run/run-native-slice.ps1`](../../tools/native-run/run-native-slice.ps1),
especially `Write-NativeRunEvidenceManifest` and the `process.json` writer.
Use [`tools/native-run/Program.cs`](../../tools/native-run/Program.cs) and
[`tools/native-run/NativeEvidence.cs`](../../tools/native-run/NativeEvidence.cs)
for result, trace, and lifecycle semantics.

The sanitized compatibility fixture in
[`tests/SimulatorLab.Core.Checks/Fixtures/native-run/`](../../tests/SimulatorLab.Core.Checks/Fixtures/native-run/)
is the committed producer-shaped input for adapter checks. It preserves the
native `profileLineage.producers` property and the selected result, process,
and trace records without shipping game or Mod bytes.

Run the focused probe with:

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release -- --validate-native-diagnostic-bundle
```

For bounded review work, wait once with a meaningful timeout for the review
batch, then send one follow-up only if it has not reached a terminal result.
Avoid repeated short polling unless the code changes after review.
