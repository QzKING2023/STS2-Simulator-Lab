// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Variant A: 向导流水线工作台 (Pipeline Workbench)
// Structure: Top 4-stage horizontal workflow stepper, zero left sidebar, warm-ivory studio canvas, progressive disclosure for vibe-coding authors.

import { useState } from 'react';
import {
  Activity,
  AlertTriangle,
  ArrowRight,
  BarChart3,
  Bug,
  CheckCircle2,
  ClipboardCopy,
  GitCompare,
  Play,
  ShieldAlert,
  Sparkles,
  Square,
  Stethoscope,
  Terminal,
  XCircle,
} from 'lucide-react';
import { MOD_CLOSURE } from '../mockData';
import type { WorkbenchSim } from '../useWorkbenchSim';
import {
  DamageTierChart,
  DraftLiftChart,
  EffectiveBlockPoolChart,
  EncounterThreatChart,
  OutcomeFunnelChart,
} from '../components/TelemetryCharts';
import { CardCompareTable, CardTelemetryTable } from '../components/TelemetryTables';
import { AuditReproDrawer } from '../components/AuditReproDrawer';

type StageKey = 'checkup' | 'cohort' | 'telemetry' | 'compare';
type TelemetryTab = 'overview' | 'draft' | 'combat' | 'encounters' | 'anomalies';

