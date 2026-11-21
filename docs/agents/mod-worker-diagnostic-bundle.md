# Mod-worker diagnostic bundle work

Mod-worker diagnostic bundle adapters must read the producer contract before
changing the Core projection. The producer writes are in
[`tools/mod-worker/Program.cs`](../../tools/mod-worker/Program.cs), with the
shared JSON records in
[`src/SimulatorLab.Core/Mods/ModWorkerContracts.cs`](../../src/SimulatorLab.Core/Mods/ModWorkerContracts.cs)
and the output boundary in
[`src/SimulatorLab.Core/Mods/ModWorkerOutputBoundary.cs`](../../src/SimulatorLab.Core/Mods/ModWorkerOutputBoundary.cs).
The run manifest carries the reproduction metadata (`modVersion`, `scenario`,
and `configuration`) alongside the seed and input digest; keep those fields
aligned when changing the producer or adapter.

The Core seam is
[`src/SimulatorLab.Core/ModWorkerDiagnosticBundleAdapter.cs`](../../src/SimulatorLab.Core/ModWorkerDiagnosticBundleAdapter.cs).
Its checks use synthetic protocol records and a temporary producer-shaped
directory; they never load Mod assemblies or copy worker output bytes.

Run the focused probe with:

```powershell
dotnet run --project tests/SimulatorLab.Core.Checks/SimulatorLab.Core.Checks.csproj -c Release -- --validate-mod-worker-diagnostic-bundle
```
