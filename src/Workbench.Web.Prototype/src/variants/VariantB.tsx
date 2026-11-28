// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Variant B: 工程控制台与历史抽屉 (IDE Command Console)
// Structure: Dark obsidian 3-pane IDE (left icon rail + persistent History/Quick-Launch sidebar + master-detail split workspace + always-accessible bottom Live Worker/SSE/CLI dock).

import { useState } from 'react';
import {
  Activity,
  AlertTriangle,
  BarChart3,
  Bug,
  ChevronDown,
  ChevronUp,
  Copy,
  GitCompare,
  Pin,
  Play,
  ShieldAlert,
  Square,
  Stethoscope,
  Terminal,
} from 'lucide-react';
import { MOD_CLOSURE } from '../mockData';
import type { CardTelemetryRow } from '../types';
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

type PaneView = 'checkup' | 'telemetry' | 'compare';

export function VariantB({ sim }: { sim: WorkbenchSim }) {
  const [view, setView] = useState<PaneView>('telemetry');
  const [dockOpen, setDockOpen] = useState(true);
  const [dockTab, setDockTab] = useState<'workers' | 'logs' | 'cli'>('workers');
  const [quickLaunchOpen, setQuickLaunchOpen] = useState(true);
  const [selectedCard, setSelectedCard] = useState<CardTelemetryRow>(sim.selectedCohort.cards[0]);
  const [metricPanel, setMetricPanel] = useState<'damage' | 'block' | 'draft' | 'encounters'>('damage');

  const {
    games,
    selectedGameId,
    setSelectedGameId,
    checkupDepth,
    setCheckupDepth,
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
    openRepro,
    equivalentCli,
  } = sim;

  return (
    <div className="h-screen flex flex-col bg-[#0B0E14] text-slate-100 overflow-hidden select-none">
      {/* Compact IDE Title Bar */}
      <header className="h-10 shrink-0 border-b border-slate-800 bg-[#0F131C] px-3 flex items-center justify-between text-xs">
        <div className="flex items-center gap-3">
          <span className="font-mono font-bold text-sky-400">STS2-WORKBENCH</span>
          <span className="text-slate-500">|</span>
          <span className="font-mono text-slate-200">FrostbladeMod@0.4.2-dev</span>
          <select
            value={selectedGameId}
            onChange={(e) => setSelectedGameId(e.target.value)}
            className="bg-slate-900 border border-slate-700 rounded px-2 py-0.5 text-[11px] font-mono text-sky-300"
          >
            {games.map((g) => (
              <option key={g.id} value={g.id}>
                sts2.dll {g.version} ({g.commit})
              </option>
            ))}
          </select>
        </div>

        <div className="flex items-center gap-2 font-mono text-[11px]">
          <button
            type="button"
            onClick={() => {
              setView('checkup');
              runCheckup('fail');
            }}
            className="inline-flex items-center gap-1 px-2.5 py-1 rounded bg-slate-800 hover:bg-slate-700 border border-slate-700 text-amber-300 cursor-pointer"
          >
            <Stethoscope className="h-3 w-3" />
            快速体检
          </button>
          {activeJob.status === 'running' ? (
            <button
              type="button"
              onClick={cancelCohort}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded bg-rose-600 hover:bg-rose-500 text-white cursor-pointer"
            >
              <Square className="h-3 w-3" />
              取消 ({activeJob.completedRuns}/{activeJob.targetRuns})
            </button>
          ) : (
            <button
              type="button"
              onClick={() => {
                setDockOpen(true);
                startCohort();
              }}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded bg-sky-600 hover:bg-sky-500 text-white cursor-pointer"
            >
              <Play className="h-3 w-3" />
              启动 {launchConfig.sampleCount} 局
            </button>
          )}
        </div>
      </header>

      {/* Main 3-Pane Body */}
      <div className="flex-1 flex min-h-0">
        {/* Pane 1: Slim Activity Icon Rail */}
        <aside className="w-12 shrink-0 border-r border-slate-800 bg-[#0D1118] flex flex-col items-center py-2.5 gap-2">
          {[
            { id: 'checkup', icon: Stethoscope, label: '体检' },
            { id: 'telemetry', icon: BarChart3, label: '遥测' },
            { id: 'compare', icon: GitCompare, label: 'A/B' },
          ].map((item) => {
            const Icon = item.icon;
            const active = view === item.id;
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => setView(item.id as PaneView)}
                title={item.label}
                className={`w-9 h-9 rounded-lg flex flex-col items-center justify-center gap-0.5 text-[9px] transition cursor-pointer ${
                  active
                    ? 'bg-sky-500/20 text-sky-300 ring-1 ring-sky-500/50'
                    : 'text-slate-400 hover:bg-slate-800 hover:text-slate-200'
                }`}
              >
                <Icon className="h-4 w-4" />
                <span>{item.label}</span>
              </button>
            );
          })}
          <div className="mt-auto">
            <button
              type="button"
              onClick={() =>
                openRepro({
                  seed: 104829,
                  encounterName: '古铜机偶 (Act 2 Boss)',
                  sourceContext: 'IDE Rail Quick Repro',
                })
              }
              title="打开 Audit Repro 抽屉"
              className="w-9 h-9 rounded-lg flex flex-col items-center justify-center gap-0.5 text-[9px] text-rose-400 hover:bg-rose-500/15 cursor-pointer"
            >
              <Bug className="h-4 w-4" />
              <span>Repro</span>
            </button>
          </div>
        </aside>

        {/* Pane 2: Persistent History Explorer + Inline Quick Launch Sidebar */}
        <aside className="w-64 shrink-0 border-r border-slate-800 bg-[#101520] flex flex-col min-h-0">
          {/* Collapsible Inline Quick Launch */}
          <div className="border-b border-slate-800">
            <button
              type="button"
              onClick={() => setQuickLaunchOpen((v) => !v)}
              className="w-full px-3 py-2 flex items-center justify-between text-[11px] font-semibold uppercase tracking-wider text-slate-400 hover:text-slate-200 cursor-pointer"
            >
              <span>快速发射配置</span>
              {quickLaunchOpen ? <ChevronUp className="h-3.5 w-3.5" /> : <ChevronDown className="h-3.5 w-3.5" />}
            </button>
            {quickLaunchOpen && (
              <div className="px-3 pb-3 space-y-2 text-[11px]">
                <div className="grid grid-cols-2 gap-1">
                  {(['full-run', 'encounter'] as const).map((k) => (
                    <button
                      key={k}
                      type="button"
                      onClick={() => setLaunchConfig((c) => ({ ...c, cohortKind: k }))}
                      className={`py-1 rounded font-mono border cursor-pointer ${
                        launchConfig.cohortKind === k
                          ? 'bg-sky-500/20 border-sky-500/50 text-sky-200'
                          : 'border-slate-800 text-slate-400'
                      }`}
                    >
                      {k}
                    </button>
                  ))}
                </div>
                <div className="grid grid-cols-2 gap-1.5">
                  <select
                    value={launchConfig.sampleCount}
                    onChange={(e) => setLaunchConfig((c) => ({ ...c, sampleCount: Number(e.target.value) }))}
                    className="bg-slate-900 border border-slate-700 rounded px-1.5 py-1 font-mono"
                  >
                    <option value={100}>100 runs</option>
                    <option value={500}>500 runs</option>
                    <option value={2000}>2000 runs</option>
                  </select>
                  <select
                    value={launchConfig.draftMode}
                    onChange={(e) => setLaunchConfig((c) => ({ ...c, draftMode: e.target.value as typeof c.draftMode }))}
                    className="bg-slate-900 border border-slate-700 rounded px-1.5 py-1 font-mono"
                  >
                    <option value="heuristic">heuristic</option>
                    <option value="explore">explore</option>
                  </select>
                </div>
                <label className="flex items-center gap-1.5 text-slate-300 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={launchConfig.usePolicyHint}
                    onChange={(e) => setLaunchConfig((c) => ({ ...c, usePolicyHint: e.target.checked }))}
                  />
                  <span className="truncate">Policy Hint (frostblade-v1)</span>
                </label>
              </div>
            )}
          </div>

          {/* Local SQLite History Explorer */}
          <div className="px-3 py-2 text-[11px] font-semibold uppercase tracking-wider text-slate-400 flex items-center justify-between">
            <span>历史批次 (SQLite WAL)</span>
            <span className="font-mono text-slate-500">{history.length}</span>
          </div>
          <div className="flex-1 overflow-y-auto px-2 pb-3 space-y-1.5">
            {history.map((h) => {
              const active = h.jobId === selectedJobId;
              return (
                <div
                  key={h.jobId}
                  onClick={() => {
                    setSelectedJobId(h.jobId);
                    setView('telemetry');
                  }}
                  className={`rounded-lg border p-2.5 text-xs cursor-pointer transition ${
                    active
                      ? 'bg-sky-500/15 border-sky-500/50'
                      : 'bg-slate-900/60 border-slate-800 hover:border-slate-700'
                  }`}
                >
                  <div className="flex items-start justify-between gap-1">
                    <div className="font-medium text-slate-100 leading-snug">{h.label}</div>
                    {h.pinned && <Pin className="h-3 w-3 shrink-0 text-amber-400" />}
                  </div>
                  <div className="mt-1.5 flex items-center justify-between font-mono text-[10px] tabular-nums">
                    <span className="text-emerald-400">WR {h.completedWinRate.toFixed(1)}%</span>
                    <span className={h.flowStopRate > 2 ? 'text-rose-400' : 'text-slate-400'}>
                      FS {h.flowStopRate}%
                    </span>
                    <span className="text-slate-500">{h.cohortKind}</span>
                  </div>
                  {h.status === 'cancelled' && (
                    <div className="mt-1 text-[10px] font-mono text-amber-400">PARTIAL_COHORT</div>
                  )}
                </div>
              );
            })}

            <button
              type="button"
              onClick={() => setView('compare')}
              className="w-full mt-2 rounded-lg border border-dashed border-sky-500/50 bg-sky-500/10 py-2 text-xs font-medium text-sky-300 hover:bg-sky-500/20 cursor-pointer"
            >
              对比固定基线 v0.4.1 ↔ v0.4.2
            </button>
          </div>
        </aside>

        {/* Pane 3: Main Workspace + Bottom Live Dock */}
        <div className="flex-1 flex flex-col min-w-0 min-h-0">
          <div className="flex-1 overflow-y-auto p-4 space-y-4">
            {/* VIEW: CHECKUP */}
            {view === 'checkup' && (
              <div className="space-y-4">
                <div className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-800 pb-3">
                  <div>
                    <h2 className="text-sm font-bold flex items-center gap-2">
                      <span>跨版本兼容体检 (workbench-checkup/v1)</span>
                      <span
                        className={`px-2 py-0.5 rounded font-mono text-[11px] ${
                          checkupResult.verdict === 'ModIncompatible'
                            ? 'bg-rose-500/20 text-rose-300 border border-rose-500/40'
                            : 'bg-amber-500/20 text-amber-300 border border-amber-500/40'
                        }`}
                      >
                        {checkupResult.verdict} (exit {checkupResult.exitCode})
                      </span>
                    </h2>
                  </div>
                  <div className="flex items-center gap-2 text-xs">
                    <select
                      value={checkupDepth}
                      onChange={(e) => setCheckupDepth(e.target.value as typeof checkupDepth)}
                      className="bg-slate-900 border border-slate-700 rounded px-2 py-1 font-mono"
                    >
                      <option value="static">--depth static</option>
                      <option value="quick">--depth quick</option>
                      <option value="full">--depth full</option>
                    </select>
                    <button
                      type="button"
                      onClick={() => runCheckup('fail')}
                      disabled={checkupRunning}
                      className="px-2.5 py-1 rounded bg-rose-600/90 hover:bg-rose-500 text-white font-medium cursor-pointer"
                    >
                      重跑 (含 target 报错)
                    </button>
                    <button
                      type="button"
                      onClick={() => runCheckup('warn')}
                      disabled={checkupRunning}
                      className="px-2.5 py-1 rounded bg-slate-800 hover:bg-slate-700 border border-slate-700 cursor-pointer"
                    >
                      重跑 (仅上游警告)
                    </button>
                    <button
                      type="button"
                      onClick={() => navigator.clipboard?.writeText(checkupResult.fixPromptBundle).catch(() => {})}
                      className="inline-flex items-center gap-1 px-2.5 py-1 rounded bg-sky-600 hover:bg-sky-500 text-white cursor-pointer"
                    >
                      <Copy className="h-3 w-3" />
                      复制 Fix Prompt
                    </button>
                  </div>
                </div>

                <div className="grid grid-cols-1 xl:grid-cols-12 gap-4">
                  {/* Findings Table */}
                  <div className="xl:col-span-8 space-y-2.5">
                    <div className="grid grid-cols-3 gap-2 text-xs">
                      {checkupResult.stages.map((s) => (
                        <div key={s.stage} className="rounded-lg border border-slate-800 bg-[#131822] p-2.5">
                          <div className="flex justify-between font-mono text-[11px]">
                            <span className="text-slate-300">S{s.stage} · {s.status.toUpperCase()}</span>
                            <span className="text-slate-500">{s.elapsedSec}s</span>
                          </div>
                          <div className="text-[11px] text-slate-400 mt-1 leading-snug">{s.summary}</div>
                        </div>
                      ))}
                    </div>

                    {checkupResult.findings.map((f) => (
                      <div key={f.id} className="rounded-lg border border-slate-800 bg-[#131822] p-3 text-xs space-y-1.5">
                        <div className="flex items-center justify-between gap-2">
                          <div className="flex items-center gap-2 font-mono text-[11px]">
                            <span
                              className={`px-1.5 py-0.5 rounded ${
                                f.blame === 'target-mod'
                                  ? 'bg-rose-500/20 text-rose-300'
                                  : 'bg-amber-500/20 text-amber-300'
                              }`}
                            >
                              {f.blame}
                            </span>
                            <span className="text-sky-300">{f.code}</span>
                            <span className="text-slate-500">Stage {f.stage}</span>
                          </div>
                          {f.seed && (
                            <button
                              type="button"
                              onClick={() =>
                                openRepro({
                                  seed: f.seed!,
                                  encounterName: 'Act 1 冒烟首战',
                                  sourceContext: 'Checkup Stage 3 Softlock',
                                  exceptionSummary: f.detail,
                                })
                              }
                              className="px-2 py-0.5 rounded bg-rose-600 text-white font-mono text-[11px] cursor-pointer"
                            >
                              repro #{f.seed}
                            </button>
                          )}
                        </div>
                        <div className="font-medium text-slate-100">{f.title}</div>
                        <div className="text-slate-400">{f.detail}</div>
                        {f.symbolDiff && (
                          <div className="rounded bg-black/50 p-2 font-mono text-[11px] space-y-0.5">
                            <div className="text-rose-400">- {f.symbolDiff.expected}</div>
                            {f.symbolDiff.actualOverloads.map((ov) => (
                              <div key={ov} className="text-emerald-400">+ {ov}</div>
                            ))}
                          </div>
                        )}
                      </div>
                    ))}
                  </div>

                  {/* Right Inspector: Cross-Version + Closure */}
                  <div className="xl:col-span-4 space-y-3 text-xs">
                    <div className="rounded-lg border border-slate-800 bg-[#131822] p-3 space-y-2">
                      <div className="font-mono text-[11px] text-slate-400 uppercase">跨版本矩阵</div>
                      {checkupResult.crossVersionMatrix.map((m) => (
                        <div key={m.gameVersion} className="flex items-center justify-between border-t border-slate-800 pt-2">
                          <div>
                            <div className="font-mono font-semibold">{m.gameVersion}</div>
                            <div className="text-[11px] text-slate-400">{m.deltaNote}</div>
                          </div>
                          <span className={`font-mono text-[11px] ${m.verdict === 'Pass' ? 'text-emerald-400' : 'text-rose-400'}`}>
                            {m.verdict}
                          </span>
                        </div>
                      ))}
                    </div>
                    <div className="rounded-lg border border-slate-800 bg-[#131822] p-3 space-y-2">
                      <div className="font-mono text-[11px] text-slate-400 uppercase">4 级闭包 & ModelDb 清点</div>
                      {MOD_CLOSURE.map((c) => (
                        <div key={c.modId} className="text-[11px] border-t border-slate-800 pt-1.5">
                          <div className="flex justify-between font-mono">
                            <span className="text-slate-200">{c.modId}@{c.version}</span>
                            <span className="text-sky-400">T{c.tier}</span>
                          </div>
                          <div className="text-slate-500 truncate">{c.variantSelected}</div>
                        </div>
                      ))}
                    </div>
                  </div>
                </div>
              </div>
            )}

            {/* VIEW: TELEMETRY (Master-Detail Split: Table + Synchronized Right Inspector Chart) */}
            {view === 'telemetry' && (
              <div className="space-y-4">
                {/* Compact Telemetry Strip */}
                <div className="grid grid-cols-2 xl:grid-cols-5 gap-2.5 text-xs tabular-nums">
                  <div className="rounded-lg border border-slate-800 bg-[#131822] p-3">
                    <div className="text-slate-400 text-[11px]">completed_win_rate</div>
                    <div className="text-lg font-bold text-emerald-400 mt-0.5">
                      {selectedCohort.completedWinRate.toFixed(2)}%
                    </div>
                    <div className="text-[10px] font-mono text-slate-500">
                      CI95 [{selectedCohort.completedWinRateCi95[0]}, {selectedCohort.completedWinRateCi95[1]}]
                    </div>
                  </div>
                  <div className="rounded-lg border border-slate-800 bg-[#131822] p-3">
                    <div className="text-slate-400 text-[11px]">gross_victory_rate</div>
                    <div className="text-lg font-bold text-slate-100 mt-0.5">{selectedCohort.grossVictoryRate}%</div>
                    <div className="text-[10px] font-mono text-slate-500">
                      V:{selectedCohort.runVictory} / D:{selectedCohort.death}
                    </div>
                  </div>
                  <div className="rounded-lg border border-rose-900/70 bg-rose-950/20 p-3">
                    <div className="text-rose-300 text-[11px]">flow_stop_rate (隔离)</div>
                    <div className="text-lg font-bold text-rose-400 mt-0.5">{selectedCohort.flowStopRate}%</div>
                    <div className="text-[10px] font-mono text-rose-300/75">
                      C:{selectedCohort.flowStopCrash} S:{selectedCohort.flowStopSoftlock} B:{selectedCohort.flowStopBudget} U:{selectedCohort.flowStopUnsupported}
                    </div>
                  </div>
                  <div className="rounded-lg border border-slate-800 bg-[#131822] p-3">
                    <div className="text-slate-400 text-[11px]">Policy / Hint</div>
                    <div className="text-sm font-mono font-semibold text-sky-300 mt-1">
                      {selectedCohort.policyPreset}·{selectedCohort.draftMode}
                    </div>
                    <div className="text-[10px] font-mono text-slate-500">
                      {selectedCohort.policyHintId ?? 'none'}
                    </div>
                  </div>
                  <div className="rounded-lg border border-slate-800 bg-[#131822] p-3">
                    <div className="text-slate-400 text-[11px]">异常签名 Top-1</div>
                    <button
                      type="button"
                      onClick={() =>
                        openRepro({
                          seed: selectedCohort.anomalies[0].seeds[0],
                          encounterName: selectedCohort.anomalies[0].encounterName,
                          sourceContext: 'Telemetry KPI Anomaly',
                        })
                      }
                      className="mt-1 inline-flex items-center gap-1 text-[11px] font-mono text-rose-400 hover:underline cursor-pointer"
                    >
                      <Bug className="h-3 w-3" />
                      Crash ×7 · Repro #{selectedCohort.anomalies[0].seeds[0]}
                    </button>
                  </div>
                </div>

                {/* Master-Detail Split: Left TanStack Table / Right Interactive Chart Lens */}
                <div className="grid grid-cols-1 xl:grid-cols-12 gap-4">
                  <div className="xl:col-span-7 rounded-lg border border-slate-800 bg-[#131822] p-3.5 space-y-2.5">
                    <div className="flex items-center justify-between">
                      <span className="text-xs font-semibold text-slate-200">
                        卡牌遥测明细（点击行联动右侧单卡透视，点箭头展开 +0/+1 升级桶）
                      </span>
                    </div>
                    <CardTelemetryTable
                      cards={selectedCohort.cards}
                      dark
                      compact
                      selectedCardId={selectedCard.cardId}
                      onSelectCard={setSelectedCard}
                    />
                  </div>

                  <div className="xl:col-span-5 space-y-3">
                    {/* Selected Card Micro Inspector */}
                    <div className="rounded-lg border border-sky-500/30 bg-[#131822] p-3.5 text-xs space-y-2">
                      <div className="flex items-center justify-between">
                        <div>
                          <span className="font-bold text-sky-300">{selectedCard.name}</span>
                          <span className="ml-2 font-mono text-[10px] text-slate-500">{selectedCard.cardId}</span>
                        </div>
                        <span className="font-mono text-[11px] text-slate-400">
                          打出率 {selectedCard.playRateWhenDrawn}%
                        </span>
                      </div>
                      <div className="grid grid-cols-3 gap-2 font-mono tabular-nums text-[11px]">
                        <div className="rounded bg-slate-900 p-2">
                          <div className="text-slate-500">Tier-1 直伤</div>
                          <div className="text-rose-400 font-bold">{selectedCard.directCardDamagePerPlay}</div>
                        </div>
                        <div className="rounded bg-slate-900 p-2">
                          <div className="text-slate-500">Tier-2 派生</div>
                          <div className="text-amber-400 font-bold">{selectedCard.derivedIndirectDamagePerPlay}</div>
                        </div>
                        <div className="rounded bg-slate-900 p-2">
                          <div className="text-slate-500">有效格挡</div>
                          <div className="text-sky-400 font-bold">
                            {selectedCard.effectiveBlockPerPlay} ({selectedCard.effectiveBlockRate}%)
                          </div>
                        </div>
                      </div>
                    </div>

                    {/* Switchable ECharts Lens */}
                    <div className="rounded-lg border border-slate-800 bg-[#131822] p-3.5 space-y-2">
                      <div className="flex flex-wrap gap-1 text-[11px]">
                        {[
                          { id: 'damage', label: '两层伤害' },
                          { id: 'block', label: '比例池格挡' },
                          { id: 'draft', label: 'Pick Lift' },
                          { id: 'encounters', label: '怪物威胁' },
                        ].map((tab) => (
                          <button
                            key={tab.id}
                            type="button"
                            onClick={() => setMetricPanel(tab.id as typeof metricPanel)}
                            className={`px-2.5 py-1 rounded font-medium cursor-pointer ${
                              metricPanel === tab.id
                                ? 'bg-sky-500/20 text-sky-300 border border-sky-500/40'
                                : 'text-slate-400 hover:bg-slate-800'
                            }`}
                          >
                            {tab.label}
                          </button>
                        ))}
                      </div>
                      {metricPanel === 'damage' && <DamageTierChart cards={selectedCohort.cards} dark height={250} />}
                      {metricPanel === 'block' && <EffectiveBlockPoolChart cards={selectedCohort.cards} dark height={250} />}
                      {metricPanel === 'draft' && <DraftLiftChart cards={selectedCohort.cards} dark height={250} />}
                      {metricPanel === 'encounters' && <EncounterThreatChart encounters={selectedCohort.encounters} dark height={250} />}
                    </div>

                    <div className="rounded-lg border border-slate-800 bg-[#131822] p-3.5">
                      <div className="text-xs font-semibold text-slate-300 mb-1">Act 推进漏斗</div>
                      <OutcomeFunnelChart cohort={selectedCohort} dark height={175} />
                    </div>
                  </div>
                </div>
              </div>
            )}

            {/* VIEW: A/B COMPARE */}
            {view === 'compare' && (
              <div className="space-y-4">
                <div className="grid grid-cols-1 xl:grid-cols-2 gap-3 text-xs">
                  <div className="rounded-lg border border-rose-500/50 bg-rose-950/25 p-3.5 space-y-1">
                    <div className="flex items-center justify-between font-mono">
                      <span className="text-rose-300 font-bold flex items-center gap-1.5">
                        <ShieldAlert className="h-4 w-4" />
                        STABILITY_REGRESSION (DEFAULT BLOCK)
                      </span>
                      <span className="px-1.5 py-0.5 rounded bg-rose-600 text-white">EXIT 4</span>
                    </div>
                    <div className="text-rose-100">{compareReport.stabilityRegression.reason}</div>
                  </div>
                  <div className="rounded-lg border border-emerald-500/40 bg-emerald-950/20 p-3.5 space-y-1">
                    <div className="flex items-center justify-between">
                      <span className="font-mono text-emerald-300 font-bold">
                        BALANCE_SHIFT (INFO · Δ +{compareReport.balanceShift.deltaCompletedWinRatePp}pp, p={compareReport.balanceShift.mcnemarP})
                      </span>
                      <div className="flex items-center gap-3 text-[11px]">
                        <label className="inline-flex items-center gap-1 cursor-pointer">
                          <input type="checkbox" checked={policyDriftSim} onChange={(e) => setPolicyDriftSim(e.target.checked)} />
                          Policy Drift
                        </label>
                        <label className="inline-flex items-center gap-1 cursor-pointer">
                          <input type="checkbox" checked={optInBalanceGate} onChange={(e) => setOptInBalanceGate(e.target.checked)} />
                          Opt-in Gate
                        </label>
                      </div>
                    </div>
                    <div className="text-slate-300">
                      配对重叠种子 {compareReport.pairedOverlapSeeds}/{compareReport.totalSeedsA}；
                      {compareReport.alignmentWarnings
                        .filter((w) => w.active)
                        .map((w) => w.code)
                        .join(', ')}
                    </div>
                  </div>
                </div>

                <div className="grid grid-cols-1 xl:grid-cols-12 gap-4">
                  <div className="xl:col-span-5 rounded-lg border border-slate-800 bg-[#131822] p-3.5 space-y-2">
                    <div className="text-xs font-semibold text-slate-200">
                      Seed Flips 优先排查队列（点击直达 Audit Repro）
                    </div>
                    {compareReport.seedFlips.map((sf) => (
                      <div
                        key={sf.seed}
                        className="rounded border border-slate-800 bg-slate-900/70 px-2.5 py-2 flex items-center justify-between gap-2 text-xs"
                      >
                        <div>
                          <div className="flex items-center gap-2 font-mono">
                            <span className="text-sky-300 font-bold">#{sf.seed}</span>
                            <span className={sf.priority.includes('Crash') ? 'text-rose-400' : 'text-amber-300'}>
                              {sf.priority}
                            </span>
                          </div>
                          <div className="text-[11px] text-slate-400">
                            {sf.actFloor} · {sf.encounterName}
                          </div>
                        </div>
                        <button
                          type="button"
                          onClick={() =>
                            openRepro({
                              seed: sf.seed,
                              encounterName: sf.encounterName,
                              sourceContext: `IDE Seed Flip · ${sf.priority}`,
                            })
                          }
                          className="px-2 py-1 rounded bg-sky-600/90 hover:bg-sky-500 text-white text-[11px] font-mono cursor-pointer"
                        >
                          repro
                        </button>
                      </div>
                    ))}
                  </div>
                  <div className="xl:col-span-7 rounded-lg border border-slate-800 bg-[#131822] p-3.5 space-y-2">
                    <div className="text-xs font-semibold text-slate-200">
                      多卡变动表 (BH FDR q &lt; 0.10 + n &lt; 20 高亮抑制)
                    </div>
                    <CardCompareTable rows={compareReport.cardDiffs} dark compact />
                  </div>
                </div>
              </div>
            )}
          </div>

          {/* Persistent Bottom Live Dock (Workers / SSE Logs / CLI Parity) */}
          <footer
            className={`shrink-0 border-t border-slate-800 bg-[#0E131D] transition-all pb-14 ${
              dockOpen ? 'h-48' : 'h-9'
            } flex flex-col`}
          >
            <div className="h-9 shrink-0 px-3 flex items-center justify-between border-b border-slate-800/80 text-[11px]">
              <div className="flex items-center gap-3">
                <button
                  type="button"
                  onClick={() => setDockOpen((v) => !v)}
                  className="inline-flex items-center gap-1 font-mono font-semibold text-slate-300 cursor-pointer"
                >
                  <Activity className={`h-3.5 w-3.5 ${activeJob.status === 'running' ? 'text-sky-400 animate-pulse' : 'text-slate-500'}`} />
                  LIVE ENGINE DOCK
                  {dockOpen ? <ChevronDown className="h-3 w-3" /> : <ChevronUp className="h-3 w-3" />}
                </button>
                {dockOpen && (
                  <div className="flex items-center gap-1">
                    {(['workers', 'logs', 'cli'] as const).map((t) => (
                      <button
                        key={t}
                        type="button"
                        onClick={() => setDockTab(t)}
                        className={`px-2 py-0.5 rounded font-mono cursor-pointer ${
                          dockTab === t ? 'bg-slate-800 text-sky-300' : 'text-slate-500 hover:text-slate-300'
                        }`}
                      >
                        {t === 'workers' ? `Worker 池 (${activeJob.workers.length})` : t === 'logs' ? '独立 stdout/SSE 日志' : '等价 CLI'}
                      </button>
                    ))}
                  </div>
                )}
              </div>
              <div className="flex items-center gap-3 font-mono tabular-nums text-slate-400">
                <span>
                  {activeJob.completedRuns}/{activeJob.targetRuns} ({activeJob.throughputPerSec}/s)
                </span>
                {activeJob.status === 'running' && (
                  <span className="text-emerald-400">WR {activeJob.liveCompletedWinRate}%</span>
                )}
              </div>
            </div>

            {dockOpen && (
              <div className="flex-1 overflow-y-auto px-3 py-2 text-[11px]">
                {dockTab === 'workers' && (
                  <div className="grid grid-cols-4 lg:grid-cols-8 gap-1.5 font-mono tabular-nums">
                    {activeJob.workers.map((w) => (
                      <div
                        key={w.id}
                        className={`rounded border px-2 py-1.5 ${
                          w.status === 'respawned'
                            ? 'border-rose-500/60 bg-rose-950/30'
                            : 'border-slate-800 bg-slate-900/70'
                        }`}
                      >
                        <div className="flex justify-between text-sky-300 font-semibold">
                          <span>{w.id}</span>
                          <span className="text-slate-500">{w.ramMb}M</span>
                        </div>
                        <div className="text-slate-300">{w.completed} done</div>
                      </div>
                    ))}
                  </div>
                )}
                {dockTab === 'logs' && (
                  <div className="font-mono space-y-0.5">
                    {activeJob.logs.map((l, idx) => (
                      <div key={idx} className="flex gap-2">
                        <span className="text-slate-500">{l.ts}</span>
                        <span className={l.level === 'err' ? 'text-rose-400' : l.level === 'warn' ? 'text-amber-300' : 'text-slate-300'}>
                          {l.msg}
                        </span>
                      </div>
                    ))}
                  </div>
                )}
                {dockTab === 'cli' && (
                  <div className="flex items-center gap-2 font-mono text-emerald-300">
                    <Terminal className="h-3.5 w-3.5 shrink-0" />
                    <code className="break-all">{equivalentCli}</code>
                  </div>
                )}
              </div>
            )}
          </footer>
        </div>
      </div>

      <AuditReproDrawer sim={sim} dark />
    </div>
  );
}