export function VariantA({ sim }: { sim: WorkbenchSim }) {
  const [stage, setStage] = useState<StageKey>('checkup');
  const [telemetryTab, setTelemetryTab] = useState<TelemetryTab>('overview');
  const [showAdvancedConfig, setShowAdvancedConfig] = useState(false);
  const [showCliModal, setShowCliModal] = useState(false);
  const [copiedPrompt, setCopiedPrompt] = useState(false);

  const {
    games,
    activeGame,
    selectedGameId,
    setSelectedGameId,
    checkupDepth,
    setCheckupDepth,
    checkupScenario,
    checkupRunning,
    checkupResult,
    runCheckup,
    launchConfig,
    setLaunchConfig,
    activeJob,
    startCohort,
    cancelCohort,
    selectedCohort,
    history,
    selectedJobId,
    setSelectedJobId,
    compareReport,
    policyDriftSim,
    setPolicyDriftSim,
    optInBalanceGate,
    setOptInBalanceGate,
    openRepro,
    equivalentCli,
  } = sim;

  const steps: { key: StageKey; num: string; title: string; subtitle: string; icon: typeof Stethoscope; badge?: string }[] = [
    {
      key: 'checkup',
      num: '01',
      title: '一键兼容体检',
      subtitle: '静态 + 启动 + 冒烟',
      icon: Stethoscope,
      badge: checkupResult.verdict === 'ModIncompatible' ? '2 项报错' : '仅上游警告',
    },
    {
      key: 'cohort',
      num: '02',
      title: '无头队列压测',
      subtitle: 'Full-run / Encounter',
      icon: Play,
      badge: activeJob.status === 'running' ? `${activeJob.completedRuns}/${activeJob.targetRuns}` : `P=${launchConfig.workers}`,
    },
    {
      key: 'telemetry',
      num: '03',
      title: '平衡与遥测报告',
      subtitle: '胜率 / 选牌 / 伤害 / 格挡',
      icon: BarChart3,
      badge: `${selectedCohort.completedWinRate.toFixed(1)}% 胜率`,
    },
    {
      key: 'compare',
      num: '04',
      title: '版本 A/B 对比',
      subtitle: '配对种子 & 回归门禁',
      icon: GitCompare,
      badge: compareReport.stabilityRegression.triggered ? '稳定性回归' : '通过',
    },
  ];

  const copyPrompt = () => {
    navigator.clipboard?.writeText(checkupResult.fixPromptBundle).catch(() => {});
    setCopiedPrompt(true);
    window.setTimeout(() => setCopiedPrompt(false), 1500);
  };

  return (
    <div className="min-h-screen bg-[#F7F6F2] text-slate-900 pb-24">
      {/* Slim Context Header */}
      <header className="sticky top-0 z-30 border-b border-stone-200/90 bg-white/90 backdrop-blur-md">
        <div className="mx-auto max-w-6xl px-6 py-3 flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-3">
            <div className="h-9 w-9 rounded-xl bg-blue-600 text-white flex items-center justify-center font-bold text-sm shadow-sm">
              SW
            </div>
            <div>
              <div className="font-semibold text-sm leading-tight flex items-center gap-2">
                <span>STS2 Mod 开发者工作台</span>
                <span className="text-[11px] font-normal px-2 py-0.5 rounded-full bg-stone-100 text-stone-600 border border-stone-200">
                  目标 Mod：霜刃学派 v0.4.2-dev
                </span>
              </div>
              <div className="text-xs text-stone-500 mt-0.5">
                本地无头引擎 · 离线零上传 · 透明等价 CLI
              </div>
            </div>
          </div>

          <div className="flex items-center gap-2.5 text-xs">
            <select
              value={selectedGameId}
              onChange={(e) => setSelectedGameId(e.target.value)}
              className="rounded-lg border border-stone-300 bg-white px-2.5 py-1.5 font-medium text-slate-800"
            >
              {games.map((g) => (
                <option key={g.id} value={g.id}>
                  STS2 v{g.version} ({g.source === 'steam' ? 'Steam 自动发现' : '已注册旧版'})
                </option>
              ))}
            </select>
            <span className="inline-flex items-center gap-1 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-700 px-2.5 py-1.5">
              <CheckCircle2 className="h-3.5 w-3.5" />
              Worker ABI 就绪
            </span>
            <button
              type="button"
              onClick={() => setShowCliModal((v) => !v)}
              className="inline-flex items-center gap-1.5 rounded-lg border border-stone-300 bg-white px-2.5 py-1.5 hover:bg-stone-50 font-medium"
            >
              <Terminal className="h-3.5 w-3.5 text-stone-600" />
              等价 CLI
            </button>
          </div>
        </div>

        {/* Horizontal 4-Stage Pipeline Stepper (Primary Navigation) */}
        <div className="border-t border-stone-200/70 bg-stone-50/70">
          <div className="mx-auto max-w-6xl px-6 py-2.5 grid grid-cols-2 lg:grid-cols-4 gap-2.5">
            {steps.map((s) => {
              const Icon = s.icon;
              const active = stage === s.key;
              return (
                <button
                  key={s.key}
                  type="button"
                  onClick={() => setStage(s.key)}
                  className={`text-left rounded-xl px-3.5 py-2.5 border transition flex items-start justify-between gap-2 cursor-pointer ${
                    active
                      ? 'bg-white border-blue-500 shadow-sm ring-1 ring-blue-500/20'
                      : 'bg-white/60 border-stone-200 hover:bg-white hover:border-stone-300'
                  }`}
                >
                  <div className="flex items-start gap-2.5">
                    <span
                      className={`mt-0.5 flex h-7 w-7 shrink-0 items-center justify-center rounded-lg ${
                        active ? 'bg-blue-600 text-white' : 'bg-stone-100 text-stone-500'
                      }`}
                    >
                      <Icon className="h-4 w-4" />
                    </span>
                    <div>
                      <div className="text-xs font-semibold text-slate-900 flex items-center gap-1.5">
                        <span className="font-mono text-[10px] opacity-55">{s.num}</span>
                        <span>{s.title}</span>
                      </div>
                      <div className="text-[11px] text-stone-500 mt-0.5">{s.subtitle}</div>
                    </div>
                  </div>
                  {s.badge && (
                    <span
                      className={`shrink-0 rounded-full px-2 py-0.5 text-[10px] font-medium ${
                        s.badge.includes('报错') || s.badge.includes('回归')
                          ? 'bg-rose-100 text-rose-700'
                          : active
                            ? 'bg-blue-50 text-blue-700'
                            : 'bg-stone-100 text-stone-600'
                      }`}
                    >
                      {s.badge}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
        </div>
      </header>

      {/* Live Background Run Floating Pill (when running while viewing other stages) */}
      {activeJob.status === 'running' && stage !== 'cohort' && (
        <div className="mx-auto max-w-6xl px-6 pt-4">
          <div className="rounded-xl border border-blue-200 bg-blue-50/90 px-4 py-2.5 flex flex-wrap items-center justify-between gap-3 text-xs">
            <div className="flex items-center gap-3">
              <Activity className="h-4 w-4 text-blue-600 animate-pulse" />
              <span className="font-semibold text-blue-950">
                后台队列运行中：{activeJob.completedRuns}/{activeJob.targetRuns} 局 ({activeJob.throughputPerSec} 局/秒)
              </span>
              <span className="text-blue-700 tabular-nums">
                实时完结胜率 {activeJob.liveCompletedWinRate}% · FlowStop {activeJob.liveFlowStops}
              </span>
            </div>
            <div className="flex items-center gap-2">
              <button
                type="button"
                onClick={() => setStage('cohort')}
                className="px-2.5 py-1 rounded-md bg-blue-600 text-white font-medium"
              >
                查看进度
              </button>
              <button
                type="button"
                onClick={cancelCohort}
                className="px-2.5 py-1 rounded-md border border-rose-300 bg-white text-rose-700 font-medium"
              >
                取消并保留样本
              </button>
            </div>
          </div>
        </div>
      )}

      {showCliModal && (
        <div className="mx-auto max-w-6xl px-6 pt-4">
          <div className="rounded-xl border border-slate-800 bg-slate-900 text-slate-100 p-4 text-xs space-y-2">
            <div className="flex items-center justify-between">
              <span className="font-semibold text-sky-300">与当前 GUI 完全等价的 CLI 命令 (ADR-0014)</span>
              <button type="button" onClick={() => setShowCliModal(false)} className="text-slate-400 hover:text-white">
                关闭
              </button>
            </div>
            <pre className="overflow-x-auto font-mono text-[11px] bg-slate-950/70 rounded p-2.5 text-emerald-300">
              {equivalentCli}
            </pre>
          </div>
        </div>
      )}

      {/* Main Centered Studio Container */}
      <main className="mx-auto max-w-6xl px-6 py-6 space-y-6">
        {/* STAGE 1: CHECKUP */}
        {stage === 'checkup' && (
          <div className="space-y-5">
            {/* Hero CTA Card */}
            <section className="rounded-2xl border border-stone-200 bg-white p-6 shadow-xs">
              <div className="flex flex-wrap items-center justify-between gap-4">
                <div>
                  <div className="text-xs font-medium text-blue-600">STEP 01 · 一键跨版本兼容体检 (workbench-checkup/v1)</div>
                  <h1 className="text-xl font-bold mt-1">
                    在不改动 Mod 文件的前提下，快速查清 {activeGame.version} 能否顺利加载与开局
                  </h1>
                  <p className="text-sm text-stone-600 mt-1">
                    严格区分「你的 Mod 报错」与「上游依赖滞后（如 BaseLib / MinionLib）」，并自动生成可直接粘贴给 AI 编程助手的修复提示包。
                  </p>
                </div>
                <div className="flex flex-wrap items-center gap-2">
                  <div className="inline-flex rounded-lg border border-stone-200 p-0.5 bg-stone-50 text-xs">
                    {(['static', 'quick', 'full'] as const).map((d) => (
                      <button
                        key={d}
                        type="button"
                        onClick={() => setCheckupDepth(d)}
                        className={`px-2.5 py-1 rounded-md font-medium transition ${
                          checkupDepth === d ? 'bg-white shadow-xs text-blue-700' : 'text-stone-600'
                        }`}
                      >
                        {d === 'static' ? '仅静态' : d === 'quick' ? '快速冒烟 (默认)' : '完整一局'}
                      </button>
                    ))}
                  </div>
                  <button
                    type="button"
                    onClick={() => runCheckup('fail')}
                    disabled={checkupRunning}
                    className="inline-flex items-center gap-2 rounded-xl bg-blue-600 hover:bg-blue-700 text-white px-4 py-2 text-sm font-semibold shadow-sm cursor-pointer disabled:opacity-50"
                  >
                    <Stethoscope className="h-4 w-4" />
                    {checkupRunning ? '正在执行 3 阶段体检...' : '一键体检 (模拟含报错)'}
                  </button>
                  <button
                    type="button"
                    onClick={() => runCheckup('warn')}
                    disabled={checkupRunning}
                    className="rounded-xl border border-stone-300 bg-white hover:bg-stone-50 px-3 py-2 text-xs font-medium cursor-pointer"
                  >
                    切换为「仅上游警告」
                  </button>
                </div>
              </div>

              {/* 3-Stage Pipeline Bar */}
              <div className="mt-6 grid grid-cols-1 md:grid-cols-3 gap-3">
                {checkupResult.stages.map((st) => {
                  const tone =
                    st.status === 'pass'
                      ? 'border-emerald-200 bg-emerald-50/60'
                      : st.status === 'warn'
                        ? 'border-amber-200 bg-amber-50/70'
                        : st.status === 'fail'
                          ? 'border-rose-200 bg-rose-50/70'
                          : 'border-blue-200 bg-blue-50/60';
                  return (
                    <div key={st.stage} className={`rounded-xl border p-4 ${tone}`}>
                      <div className="flex items-center justify-between text-xs font-semibold">
                        <span>Stage {st.stage} · {st.name}</span>
                        <span className="font-mono opacity-70">{st.elapsedSec}s</span>
                      </div>
                      <p className="text-xs text-stone-700 mt-2 leading-relaxed">{st.summary}</p>
                    </div>
                  );
                })}
              </div>

              {/* Verdict + Discovered Content + Cross-Version Matrix */}
              <div className="mt-5 grid grid-cols-1 lg:grid-cols-3 gap-4">
                <div
                  className={`lg:col-span-2 rounded-xl border p-4 ${
                    checkupResult.verdict === 'ModIncompatible'
                      ? 'border-rose-200 bg-rose-50/60'
                      : 'border-amber-200 bg-amber-50/60'
                  }`}
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      {checkupResult.verdict === 'ModIncompatible' ? (
                        <XCircle className="h-5 w-5 text-rose-600" />
                      ) : (
                        <AlertTriangle className="h-5 w-5 text-amber-600" />
                      )}
                      <span className="font-bold text-base">
                        结论：{checkupResult.verdict} (exit code {checkupResult.exitCode})
                      </span>
                    </div>
                    <button
                      type="button"
                      onClick={copyPrompt}
                      className="inline-flex items-center gap-1.5 rounded-lg bg-slate-900 text-white px-3 py-1.5 text-xs font-medium hover:bg-slate-800 cursor-pointer"
                    >
                      <ClipboardCopy className="h-3.5 w-3.5" />
                      {copiedPrompt ? '已复制 Vibe-Coding 修复提示包' : '一键复制 AI 修复提示包'}
                    </button>
                  </div>
                  <div className="mt-3 space-y-2.5">
                    {checkupResult.findings.map((f) => (
                      <div key={f.id} className="rounded-lg bg-white border border-stone-200/90 p-3 text-xs space-y-1.5">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <div className="flex items-center gap-1.5 flex-wrap">
                            <span
                              className={`px-1.5 py-0.5 rounded font-mono text-[10px] font-semibold ${
                                f.blame === 'target-mod'
                                  ? 'bg-rose-100 text-rose-700'
                                  : 'bg-amber-100 text-amber-800'
                              }`}
                            >
                              责任归属：{f.blame}
                            </span>
                            <span className="font-mono text-[10px] text-stone-500">Stage {f.stage} · {f.code}</span>
                          </div>
                          {f.seed && (
                            <button
                              type="button"
                              onClick={() =>
                                openRepro({
                                  seed: f.seed!,
                                  encounterName: 'Act 1 冒烟首战',
                                  sourceContext: 'Checkup Stage 3 Softlock',
                                  sourceJobId: 'chk-20261128-042',
                                  exceptionSummary: f.detail,
                                })
                              }
                              className="inline-flex items-center gap-1 px-2.5 py-1 rounded-md bg-rose-600 text-white font-medium hover:bg-rose-700 cursor-pointer"
                            >
                              <Bug className="h-3 w-3" />
                              去 Audit 复现 Seed #{f.seed}
                            </button>
                          )}
                        </div>
                        <div className="font-semibold text-slate-900">{f.title}</div>
                        <div className="text-stone-600">{f.detail}</div>
                        {f.symbolDiff && (
                          <div className="rounded bg-stone-900 text-stone-100 p-2.5 font-mono text-[11px] space-y-1">
                            <div className="text-rose-300">- 期望签名：{f.symbolDiff.expected}</div>
                            {f.symbolDiff.actualOverloads.map((ov) => (
                              <div key={ov} className="text-emerald-300">+ 0.114.0 现有重载：{ov}</div>
                            ))}
                          </div>
                        )}
                      </div>
                    ))}
                  </div>
                </div>

                {/* Right Column: Cross-Version Matrix + 4-Tier Closure */}
                <div className="space-y-3">
                  <div className="rounded-xl border border-stone-200 bg-stone-50/70 p-4 text-xs space-y-2.5">
                    <div className="font-semibold text-slate-900">跨版本体检矩阵 (0.113.1 vs 0.114.0)</div>
                    {checkupResult.crossVersionMatrix.map((row) => (
                      <div key={row.gameVersion} className="rounded-lg bg-white border border-stone-200 p-2.5">
                        <div className="flex items-center justify-between font-medium">
                          <span className="font-mono">STS2 v{row.gameVersion}</span>
                          <span
                            className={`px-2 py-0.5 rounded-full text-[10px] font-semibold ${
                              row.verdict === 'Pass'
                                ? 'bg-emerald-100 text-emerald-700'
                                : row.verdict === 'PassWithWarnings'
                                  ? 'bg-amber-100 text-amber-800'
                                  : 'bg-rose-100 text-rose-700'
                            }`}
                          >
                            {row.verdict}
                          </span>
                        </div>
                        <div className="text-[11px] text-stone-500 mt-1">{row.deltaNote}</div>
                      </div>
                    ))}
                  </div>

                  <div className="rounded-xl border border-stone-200 bg-stone-50/70 p-4 text-xs space-y-2">
                    <div className="font-semibold text-slate-900">4 级只读依赖闭包 (含 --dep-override)</div>
                    {MOD_CLOSURE.map((m) => (
                      <div key={m.modId} className="flex items-start justify-between gap-2 border-t border-stone-200/70 pt-2 first:border-0 first:pt-0">
                        <div>
                          <div className="font-medium text-slate-800">
                            {m.name} <span className="font-mono text-[10px] opacity-65">{m.version}</span>
                          </div>
                          <div className="text-[10px] text-stone-500">{m.tierLabel}</div>
                        </div>
                        <span className="text-[10px] font-mono px-1.5 py-0.5 rounded bg-white border border-stone-200">
                          T{m.tier}
                        </span>
                      </div>
                    ))}
                    <div className="pt-2 border-t border-stone-200 text-[11px] text-stone-600">
                      Stage 2 ModelDb 清点：{checkupResult.discoveredContent.cards} 牌 / {checkupResult.discoveredContent.relics} 遗物 / {checkupResult.discoveredContent.powers} 能力（仅注册验证，非完整内容兼容证明）
                    </div>
                  </div>
                </div>
              </div>

              <div className="mt-5 flex justify-end">
                <button
                  type="button"
                  onClick={() => setStage('cohort')}
                  className="inline-flex items-center gap-1.5 text-sm font-semibold text-blue-600 hover:text-blue-700 cursor-pointer"
                >
                  下一步：发起大样本无头队列压测
                  <ArrowRight className="h-4 w-4" />
                </button>
              </div>
            </section>
          </div>
        )}

        {/* STAGE 2: COHORT LAUNCH & LIVE PROGRESS */}
        {stage === 'cohort' && (
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-5">
            <section className="lg:col-span-5 rounded-2xl border border-stone-200 bg-white p-5 shadow-xs space-y-4">
              <div>
                <div className="text-xs font-medium text-blue-600">STEP 02 · 启动 Stats Cohort Mode</div>
                <h2 className="text-lg font-bold mt-0.5">配置并启动无头压测队列</h2>
                <p className="text-xs text-stone-500 mt-1">
                  常驻多进程 Worker 池（ADR-0017）：无需写战斗镜像，纯原生高速聚合。
                </p>
              </div>

              <div className="grid grid-cols-2 gap-2">
                {(['full-run', 'encounter'] as const).map((k) => (
                  <button
                    key={k}
                    type="button"
                    onClick={() =>
                      setLaunchConfig((c) => ({
                        ...c,
                        cohortKind: k,
                        sampleCount: k === 'encounter' ? 2000 : 500,
                      }))
                    }
                    className={`rounded-xl border p-3 text-left transition cursor-pointer ${
                      launchConfig.cohortKind === k
                        ? 'border-blue-500 bg-blue-50/70'
                        : 'border-stone-200 hover:bg-stone-50'
                    }`}
                  >
                    <div className="text-xs font-bold">
                      {k === 'full-run' ? 'Full-run 整局队列' : 'Encounter 单战队列'}
                    </div>
                    <div className="text-[11px] text-stone-500 mt-0.5">
                      {k === 'full-run' ? '~32 局/秒 · 选牌/构筑/胜率' : '~417 战/秒 · 单卡/Boss 调优'}
                    </div>
                  </button>
                ))}
              </div>

              <div className="space-y-3 text-xs">
                <div>
                  <label className="block font-medium text-stone-700 mb-1">样本局数（推荐 ≥ 100 以跨过小样本阈值）</label>
                  <div className="flex gap-2">
                    {[100, 500, 1000, 2000].map((n) => (
                      <button
                        key={n}
                        type="button"
                        onClick={() => setLaunchConfig((c) => ({ ...c, sampleCount: n }))}
                        className={`flex-1 py-1.5 rounded-lg border font-mono font-medium cursor-pointer ${
                          launchConfig.sampleCount === n
                            ? 'bg-slate-900 text-white border-slate-900'
                            : 'bg-white border-stone-200 hover:bg-stone-50'
                        }`}
                      >
                        {n}
                      </button>
                    ))}
                  </div>
                </div>

                <div className="grid grid-cols-2 gap-3">
                  <div>
                    <label className="block font-medium text-stone-700 mb-1">玩家可见 AI 风格</label>
                    <select
                      value={launchConfig.policyPreset}
                      onChange={(e) =>
                        setLaunchConfig((c) => ({ ...c, policyPreset: e.target.value as typeof c.policyPreset }))
                      }
                      className="w-full rounded-lg border border-stone-300 px-2.5 py-1.5 bg-white"
                    >
                      <option value="balanced">balanced（默认均衡）</option>
                      <option value="aggressive">aggressive（激进抢血）</option>
                      <option value="defensive">defensive（稳健保血）</option>
                    </select>
                  </div>
                  <div>
                    <label className="block font-medium text-stone-700 mb-1">选牌探索模式</label>
                    <select
                      value={launchConfig.draftMode}
                      onChange={(e) =>
                        setLaunchConfig((c) => ({ ...c, draftMode: e.target.value as typeof c.draftMode }))
                      }
                      className="w-full rounded-lg border border-stone-300 px-2.5 py-1.5 bg-white"
                    >
                      <option value="heuristic">heuristic（低方差 A/B）</option>
                      <option value="explore">explore（补齐 pick_lift）</option>
                    </select>
                  </div>
                </div>

                <label className="flex items-start gap-2.5 rounded-xl border border-stone-200 bg-stone-50 p-3 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={launchConfig.usePolicyHint}
                    onChange={(e) => setLaunchConfig((c) => ({ ...c, usePolicyHint: e.target.checked }))}
                    className="mt-0.5"
                  />
                  <div>
                    <div className="font-semibold text-slate-800">
                      自动启用 workbench-policy-hint.json (纯声明式 JSON)
                    </div>
                    <div className="text-[11px] text-stone-500 font-mono truncate max-w-[330px]">
                      {launchConfig.policyHintPath}
                    </div>
                  </div>
                </label>

                <button
                  type="button"
                  onClick={() => setShowAdvancedConfig((v) => !v)}
                  className="text-blue-600 hover:underline font-medium"
                >
                  {showAdvancedConfig ? '收起高级并发与种子设置' : '展开高级并发 (P) 与起始种子设置'}
                </button>

                {showAdvancedConfig && (
                  <div className="grid grid-cols-2 gap-3 rounded-xl border border-stone-200 p-3 bg-stone-50">
                    <div>
                      <label className="block text-stone-600 mb-1">Worker 进程数 (推荐 P=8)</label>
                      <input
                        type="number"
                        min={1}
                        max={12}
                        value={launchConfig.workers}
                        onChange={(e) => setLaunchConfig((c) => ({ ...c, workers: Number(e.target.value) || 1 }))}
                        className="w-full rounded border border-stone-300 px-2 py-1 bg-white font-mono"
                      />
                    </div>
                    <div>
                      <label className="block text-stone-600 mb-1">起始 Seed</label>
                      <input
                        type="number"
                        value={launchConfig.seedStart}
                        onChange={(e) => setLaunchConfig((c) => ({ ...c, seedStart: Number(e.target.value) || 1 }))}
                        className="w-full rounded border border-stone-300 px-2 py-1 bg-white font-mono"
                      />
                    </div>
                  </div>
                )}
              </div>

              <div className="flex gap-2.5 pt-2">
                {activeJob.status !== 'running' ? (
                  <button
                    type="button"
                    onClick={startCohort}
                    className="flex-1 inline-flex items-center justify-center gap-2 rounded-xl bg-blue-600 hover:bg-blue-700 text-white py-2.5 text-sm font-semibold shadow-sm cursor-pointer"
                  >
                    <Play className="h-4 w-4" />
                    启动 {launchConfig.sampleCount} 局队列压测
                  </button>
                ) : (
                  <button
                    type="button"
                    onClick={cancelCohort}
                    className="flex-1 inline-flex items-center justify-center gap-2 rounded-xl bg-rose-600 hover:bg-rose-700 text-white py-2.5 text-sm font-semibold shadow-sm cursor-pointer"
                  >
                    <Square className="h-4 w-4" />
                    安全取消并保留已完结样本
                  </button>
                )}
              </div>
            </section>

            {/* Right: Live SSE Progress & Worker Pool Status */}
            <section className="lg:col-span-7 rounded-2xl border border-stone-200 bg-white p-5 shadow-xs space-y-4">
              <div className="flex items-center justify-between">
                <div>
                  <div className="text-xs font-mono text-stone-500">LIVE SSE STREAM · {activeJob.jobId}</div>
                  <h3 className="text-base font-bold mt-0.5">
                    {activeJob.status === 'running'
                      ? '多进程 Worker 池实时进度'
                      : activeJob.status === 'cancelled'
                        ? '任务已取消 — 已保留局部样本 (PARTIAL_COHORT)'
                        : activeJob.status === 'completed'
                          ? '队列已完结并写入本地 SQLite 历史'
                          : '就绪 — 点击左侧启动模拟实时 SSE 进度'}
                  </h3>
                </div>
                <span
                  className={`px-2.5 py-1 rounded-full text-xs font-semibold ${
                    activeJob.status === 'running'
                      ? 'bg-blue-100 text-blue-700'
                      : activeJob.status === 'cancelled'
                        ? 'bg-amber-100 text-amber-800'
                        : 'bg-emerald-100 text-emerald-700'
                  }`}
                >
                  {activeJob.status}
                </span>
              </div>

              {/* Progress Bar */}
              <div className="space-y-1.5">
                <div className="flex justify-between text-xs tabular-nums">
                  <span className="font-semibold">
                    {activeJob.completedRuns} / {activeJob.targetRuns} 局
                  </span>
                  <span className="text-stone-500">
                    吞吐 {activeJob.throughputPerSec} 局/秒 · 耗时 {activeJob.elapsedSec}s
                  </span>
                </div>
                <div className="h-3 w-full rounded-full bg-stone-100 overflow-hidden">
                  <div
                    className={`h-full transition-all duration-300 ${
                      activeJob.status === 'cancelled' ? 'bg-amber-500' : 'bg-blue-600'
                    }`}
                    style={{
                      width: `${Math.min(100, Math.round((activeJob.completedRuns / Math.max(1, activeJob.targetRuns)) * 100))}%`,
                    }}
                  />
                </div>
              </div>

              {/* Worker Lanes */}
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-2 text-xs tabular-nums">
                {activeJob.workers.map((w) => (
                  <div
                    key={w.id}
                    className={`rounded-lg border p-2.5 ${
                      w.status === 'respawned'
                        ? 'border-rose-300 bg-rose-50'
                        : w.status === 'recycling'
                          ? 'border-amber-300 bg-amber-50'
                          : 'border-stone-200 bg-stone-50/70'
                    }`}
                  >
                    <div className="flex items-center justify-between font-mono font-semibold">
                      <span>{w.id}</span>
                      <span className="text-[10px] opacity-70">{w.ramMb} MB</span>
                    </div>
                    <div className="text-[11px] text-stone-600 mt-1">已完结 {w.completed}</div>
                    <div className="text-[10px] font-mono text-stone-400">
                      {w.status === 'respawned' ? '故障隔离重启' : w.status === 'recycling' ? '周期回收' : `#${w.currentSeed}`}
                    </div>
                  </div>
                ))}
              </div>

              {/* Isolated Stream Log */}
              <div className="rounded-xl bg-slate-950 text-slate-200 p-3.5 font-mono text-[11px] space-y-1 max-h-44 overflow-y-auto">
                {activeJob.logs.map((l, idx) => (
                  <div key={idx} className="flex gap-2">
                    <span className="text-slate-500 shrink-0">{l.ts}</span>
                    <span className={l.level === 'err' ? 'text-rose-400' : l.level === 'warn' ? 'text-amber-300' : 'text-slate-200'}>
                      {l.msg}
                    </span>
                  </div>
                ))}
              </div>

              <div className="flex justify-end">
                <button
                  type="button"
                  onClick={() => setStage('telemetry')}
                  className="inline-flex items-center gap-1.5 text-sm font-semibold text-blue-600 hover:text-blue-700 cursor-pointer"
                >
                  查看本次平衡与遥测报告
                  <ArrowRight className="h-4 w-4" />
                </button>
              </div>
            </section>
          </div>
        )}

        {/* STAGE 3: TELEMETRY REPORTS */}
        {stage === 'telemetry' && (
          <div className="space-y-5">
            {/* Cohort Selector + Sub-Tabs */}
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2 text-xs">
                <span className="text-stone-500">当前报告：</span>
                <select
                  value={selectedJobId}
                  onChange={(e) => setSelectedJobId(e.target.value)}
                  className="rounded-lg border border-stone-300 bg-white px-3 py-1.5 font-semibold"
                >
                  {history.map((h) => (
                    <option key={h.jobId} value={h.jobId}>
                      {h.label} · {h.createdAt}
                    </option>
                  ))}
                </select>
                {selectedCohort.status === 'cancelled' && (
                  <span className="px-2 py-0.5 rounded-full bg-amber-100 text-amber-800 font-semibold">
                    PARTIAL_COHORT
                  </span>
                )}
              </div>

              <div className="flex flex-wrap gap-1.5 text-xs">
                {[
                  { id: 'overview', label: '总览与胜率漏斗' },
                  { id: 'draft', label: '选牌与 Pick Lift' },
                  { id: 'combat', label: '两层伤害 & 有效格挡' },
                  { id: 'encounters', label: '怪物威胁矩阵' },
                  { id: 'anomalies', label: `异常签名 (${selectedCohort.anomalies.length})` },
                ].map((t) => (
                  <button
                    key={t.id}
                    type="button"
                    onClick={() => setTelemetryTab(t.id as TelemetryTab)}
                    className={`px-3 py-1.5 rounded-lg font-medium border transition cursor-pointer ${
                      telemetryTab === t.id
                        ? 'bg-slate-900 text-white border-slate-900'
                        : 'bg-white border-stone-200 text-stone-700 hover:bg-stone-50'
                    }`}
                  >
                    {t.label}
                  </button>
                ))}
              </div>
            </div>

            {/* Always-Visible Top KPI Strip (Non-Conflated Completed Win Rate vs FlowStop) */}
            <div className="grid grid-cols-2 lg:grid-cols-4 gap-3.5 tabular-nums">
              <div className="rounded-2xl border border-stone-200 bg-white p-4">
                <div className="text-xs text-stone-500">完结胜率 (completed_win_rate)</div>
                <div className="text-2xl font-bold text-emerald-600 mt-1">{selectedCohort.completedWinRate.toFixed(2)}%</div>
                <div className="text-[11px] text-stone-500 mt-0.5">
                  Wilson 95% CI [{selectedCohort.completedWinRateCi95[0]}%, {selectedCohort.completedWinRateCi95[1]}%]
                </div>
              </div>
              <div className="rounded-2xl border border-stone-200 bg-white p-4">
                <div className="text-xs text-stone-500">毛通关率 (gross_victory_rate)</div>
                <div className="text-2xl font-bold text-slate-900 mt-1">{selectedCohort.grossVictoryRate.toFixed(1)}%</div>
                <div className="text-[11px] text-stone-500 mt-0.5">
                  胜利 {selectedCohort.runVictory} / 战败 {selectedCohort.death}（未混入故障）
                </div>
              </div>
              <div className="rounded-2xl border border-rose-200 bg-rose-50/40 p-4">
                <div className="text-xs text-rose-700 font-medium">Flow Stop 故障占比 (严格剥离)</div>
                <div className="text-2xl font-bold text-rose-600 mt-1">{selectedCohort.flowStopRate.toFixed(1)}%</div>
                <div className="text-[11px] text-rose-700/80 mt-0.5">
                  Crash {selectedCohort.flowStopCrash} · Softlock {selectedCohort.flowStopSoftlock} · Budget {selectedCohort.flowStopBudget} · Unsup {selectedCohort.flowStopUnsupported}
                </div>
              </div>
              <div className="rounded-2xl border border-stone-200 bg-white p-4">
                <div className="text-xs text-stone-500">策略溯源 (ADR-0018)</div>
                <div className="text-sm font-bold text-slate-900 mt-1.5 font-mono">
                  {selectedCohort.policyPreset} / {selectedCohort.draftMode}
                </div>
                <div className="text-[11px] text-stone-500 mt-1">
                  Hint: {selectedCohort.policyHintId ?? '无（零配置基线）'}
                </div>
              </div>
            </div>

            {telemetryTab === 'overview' && (
              <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
                <div className="rounded-2xl border border-stone-200 bg-white p-5">
                  <h3 className="text-sm font-bold mb-1">Act / 通关推进漏斗</h3>
                  <p className="text-xs text-stone-500 mb-3">完整展示各幕存活比例，直观定位 Mod 曲线断层。</p>
                  <OutcomeFunnelChart cohort={selectedCohort} height={240} />
                </div>
                <div className="rounded-2xl border border-stone-200 bg-white p-5 space-y-3">
                  <h3 className="text-sm font-bold">Tier-1 间接伤害原生账本 (CardSource == null)</h3>
                  <p className="text-xs text-stone-500">
                    毒/能力/宝珠/独立召唤物/遗物在原生事件中不带 CardSource，此账本保持 100% 精确原生归类。
                  </p>
                  <div className="space-y-2 text-xs tabular-nums">
                    {selectedCohort.indirectSources.map((src) => (
                      <div key={src.sourceKey} className="rounded-xl border border-stone-200 bg-stone-50/70 p-3 flex items-center justify-between">
                        <div>
                          <div className="font-semibold text-slate-900">{src.label}</div>
                          <div className="text-[11px] font-mono text-stone-500">{src.sourceKey}</div>
                        </div>
                        <div className="text-right">
                          <div className="font-bold text-amber-600">{src.avgPerCombat} 伤/战 ({src.shareOfAllDamage}%)</div>
                          <div className="text-[10px] text-stone-500">
                            {src.tier2AttributedShare > 0
                              ? `其中 ${src.tier2AttributedShare}% 可溯源至 Tier-2 卡牌`
                              : '非卡牌来源，严禁漏入 Tier-2'}
                          </div>
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              </div>
            )}

            {telemetryTab === 'draft' && (
              <div className="rounded-2xl border border-stone-200 bg-white p-5 space-y-4">
                <div>
                  <h3 className="text-sm font-bold">选牌抓取率 vs Pick Lift（抓 vs 跳胜率差）</h3>
                  <p className="text-xs text-stone-500 mt-0.5">
                    严格拆分 CardReward 免费选牌与 Shop 买得起购买率；气泡面积代表出现次数，灰色为样本不足 (n &lt; 20)。
                  </p>
                </div>
                <DraftLiftChart cards={selectedCohort.cards} height={290} />
                <CardTelemetryTable cards={selectedCohort.cards} />
              </div>
            )}

            {telemetryTab === 'combat' && (
              <div className="space-y-5">
                <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
                  <div className="rounded-2xl border border-stone-200 bg-white p-5">
                    <h3 className="text-sm font-bold">两层伤害归因 (有效伤害 = 未格挡 + 破盾，去溢出)</h3>
                    <p className="text-xs text-stone-500 mt-0.5 mb-2">
                      红色为 Tier-1 原生直伤，琥珀色为 Tier-2 轻量溯源派生伤害（霜蚀 / 宝珠 / 傀儡）。
                    </p>
                    <DamageTierChart cards={selectedCohort.cards} height={270} />
                  </div>
                  <div className="rounded-2xl border border-stone-200 bg-white p-5">
                    <h3 className="text-sm font-bold">连续比例池有效格挡守恒 (无出牌顺序偏差)</h3>
                    <p className="text-xs text-stone-500 mt-0.5 mb-2">
                      严格满足：原始格挡 === 有效吸收 + 自然衰减 + 敌方剥离 + 战终残留。
                    </p>
                    <EffectiveBlockPoolChart cards={selectedCohort.cards} height={270} />
                  </div>
                </div>
                <div className="rounded-2xl border border-stone-200 bg-white p-5">
                  <h3 className="text-sm font-bold mb-3">单卡战斗明细（点击左侧箭头展开 +0 / +1 / +2+ 升级分桶）</h3>
                  <CardTelemetryTable cards={selectedCohort.cards} />
                </div>
              </div>
            )}

            {telemetryTab === 'encounters' && (
              <div className="rounded-2xl border border-stone-200 bg-white p-5 space-y-4">
                <div>
                  <h3 className="text-sm font-bold">怪物 / 遭遇威胁矩阵 (按 encounterId × roomType × actIndex)</h3>
                  <p className="text-xs text-stone-500 mt-0.5">
                    以未格挡承伤 (unblocked_damage_taken) 为主威胁指标，避免治疗牌掩盖高伤怪物。
                  </p>
                </div>
                <EncounterThreatChart encounters={selectedCohort.encounters} height={280} />
                <div className="overflow-x-auto rounded-lg border border-stone-200 text-xs tabular-nums">
                  <table className="w-full text-left border-collapse">
                    <thead className="bg-stone-50 text-stone-500 border-b border-stone-200">
                      <tr>
                        <th className="px-3.5 py-2.5">遭遇 (roomType)</th>
                        <th className="px-3.5 py-2.5">样本数</th>
                        <th className="px-3.5 py-2.5">遭遇胜率</th>
                        <th className="px-3.5 py-2.5">未格挡承伤 Mean / P50 / P90</th>
                        <th className="px-3.5 py-2.5">净掉血 Mean</th>
                        <th className="px-3.5 py-2.5">均回合</th>
                        <th className="px-3.5 py-2.5">FlowStop</th>
                      </tr>
                    </thead>
                    <tbody>
                      {selectedCohort.encounters.map((e) => (
                        <tr key={e.encounterId} className="border-b border-stone-100 hover:bg-stone-50/70">
                          <td className="px-3.5 py-2.5 font-medium">{e.name}</td>
                          <td className="px-3.5 py-2.5">{e.samples}</td>
                          <td className="px-3.5 py-2.5 font-semibold text-emerald-600">{e.winRate}%</td>
                          <td className="px-3.5 py-2.5">
                            {e.unblockedDmgMean} / <span className="text-amber-600">{e.unblockedDmgP50}</span> /{' '}
                            <span className="text-rose-600 font-semibold">{e.unblockedDmgP90}</span>
                          </td>
                          <td className="px-3.5 py-2.5">{e.netHpDeltaMean}</td>
                          <td className="px-3.5 py-2.5">{e.avgTurns}</td>
                          <td className="px-3.5 py-2.5">{e.flowStopCount > 0 ? <span className="text-rose-600 font-semibold">{e.flowStopCount}</span> : '0'}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            )}

            {telemetryTab === 'anomalies' && (
              <div className="rounded-2xl border border-stone-200 bg-white p-5 space-y-3">
                <h3 className="text-sm font-bold">去重异常签名 (Anomaly Signatures) — 点击任意代表种子直达 Audit 复现</h3>
                {selectedCohort.anomalies.map((a) => (
                  <div key={a.key} className="rounded-xl border border-rose-200/80 bg-rose-50/40 p-4 flex flex-wrap items-center justify-between gap-3">
                    <div className="space-y-1">
                      <div className="flex items-center gap-2 text-xs">
                        <span className="px-2 py-0.5 rounded bg-rose-600 text-white font-semibold">{a.classification}</span>
                        <span className="font-mono font-semibold text-slate-900">{a.exceptionType}</span>
                        <span className="text-stone-500">发生 {a.count} 次 · {a.encounterName}</span>
                      </div>
                      <div className="text-xs font-mono text-stone-600">{a.stackTopFrame}</div>
                    </div>
                    <div className="flex flex-wrap items-center gap-1.5">
                      {a.seeds.slice(0, 3).map((seed) => (
                        <button
                          key={seed}
                          type="button"
                          onClick={() =>
                            openRepro({
                              seed,
                              encounterName: a.encounterName,
                              sourceContext: `Anomaly · ${a.classification}`,
                              exceptionSummary: `${a.exceptionType} at ${a.stackTopFrame}`,
                            })
                          }
                          className="inline-flex items-center gap-1 rounded-lg bg-white border border-rose-300 px-2.5 py-1.5 text-xs font-mono font-medium text-rose-700 hover:bg-rose-600 hover:text-white transition cursor-pointer"
                        >
                          <Bug className="h-3 w-3" />#{seed}
                        </button>
                      ))}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </div>
        )}

        {/* STAGE 4: A/B COMPARISON */}
        {stage === 'compare' && (
          <div className="space-y-5">
            {/* Dual Banner: Stability Regression (Blocking) vs Balance Shift (Informational) */}
            <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
              <div className="rounded-2xl border-2 border-rose-300 bg-rose-50/80 p-5 space-y-2">
                <div className="flex items-center justify-between">
                  <span className="inline-flex items-center gap-1.5 text-xs font-bold text-rose-700 uppercase tracking-wide">
                    <ShieldAlert className="h-4 w-4" />
                    Stability Regression · 默认阻断门禁 (CLI Exit 4)
                  </span>
                  <span className="px-2 py-0.5 rounded bg-rose-600 text-white text-xs font-mono font-bold">
                    EXIT {compareReport.stabilityRegression.exitCode}
                  </span>
                </div>
                <p className="text-sm font-medium text-rose-950">{compareReport.stabilityRegression.reason}</p>
              </div>

              <div className="rounded-2xl border border-emerald-200 bg-emerald-50/60 p-5 space-y-2">
                <div className="flex items-center justify-between">
                  <span className="inline-flex items-center gap-1.5 text-xs font-bold text-emerald-700 uppercase tracking-wide">
                    <Sparkles className="h-4 w-4" />
                    Balance Shift · 信息性方向高亮（默认不阻断 CI）
                  </span>
                  <label className="inline-flex items-center gap-1.5 text-xs cursor-pointer">
                    <input
                      type="checkbox"
                      checked={optInBalanceGate}
                      onChange={(e) => setOptInBalanceGate(e.target.checked)}
                    />
                    <span>开启 Opt-in 平衡门禁</span>
                  </label>
                </div>
                <div className="text-sm text-emerald-950 tabular-nums">
                  配对完结胜率变动：
                  <strong className="text-emerald-700 mx-1">
                    +{compareReport.balanceShift.deltaCompletedWinRatePp}pp
                  </strong>
                  （95% CI [{compareReport.balanceShift.ci95[0]}, {compareReport.balanceShift.ci95[1]}]pp，McNemar p = {compareReport.balanceShift.mcnemarP}，{compareReport.pairedOverlapSeeds}/{compareReport.totalSeedsA} 重叠种子）
                </div>
              </div>
            </div>

            {/* Alignment Warnings + Policy Drift Demo Toggle */}
            <div className="rounded-xl border border-stone-200 bg-white px-4 py-3 flex flex-wrap items-center justify-between gap-3 text-xs">
              <div className="flex flex-wrap items-center gap-2">
                {compareReport.alignmentWarnings
                  .filter((w) => w.active)
                  .map((w) => (
                    <span key={w.code} className="inline-flex items-center gap-1.5 rounded-lg bg-amber-50 border border-amber-200 text-amber-900 px-2.5 py-1">
                      <AlertTriangle className="h-3.5 w-3.5 text-amber-600" />
                      <strong>{w.code}</strong>: {w.title}
                    </span>
                  ))}
              </div>
              <label className="inline-flex items-center gap-1.5 text-stone-600 cursor-pointer">
                <input
                  type="checkbox"
                  checked={policyDriftSim}
                  onChange={(e) => setPolicyDriftSim(e.target.checked)}
                />
                <span>模拟 Policy Drift 警告</span>
              </label>
            </div>

            {/* Prioritized Seed Flip List */}
            <div className="rounded-2xl border border-stone-200 bg-white p-5 space-y-3">
              <div className="flex items-center justify-between">
                <div>
                  <h3 className="text-sm font-bold">配对种子翻转榜 (Seed Flips — 按排查紧迫度排序)</h3>
                  <p className="text-xs text-stone-500">
                    基线 {compareReport.baselineLabel} vs 候选 {compareReport.candidateLabel}，同种子直接定位引入故障或胜负逆转。
                  </p>
                </div>
              </div>
              <div className="space-y-2">
                {compareReport.seedFlips.map((sf) => (
                  <div
                    key={sf.seed}
                    className="rounded-xl border border-stone-200 px-4 py-2.5 flex flex-wrap items-center justify-between gap-3 text-xs hover:bg-stone-50"
                  >
                    <div className="flex items-center gap-3 flex-wrap">
                      <span className="font-mono font-bold text-slate-900">#{sf.seed}</span>
                      <span
                        className={`px-2 py-0.5 rounded font-semibold ${
                          sf.priority.includes('Crash')
                            ? 'bg-rose-100 text-rose-700'
                            : sf.priority.includes('Budget')
                              ? 'bg-amber-100 text-amber-800'
                              : sf.priority === 'RunVictory -> Death'
                                ? 'bg-orange-100 text-orange-700'
                                : 'bg-emerald-100 text-emerald-700'
                        }`}
                      >
                        {sf.priority}
                      </span>
                      <span className="text-stone-600">
                        {sf.actFloor} · {sf.encounterName}
                      </span>
                    </div>
                    <button
                      type="button"
                      onClick={() =>
                        openRepro({
                          seed: sf.seed,
                          encounterName: sf.encounterName,
                          sourceContext: `A/B Seed Flip · ${sf.priority}`,
                        })
                      }
                      className="inline-flex items-center gap-1 rounded-lg border border-blue-200 bg-blue-50 text-blue-700 px-3 py-1 font-medium hover:bg-blue-600 hover:text-white transition cursor-pointer"
                    >
                      <Bug className="h-3.5 w-3.5" />
                      Audit 复现对比
                    </button>
                  </div>
                ))}
              </div>
            </div>

            {/* FDR-Protected Card Diff Table */}
            <div className="rounded-2xl border border-stone-200 bg-white p-5 space-y-3">
              <div>
                <h3 className="text-sm font-bold">多卡 A/B 变动表（Benjamini-Hochberg FDR q &lt; 0.10 + 样本量防噪）</h3>
                <p className="text-xs text-stone-500">
                  样本数 n &lt; 20（如寒镜倒影）自动抑制红绿高亮，避免 75 张卡批量比较出现假阳性。
                </p>
              </div>
              <CardCompareTable rows={compareReport.cardDiffs} />
            </div>
          </div>
        )}
      </main>

      <AuditReproDrawer sim={sim} />
    </div>
  );
}
