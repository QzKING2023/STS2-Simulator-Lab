// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Interactive client-only state machine simulating SSE worker progress, checkups, A/B diff, and Audit Repro handoff.

import { useEffect, useMemo, useState } from 'react';
import {
  CHECKUP_MOD_INCOMPATIBLE,
  CHECKUP_PASS_WITH_WARNINGS,
  COHORT_CANDIDATE,
  COMPARE_REPORT,
  GAME_INSTALLS,
  HISTORY_ITEMS,
} from './mockData';
import type {
  ActiveCohortJob,
  AuditReproState,
  CheckupDepth,
  CheckupResult,
  CohortLaunchConfig,
  CohortSummary,
  CompareReport,
  WorkerLane,
} from './types';

function createWorkers(count: number): WorkerLane[] {
  return Array.from({ length: count }, (_, idx) => ({
    id: `W${idx + 1}`,
    status: 'running',
    completed: 0,
    currentSeed: 104800 + idx,
    ramMb: 136 + (idx % 4) * 4,
    recycles: 0,
  }));
}

export function useWorkbenchSim() {
  const [selectedGameId, setSelectedGameId] = useState(GAME_INSTALLS[0].id);
  const [checkupDepth, setCheckupDepth] = useState<CheckupDepth>('quick');
  const [checkupScenario, setCheckupScenario] = useState<'warn' | 'fail'>('fail');
  const [checkupRunning, setCheckupRunning] = useState(false);
  const [checkupStageTick, setCheckupStageTick] = useState<number>(3);

  const activeGame = useMemo(
    () => GAME_INSTALLS.find((g) => g.id === selectedGameId) ?? GAME_INSTALLS[0],
    [selectedGameId],
  );

  const checkupResult: CheckupResult = useMemo(() => {
    const base = checkupScenario === 'fail' ? CHECKUP_MOD_INCOMPATIBLE : CHECKUP_PASS_WITH_WARNINGS;
    if (!checkupRunning) {
      return { ...base, depth: checkupDepth };
    }
    return {
      ...base,
      depth: checkupDepth,
      stages: base.stages.map((s) => {
        if (s.stage < checkupStageTick) return s;
        if (s.stage === checkupStageTick) return { ...s, status: 'running' as const };
        return { ...s, status: 'pending' as const };
      }),
    };
  }, [checkupScenario, checkupDepth, checkupRunning, checkupStageTick]);

  const runCheckup = (scenarioOverride?: 'warn' | 'fail') => {
    if (scenarioOverride) setCheckupScenario(scenarioOverride);
    setCheckupRunning(true);
    setCheckupStageTick(1);
  };

  useEffect(() => {
    if (!checkupRunning) return;
    const t1 = window.setTimeout(() => setCheckupStageTick(2), 450);
    const t2 = window.setTimeout(() => setCheckupStageTick(3), 1000);
    const t3 = window.setTimeout(() => setCheckupRunning(false), 1600);
    return () => {
      window.clearTimeout(t1);
      window.clearTimeout(t2);
      window.clearTimeout(t3);
    };
  }, [checkupRunning]);

  // Cohort Launch & Live SSE simulation
  const [launchConfig, setLaunchConfig] = useState<CohortLaunchConfig>({
    cohortKind: 'full-run',
    targetEncounterId: 'ENC_ACT2_AUTOMATON_BOSS',
    sampleCount: 500,
    seedStart: 104800,
    policyPreset: 'balanced',
    draftMode: 'explore',
    usePolicyHint: true,
    policyHintPath: 'D:\\Mods\\FrostbladeMod\\workbench-policy-hint.json',
    workers: 8,
    gameVersion: '0.114.0',
    modVersion: '0.4.2-dev',
  });

  const [history, setHistory] = useState<CohortSummary[]>(HISTORY_ITEMS);
  const [selectedJobId, setSelectedJobId] = useState<string>(COHORT_CANDIDATE.jobId);

  const [activeJob, setActiveJob] = useState<ActiveCohortJob>({
    jobId: 'job-live-idle',
    status: 'idle',
    config: launchConfig,
    completedRuns: 0,
    targetRuns: 500,
    throughputPerSec: 0,
    elapsedSec: 0,
    liveCompletedWinRate: 58.4,
    liveFlowStops: 0,
    workers: createWorkers(8).map((w) => ({ ...w, status: 'idle' })),
    logs: [
      { ts: '17:42:01', level: 'info', msg: 'ABI-resilient worker 自检通过 (sts2.dll 0.114.0, P=8)' },
      { ts: '17:42:16', level: 'info', msg: '上次队列 job-20261128-v042 已完结：500/500 局 (32.1 runs/s)' },
    ],
  });

  const startCohort = () => {
    const jobId = `job-${new Date().toISOString().slice(11, 19).replaceAll(':', '')}`;
    const target = launchConfig.sampleCount;
    setActiveJob({
      jobId,
      status: 'running',
      config: { ...launchConfig, gameVersion: activeGame.version },
      completedRuns: 0,
      targetRuns: target,
      throughputPerSec: launchConfig.cohortKind === 'encounter' ? 395.2 : 29.4,
      elapsedSec: 0,
      liveCompletedWinRate: 56.0,
      liveFlowStops: 0,
      workers: createWorkers(launchConfig.workers),
      logs: [
        {
          ts: new Date().toTimeString().slice(0, 8),
          level: 'info',
          msg: `启动 ${launchConfig.cohortKind === 'full-run' ? 'Full-run' : 'Encounter'} 队列 (${target} 局, P=${launchConfig.workers}, ${launchConfig.policyPreset}/${launchConfig.draftMode})`,
        },
        {
          ts: new Date().toTimeString().slice(0, 8),
          level: 'info',
          msg: launchConfig.usePolicyHint
            ? '已加载声明式 workbench-policy-hint.json (schema 校验通过，0 未知 ID 警告)'
            : '零配置玩家可见基线策略 (无 Policy Hint)',
        },
      ],
    });
  };

  const cancelCohort = () => {
    setActiveJob((prev) => {
      if (prev.status !== 'running') return prev;
      const kept = Math.max(prev.completedRuns, 12);
      const cancelledSummary: CohortSummary = {
        ...COHORT_CANDIDATE,
        jobId: prev.jobId,
        label: `v0.4.2-dev 中途取消 (${kept}/${prev.targetRuns} 局)`,
        cohortKind: prev.config.cohortKind,
        status: 'cancelled',
        createdAt: `2026-11-28 ${new Date().toTimeString().slice(0, 5)}`,
        pinned: false,
        tags: ['partial', 'cancelled'],
        policyPreset: prev.config.policyPreset,
        draftMode: prev.config.draftMode,
        policyHintId: prev.config.usePolicyHint ? 'frostblade-v1' : null,
        totalRuns: kept,
        completedWinRate: prev.liveCompletedWinRate,
        flowStopRate: Number(((prev.liveFlowStops / kept) * 100).toFixed(2)),
      };
      setHistory((h) => [cancelledSummary, ...h]);
      setSelectedJobId(cancelledSummary.jobId);
      return {
        ...prev,
        status: 'cancelled',
        workers: prev.workers.map((w) => ({ ...w, status: 'idle' })),
        logs: [
          ...prev.logs,
          {
            ts: new Date().toTimeString().slice(0, 8),
            level: 'warn',
            msg: `已收到取消信号：通过 Named Pipe 排空并安全终止 Job Object，保留 ${kept} 条已完结 cohort_runs (PARTIAL_COHORT)`,
          },
        ],
      };
    });
  };

  useEffect(() => {
    if (activeJob.status !== 'running') return;
    const timer = window.setInterval(() => {
      setActiveJob((prev) => {
        if (prev.status !== 'running') return prev;
        const step = prev.config.cohortKind === 'encounter' ? Math.ceil(prev.targetRuns / 14) : Math.ceil(prev.targetRuns / 18);
        const nextCompleted = Math.min(prev.targetRuns, prev.completedRuns + step);
        const done = nextCompleted >= prev.targetRuns;
        const addFault = nextCompleted % 73 < step ? 1 : 0;
        const nextFaults = prev.liveFlowStops + addFault;
        const nextWin = Number((57.2 + Math.sin(nextCompleted / 45) * 1.9).toFixed(2));
        const nextLogs = [...prev.logs];
        if (addFault > 0) {
          const faultSeed = prev.config.seedStart + nextCompleted;
          nextLogs.push({
            ts: new Date().toTimeString().slice(0, 8),
            level: 'err',
            msg: `W3 捕获 FlowStop:Crash (Seed #${faultSeed}) -> 立即丢弃脏 Worker 并自动重启新进程`,
          });
        }
        if (done) {
          nextLogs.push({
            ts: new Date().toTimeString().slice(0, 8),
            level: 'info',
            msg: `队列完成 ${nextCompleted}/${prev.targetRuns} 局，已写入 workbench.db (WAL) 与 summary.json`,
          });
          const newSummary: CohortSummary = {
            ...COHORT_CANDIDATE,
            jobId: prev.jobId,
            label: `${prev.config.modVersion} 新跑队列 (${prev.targetRuns} 局)`,
            cohortKind: prev.config.cohortKind,
            status: 'completed',
            createdAt: `2026-11-28 ${new Date().toTimeString().slice(0, 5)}`,
            pinned: false,
            tags: [prev.config.cohortKind, prev.config.draftMode],
            policyPreset: prev.config.policyPreset,
            draftMode: prev.config.draftMode,
            policyHintId: prev.config.usePolicyHint ? 'frostblade-v1' : null,
            totalRuns: prev.targetRuns,
            completedWinRate: nextWin,
          };
          setHistory((h) => [newSummary, ...h]);
          setSelectedJobId(newSummary.jobId);
        }
        return {
          ...prev,
          status: done ? 'completed' : 'running',
          completedRuns: nextCompleted,
          elapsedSec: Number((prev.elapsedSec + 0.35).toFixed(1)),
          throughputPerSec:
            prev.config.cohortKind === 'encounter'
              ? Number((412 + Math.sin(nextCompleted) * 14).toFixed(1))
              : Number((31.8 + Math.cos(nextCompleted) * 1.6).toFixed(1)),
          liveCompletedWinRate: nextWin,
          liveFlowStops: nextFaults,
          workers: prev.workers.map((w, idx) => ({
            ...w,
            status: done
              ? 'idle'
              : addFault > 0 && idx === 2
                ? 'respawned'
                : nextCompleted % 100 < step && idx === 0
                  ? 'recycling'
                  : 'running',
            completed: Math.floor(nextCompleted / prev.workers.length) + (idx === 0 ? nextCompleted % prev.workers.length : 0),
            currentSeed: prev.config.seedStart + nextCompleted + idx,
            ramMb: 136 + ((nextCompleted + idx * 7) % 16),
            recycles: Math.floor(nextCompleted / (prev.workers.length * 100)),
          })),
          logs: nextLogs.slice(-12),
        };
      });
    }, 350);
    return () => window.clearInterval(timer);
  }, [activeJob.status]);

  const selectedCohort = useMemo(
    () => history.find((h) => h.jobId === selectedJobId) ?? COHORT_CANDIDATE,
    [history, selectedJobId],
  );

  // Compare state
  const [policyDriftSim, setPolicyDriftSim] = useState(false);
  const [optInBalanceGate, setOptInBalanceGate] = useState(false);

  const compareReport: CompareReport = useMemo(() => {
    return {
      ...COMPARE_REPORT,
      balanceShift: {
        ...COMPARE_REPORT.balanceShift,
        optInGateTriggered: optInBalanceGate,
      },
      alignmentWarnings: COMPARE_REPORT.alignmentWarnings.map((w) =>
        w.code === 'POLICY_DRIFT' ? { ...w, active: policyDriftSim } : w,
      ),
    };
  }, [policyDriftSim, optInBalanceGate]);

  // Audit repro drawer state
  const [repro, setRepro] = useState<AuditReproState>({
    open: false,
    sourceJobId: 'job-20261128-v042',
    sourceContext: 'A/B Seed Flip · Completed -> Crash',
    seed: 104829,
    encounterName: '古铜机偶 (Act 2 Boss)',
    running: false,
    modChangedSinceCohort: true,
    verdict: 'Reproduced',
    repeatCheck: false,
    cliCommand: 'sts2-workbench-cli repro --from-job job-20261128-v042 --seed 104829',
    exceptionSummary:
      'System.NullReferenceException at FrostbladeMod.Powers.FrostShatterPower.AfterDeath(Creature target) when BronzeOrb dies while dealer reference is null.',
    visibleTimeline: [
      {
        step: 17,
        turn: 4,
        phase: 'PlayerTurn',
        observation: 'HP 54/76 | Block 8 | Energy 3/3 | 敌方古铜球即将释放 14 伤 | 目标霜蚀 9 层',
        matchedHintRule: 'combatRules[2]: targetPower.FROSTBURN >= 8 -> +180 scoreDelta (寒冰穿刺)',
        action: 'PlayCard(FB_ICE_PIERCE+, target=BronzeOrb[1])',
      },
      {
        step: 18,
        turn: 4,
        phase: 'PlayerTurn',
        observation: 'HP 54/76 | Block 8 | Energy 2/3 | BronzeOrb 剩余 6 HP | 手牌含碎冰新星',
        matchedHintRule: 'combatRules[0]: lethalFinish -> +240 scoreDelta',
        action: 'PlayCard(FB_SHATTER_NOVA, target=ALL)',
      },
      {
        step: 19,
        turn: 4,
        phase: 'TriggerHook',
        observation: 'BronzeOrb 死亡触发 FrostShatterPower.AfterDeath (CardSource=FB_SHATTER_NOVA)',
        action: 'UNHANDLED EXCEPTION: NullReferenceException (FlowStop:Crash)',
      },
    ],
    localFixPrompt: `## 本地 Audit Repro 修复提示包（未脱敏，供本地 AI 助手使用）
- 来源任务：job-20261128-v042 | Seed: #104829 | 判定：Reproduced
- 复现命令：sts2-workbench-cli repro --from-job job-20261128-v042 --seed 104829
- 战斗上下文：Act 2 Boss 古铜机偶，第 4 回合打出 碎冰新星 击杀 BronzeOrb 时崩溃
- 匹配策略提示：combatRules[0]: lethalFinish (+240)
- 异常堆栈：
  System.NullReferenceException: Object reference not set to an instance of an object.
     at FrostbladeMod.Powers.FrostShatterPower.AfterDeath(Creature target) in D:\\Mods\\FrostbladeMod\\Powers\\FrostShatterPower.cs:line 84`,
    sanitizedBundlePreview: {
      schemaVersion: 'workbench-diagnostic-bundle/v1',
      gameVersion: '0.114.0',
      gameCommit: '9c8e41b',
      modClosure: ['frostblade-mod@0.4.2-dev', 'minion-lib@0.7.1-localfix', 'sts2-ritsulib@0.6.16', 'baselib@3.4.8'],
      seed: 104829,
      boundaryEventsCount: 142,
      scrubbedPaths: [
        'D:\\SteamLibrary\\...\\Slay the Spire 2 -> <GAME_DIR>',
        'D:\\Mods\\FrostbladeMod -> <MOD_DIR>',
        'C:\\Users\\<user>\\AppData\\Local\\STS2-Simulator-Lab\\Workbench -> <WORKBENCH_DATA>',
      ],
      excludedContent: {
        absoluteHostPaths: 14,
        saveFiles: 1,
        modBinariesAndPcks: 4,
        sourceCodeSnippets: 1,
      },
    },
  });

  const openRepro = (params: {
    seed: number;
    encounterName: string;
    sourceContext: string;
    sourceJobId?: string;
    exceptionSummary?: string;
  }) => {
    const jobId = params.sourceJobId ?? selectedCohort.jobId;
    setRepro((prev) => ({
      ...prev,
      open: true,
      running: true,
      seed: params.seed,
      sourceJobId: jobId,
      sourceContext: params.sourceContext,
      encounterName: params.encounterName,
      cliCommand: `sts2-workbench-cli repro --from-job ${jobId} --seed ${params.seed}${prev.repeatCheck ? ' --repeat 2' : ''}`,
      exceptionSummary: params.exceptionSummary ?? prev.exceptionSummary,
      sanitizedBundlePreview: {
        ...prev.sanitizedBundlePreview,
        seed: params.seed,
      },
    }));
    window.setTimeout(() => {
      setRepro((prev) => ({ ...prev, running: false }));
    }, 650);
  };

  const toggleReproVerdictSim = () => {
    setRepro((prev) => ({
      ...prev,
      verdict: prev.verdict === 'Reproduced' ? 'ResolvedAfterModChange' : 'Reproduced',
    }));
  };

  const equivalentCli = useMemo(() => {
    const sub = launchConfig.cohortKind === 'full-run' ? 'run full-run' : `run encounter --encounter ${launchConfig.targetEncounterId}`;
    const hint = launchConfig.usePolicyHint ? ` --policy-hint "${launchConfig.policyHintPath}"` : ' --policy-hint none';
    return `sts2-workbench-cli ${sub} --game ${activeGame.version} --mod "D:\\Mods\\FrostbladeMod" --count ${launchConfig.sampleCount} --seed-start ${launchConfig.seedStart} --policy ${launchConfig.policyPreset} --draft-mode ${launchConfig.draftMode}${hint} --workers ${launchConfig.workers} --json`;
  }, [launchConfig, activeGame.version]);

  return {
    games: GAME_INSTALLS,
    activeGame,
    selectedGameId,
    setSelectedGameId,
    checkupDepth,
    setCheckupDepth,
    checkupScenario,
    setCheckupScenario,
    checkupRunning,
    checkupResult,
    runCheckup,
    launchConfig,
    setLaunchConfig,
    activeJob,
    startCohort,
    cancelCohort,
    history,
    selectedCohort,
    selectedJobId,
    setSelectedJobId,
    compareReport,
    policyDriftSim,
    setPolicyDriftSim,
    optInBalanceGate,
    setOptInBalanceGate,
    repro,
    setRepro,
    openRepro,
    toggleReproVerdictSim,
    equivalentCli,
  };
}

export type WorkbenchSim = ReturnType<typeof useWorkbenchSim>;
