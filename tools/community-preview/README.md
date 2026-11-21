# Community diagnostic export

The preview exporter reads one completed native-run or Mod-worker evidence
directory and writes a sanitized bundle plus a review summary under `.build/`.
It performs no network or game/Mod execution.

```powershell
dotnet run --project tools/community-preview/SimulatorLab.CommunityPreview.csproj -- `
  --source native --input .build/runs/<run> --output .build/community-diagnostic/<run>

dotnet run --project tools/community-preview/SimulatorLab.CommunityPreview.csproj -- `
  --inspect .build/community-diagnostic/<run>
```

The exporter accepts `native`/`native-run` and `mod-worker`/`worker`. The
output contains `community-diagnostic-bundle.json` and
`community-diagnostic-summary.txt`; only the allowlisted projection is
written, so the source run directory is never archived.
