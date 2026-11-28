# Stats Cohort Mode Throughput & Memory Benchmark Report (Prototype)

- **Wayfinder Map**: [#58](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/58)
- **Prototype Ticket**: [#65](https://github.com/QzKING2023/STS2-Simulator-Lab/issues/65)
- **Validated Decision**: `docs/adr/0017-workbench-stats-worker-pool-and-lifecycle.md`
- **Date**: 2026-11-28
- **Environment**: Windows 11, 24 logical CPUs, 31.5 GB RAM, `.NET 9.0` Release build (`BenchWorker.csproj`, `!SOLVER_GATE`), local STS2 `v0.114.0` (`commit a7b9a9c0`).
- **Configuration**: Zero `CombatSolver`, zero `Program.State()`/`StateStamp()`/`trace.jsonl` serialization, realistic in-memory typed `CombatHistory` telemetry aggregation (`BenchTelemetryAccumulator`), player-visible combat/map/reward policy, full `DEFENSE_BOUNDARY_POLICY.md` offline isolation (`MemorySaveStore`, `HeadlessGodot`, `GodotNativeTripwire`, `TaskHelper.UnobservedFault`).

---

## 1. Cold Boot Breakdown & Fresh-Process Baseline

Single-worker cold boot (`~1.05–1.30s`, mean `1.20s`; `~1.85s` under 16-way launch contention):

| Boot Phase | Elapsed (ms) | Share |
| --- | ---: | ---: |
| `HeadlessGodot.Install` + `SkipGodotNodeStaticConstructors` | 631.2 | 51.5% |
| `GameBootstrap.InitializeStaticState` (`ModelDb.Init`, etc.) | 300.0 | 24.5% |
| `GameBootstrap.ApplyGodotBypasses` | 199.0 | 16.2% |
| Minimal offline/presentation Harmony patches | 68.6 | 5.6% |
| `GodotNativeTripwire.Install` | 21.3 | 1.7% |
| **Total in-process boot** | **1,225.5** | **100%** |

Fresh-process-per-run (`5` sequential processes each):

| Workload | Fresh Throughput | Avg Wall / Task | Pooled Single-Worker Steady (E2E) | Speedup |
| --- | ---: | ---: | ---: | ---: |
| `Encounter cohort` (`ENCOUNTER.NIBBITS_WEAK`, avg 5.2 turns, 12.2 cards) | **0.65 /s** | 1.544 s | **52.45 /s** (45.87 /s over 500 enc in 10.90 s) | **~81×** |
| `Full-run cohort` (Ironclad natural Act 0–2, avg 5.24 combats, 11.24 floors, 98.6 cards) | **0.51 /s** | 1.962 s | **4.67 /s** (4.20 /s over 50 runs in 11.90 s, 0 FlowStop) | **~9.2×** |

Per-task latency breakdown in pooled single worker:
- **Encounter (`500` runs)**: `mean = 18.88 ms` (`p50 = 15.63 ms`, `p90 = 31.03 ms`, `p99 = 32.00 ms`) = **`execMean 5.20 ms` (`p50 3.09 ms`) + `resetMean 13.68 ms` (`p50 12.92 ms`)**.
- **Full-run (`50` runs)**: `mean = 212.99 ms` (`p50 = 155.01 ms`, `p90 = 400.01 ms`, `p99 = 855.21 ms`) = **`execMean 198.90 ms` (`p50 139.28 ms`) + `resetMean 14.09 ms`**.

---

## 2. Clean-Reset Determinism & Memory Soak

### Determinism (`ResetRunScope()` vs. Fresh Process)
- **Encounter (`DET-ENC-1`)**: Fresh run #0 == Pooled indices `0`, `250`, `499` -> **PASS (`0` diffs)**.
- **Full-run (`DET-RUN-1`)**: Fresh run #0 == Pooled indices `0`, `25`, `49` -> **PASS (`0` diffs)** (exact match: `Death`, `act=0`, `floor=14`, `finalHp=0`, `combats=7`, `turns=53`, `cardsPlayed=133`, `directDamage=507`, `blockGained=335`, `unblockedDamageTaken=213`).

### Single-Worker Memory Curve (500 Encounters)
| Completed | Working Set (MB) | Private Bytes (MB) | Peak WS (MB) | GC Heap (MB) | Gen0 / Gen1 / Gen2 |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 0 (boot) | 116.08 | 60.06 | 116.08 | 22.91 | 11 / 3 / 1 |
| 50 | 131.20 | 66.64 | 131.20 | 22.21 | 23 / 5 / 2 |
| 150 | 136.43 | 68.01 | 136.43 | 24.27 | 45 / 5 / 2 |
| 250 | 138.32 | 68.30 | 138.36 | 37.51 | 66 / 5 / 2 |
| 400 | 138.41 | 68.37 | 138.41 | 33.77 | 98 / 5 / 2 |
| 500 | **136.07** | **66.04** | **138.41** | 28.39 | 120 / 5 / 2 |

### Single-Worker Memory Curve (50 Full Runs)
| Completed | Working Set (MB) | Private Bytes (MB) | Peak WS (MB) | GC Heap (MB) | Gen0 / Gen1 / Gen2 |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 0 (boot) | 115.42 | 59.78 | 115.42 | 22.94 | 11 / 3 / 1 |
| 10 | 137.93 | 72.48 | 139.46 | 24.95 | 66 / 7 / 2 |
| 20 | 134.11 | 66.16 | 140.11 | 36.89 | 131 / 8 / 2 |
| 30 | 139.05 | 68.29 | 140.11 | 28.65 | 186 / 17 / 3 |
| 40 | 150.15 | 77.27 | 150.15 | 32.59 | 263 / 24 / 3 |
| 50 | **151.30** | **78.08** | **151.30** | 40.24 | 316 / 25 / 3 |

---

## 3. Multi-Process Scaling (`P = 1, 2, 4, 8, 12, 16`)

### `Encounter cohort` (200 encounters/worker, 0 FlowStops across 8,600 encounters)
| Workers ($P$) | Total | Wall (s) | Steady Rate | E2E Rate | Scaling vs $P=1$ | Efficiency | Peak WS / Worker | Agg Private (Sum WS) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 200 | 6.17 | 41.99 /s | 32.41 /s | 1.00× | 100% | 138.4 MB | 68.3 MB (138 MB) |
| 2 | 400 | 6.18 | 84.61 /s | 64.68 /s | 2.01× | 101% | 138.5 MB | 137.2 MB (277 MB) |
| 4 | 800 | 6.48 | 157.19 /s | 123.53 /s | 3.74× | 94% | 140.1 MB | 273.9 MB (549 MB) |
| 8 | 1,600 | 6.97 | **304.42 /s** | 229.57 /s | 7.25× | **91%** | 138.4 MB | 542.0 MB (1.10 GB) |
| 12 | 2,400 | 7.56 | **417.39 /s** | 317.28 /s | 9.94× | **83%** | 142.4 MB | 818.2 MB (1.66 GB) |
| 16 | 3,200 | 8.74 | **484.68 /s** | 365.98 /s | 11.54× | 72% | 139.1 MB | 1,059.0 MB (2.18 GB) |

### `Full-run cohort` (15 runs/worker, 605 total runs)
| Workers ($P$) | Total | Clean Workers | Sum Steady Rate (Clean Est.) | Batch Wall (s) | Peak WS / Worker | Agg Private (Sum WS) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 15 | 1/1 | 3.45 /s | 5.86 | 139.1 MB | 72.0 MB (139 MB) |
| 2 | 30 | 2/2 | 6.89 /s | 5.96 | 141.5 MB | 136.3 MB (278 MB) |
| 4 | 60 | 2/4 | 8.14 /s (11.19 /s) | 14.04* | 151.3 MB | 287.3 MB (587 MB) |
| 8 | 120 | 8/8 | **21.73 /s** (batch 19.80 /s, e2e 15.48 /s) | **7.75** | 151.1 MB | 570.8 MB (1.17 GB) |
| 12 | 180 | 10/12 | **31.21 /s** (32.31 /s) | 14.30* | 150.2 MB | 811.4 MB (1.70 GB) |
| 16 | 240 | 15/16 | **34.24 /s** (35.27 /s) | 14.73* | 150.9 MB | 1,126.4 MB (2.30 GB) |

*\*Batch wall included 5s combat-boundary timeouts on 4/605 seeds (`0.66%`) under static per-worker sharding, empirically validating dynamic per-task queue dispatch + immediate dirty-worker discard in ADR-0014 / ADR-0017.*
