# 阶段 5：Watcher 奖励、离战与 teardown seam

本文件记录阶段 5 的奖励/离战/teardown 公共证据 seam。它只接受隔离进程产生的标量观察，不携带 Godot 对象、Mod 程序集或 CVC 内容。

## Canonical input

- 游戏：`v0.113.1`，commit `d09d48e5`，main assembly hash `358281912`
- profile：`sts2-0.113.1-workshop-snapshot-20261116-135113`
- profile digest：`bb2bbf9dfea0171911d1411a4dc6de1f2db269d09b3347ff3bbdcd1ec764955a`
- evidence schema：`watcher-stage5-reward-teardown/v1`

## Implemented seam

[`WatcherStage5RewardTeardown.cs`](../../src/SimulatorLab.Core/Mods/WatcherStage5RewardTeardown.cs) validates profile/build/snapshot lineage, reward choices, negative canonical card costs, leave-combat and teardown flags, and primary/repeat/replay digests. `WatcherStage5Evaluator` reports `flow gate`、`content gate`、`stability gate` separately and aggregates only from those three gates.

The six observed Watcher token cards with canonical cost `-1` are represented as generated-token observations. Until a legal standard-model representation and lifecycle evidence exist, the content gate is deterministically `Unsupported` with stable code `WATCHER-TOKEN-COST-UNSUPPORTED`; the seam does not coerce them into ordinary playable cards.

## Evidence boundary

This change adds a machine-checkable contract only. No fresh native Watcher process evidence is claimed here. A report that omits a required event, native build identity, profile lineage, or replay digest remains `RuntimeFailure`/`Partial` with the missing field retained as a reproduction gap. The current profile snapshot does not silently import the historical `0.111.0` Watcher evidence.

## Verification

```powershell
dotnet build src/SimulatorLab.Core/SimulatorLab.Core.csproj -c Release --no-restore
git diff --check
```
