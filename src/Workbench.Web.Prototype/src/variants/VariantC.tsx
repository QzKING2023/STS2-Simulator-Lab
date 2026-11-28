// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Variant C: 单页诊断简报画布 + 浮动发射台 (Executive Living Report Canvas)
// Structure: Single continuous editorial report stream with sticky right TOC pulse rail, floating Launch Modal, and IN-PLACE A/B delta overlay toggle directly over the telemetry sections!

import { useState } from 'react';
import {
  Activity,
  AlertTriangle,
  Bug,
  CheckCircle2,
  ClipboardCopy,
  GitCompare,
  Play,
  Rocket,
  ShieldAlert,
  Sparkles,
  Square,
  Stethoscope,
  Terminal,
  X,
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

export function VariantC({ sim }: { sim: WorkbenchSim }) {
  // Signature interaction of Variant C: toggle A/B comparison IN-PLACE over the single living report!
  const [overlayAB, setOverlayAB] = useState(true);
  const [launcherOpen, setLauncherOpen] = useState(false);
  const [copiedPrompt, setCopiedPrompt] = useState(false);

  const {
    games,
    activeGame,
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
    selectedCohort,
    compareReport,
    policyDriftSim,
    setPolicyDriftSim,
    openRepro,
    equivalentCli,
  } = sim;

  const toc = [
    { id: 'sec-checkup', label: '1. 兼容体检结论', status: checkupResult.verdict === 'ModIncompatible' ? 'err' : 'ok' },
    { id: 'sec-outcome', label: '2. 胜率与 FlowStop 剥离', status: compareReport.stabilityRegression.triggered ? 'err' : 'ok' },
    { id: 'sec-anomalies', label: '3. 异常签名 & Seed Flips', status: 'err' },
    { id: 'sec-draft', label: '4. 选牌漏斗与 Pick Lift', status: 'ok' },
    { id: 'sec-combat', label: '5. 两层伤害 & 有效格挡池', status: 'ok' },
    { id: 'sec-encounters', label: '6. 怪物威胁热力矩阵', status: 'ok' },
  ];

  const copyPrompt = () => {
    navigator.clipboard?.writeText(checkupResult.fixPromptBundle).catch(() => {});
    setCopiedPrompt(true);
    window.setTimeout(() => setCopiedPrompt(false), 1500);
  };

  return (
    <div className="min-h-screen bg-[#F3F5F9] text-slate-900 pb-28">
      {/* Minimal Editorial Top Bar */}
      <header className="sticky top-0 z-30 border-b border-slate-200/90 bg-white/90 backdrop-blur-md">
        <div className="mx-auto max-w-7xl px-6 h-14 flex items-center justify-between gap-4">
          <div className="flex items-center gap-3">
            <span className="font-bold tracking-tight text-slate-950">霜刃学派 · 诊断简报</span>
            <span className="text-xs font-mono px-2 py-0.5 rounded bg-slate-100 text-slate-600">
              v0.4.2-dev
            </span>
            <select
              value={selectedGameId}
              onChange={(e) => setSelectedGameId(e.target.value)}
              className="text-xs rounded-md border border-slate-300 bg-white px-2 py-1 font-mono"
            >
              {games.map((g) => (
                <option key={g.id} value={g.id}>
                  STS2 {g.version}
                </option>
              ))}
            </select>
          </div>

          <div className="flex items-center gap-2.5 text-xs">
            {/* In-Place A/B Overlay Toggle */}
            <button
              type="button"
              onClick={() => setOverlayAB((v) => !v)}
              className={`inline-flex items-center gap-1.5 rounded-full px-3.5 py-1.5 font-semibold border transition cursor-pointer ${
                overlayAB
                  ? 'bg-indigo-600 text-white border-indigo-600 shadow-xs'
                  : 'bg-white text-slate-700 border-slate-300 hover:bg-slate-50'
              }`}
            >
              <GitCompare className="h-3.5 w-3.5" />
              {overlayAB ? '原地叠加对比：v0.4.1 基线 (开)' : '开启原地 A/B 对比'}
            </button>

            <button
              type="button"
              onClick={() => setLauncherOpen(true)}
              className="inline-flex items-center gap-1.5 rounded-full bg-slate-950 hover:bg-slate-800 text-white px-4 py-1.5 font-semibold shadow-xs cursor-pointer"
            >
              <Rocket className="h-3.5 w-3.5 text-amber-300" />
              发起体检 / 队列压测
            </button>
          </div>
        </div>

        {/* Inline Live Run Progress Ribbon (only when running or just cancelled) */}
        {(activeJob.status === 'running' || activeJob.status === 'cancelled') && (
          <div className="border-t border-indigo-100 bg-indigo-50/90 px-6 py-2">
            <div className="mx-auto max-w-7xl flex flex-wrap items-center justify-between gap-3 text-xs">
              <div className="flex items-center gap-3 flex-1 min-w-[260px]">
                <Activity className={`h-4 w-4 text-indigo-600 ${activeJob.status === 'running' ? 'animate-pulse' : ''}`} />
                <span className="font-semibold text-indigo-950">
                  {activeJob.status === 'running' ? '后台无头压测运行中' : '已安全取消（保留 PARTIAL_COHORT）'}
                </span>
                <div className="flex-1 max-w-xs h-2 rounded-full bg-indigo-200 overflow-hidden">
                  <div
                    className={`h-full transition-all ${activeJob.status === 'cancelled' ? 'bg-amber-500' : 'bg-indigo-600'}`}
                    style={{ width: `${Math.round((activeJob.completedRuns / Math.max(1, activeJob.targetRuns)) * 100)}%` }}
                  />
                </div>
                <span className="font-mono tabular-nums text-indigo-800">
                  {activeJob.completedRuns}/{activeJob.targetRuns} ({activeJob.throughputPerSec}/s)
                </span>
              </div>
              {activeJob.status === 'running' && (
                <button
                  type="button"
                  onClick={cancelCohort}
                  className="inline-flex items-center gap-1 rounded-md bg-rose-600 text-white px-2.5 py-1 font-medium cursor-pointer"
                >
                  <Square className="h-3 w-3" />
                  取消并保留样本
                </button>
              )}
            </div>
          </div>
        )}
      </header>

      {/* Main Editorial Stream + Sticky Right TOC Rail */}
      <div className="mx-auto max-w-7xl px-6 pt-7 grid grid-cols-1 lg:grid-cols-12 gap-8 items-start">
        <article className="lg:col-span-9 space-y-7">
          {/* Executive Plain-Language Summary Card */}
          <section className="rounded-2xl bg-slate-950 text-white p-6 shadow-md space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-xs font-mono uppercase tracking-wider text-amber-300">
                EXECUTIVE VERDICT · {activeGame.version} · 500 局整局队列
              </span>
              {overlayAB && (
                <span className="text-xs font-mono px-2.5 py-0.5 rounded-full bg-indigo-500/25 text-indigo-200 border border-indigo-400/40">
                  已叠加配对基线：v0.4.1 (500/500 同种子)
                </span>
              )}
            </div>
            <h1 className="text-2xl font-bold leading-snug">
              强度显著提升（完结胜率 <span className="text-emerald-400">58.4%</span>
              {overlayAB && <span className="text-emerald-300 text-lg ml-1">+4.2pp</span>}），但{' '}
              <span className="text-rose-400">稳定性门禁未通过</span>（新增 1 类 Boss 崩溃与 1 处 0.114.0 签名失效）
            </h1>
            <p className="text-sm text-slate-300 leading-relaxed">
              <strong>核心洞察：</strong>「寒冰穿刺」的 74% 有效输出已由 Tier-2 霜蚀溯源补全，选牌抓取提升跃升至 +8.4pp；但在 0.114.0 上「古铜机偶」战中新增 7 次空引用崩溃，请优先用下方修复提示包或 Audit Repro 解决稳定性回归。
            </p>
            {overlayAB && (
              <div className="flex flex-wrap gap-2 pt-1 text-xs">
                <span className="inline-flex items-center gap-1.5 rounded-lg bg-rose-500/20 border border-rose-400/40 text-rose-200 px-3 py-1.5 font-semibold">
                  <ShieldAlert className="h-3.5 w-3.5" />
                  Stability Regression · Exit Code 4（阻断发布）
                </span>
                <span className="inline-flex items-center gap-1.5 rounded-lg bg-emerald-500/20 border border-emerald-400/40 text-emerald-200 px-3 py-1.5 font-semibold">
                  <Sparkles className="h-3.5 w-3.5" />
                  Balance Shift · 信息性高亮（默认不阻断 CI）
                </span>
                <label className="inline-flex items-center gap-1.5 rounded-lg bg-white/10 px-3 py-1.5 cursor-pointer text-slate-200">
                  <input type="checkbox" checked={policyDriftSim} onChange={(e) => setPolicyDriftSim(e.target.checked)} />
                  模拟 Policy Drift 提示
                </label>
              </div>
            )}
          </section>

          {/* SECTION 1: CHECKUP */}
          <section id="sec-checkup" className="scroll-mt-20 rounded-2xl border border-slate-200 bg-white p-6 space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div>
                <div className="text-xs font-mono text-indigo-600 font-semibold">01 · COMPATIBILITY CHECKUP</div>
                <h2 className="text-lg font-bold mt-0.5">跨版本兼容体检与依赖归因</h2>
              </div>
              <div className="flex items-center gap-2 text-xs">
                <button
                  type="button"
                  onClick={() => runCheckup(checkupResult.verdict === 'ModIncompatible' ? 'warn' : 'fail')}
                  disabled={checkupRunning}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-slate-300 px-3 py-1.5 font-medium hover:bg-slate-50 cursor-pointer"
                >
                  <Stethoscope className="h-3.5 w-3.5" />
                  {checkupRunning ? '体检中...' : '切换体检场景重跑'}
                </button>
                <button
                  type="button"
                  onClick={copyPrompt}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-slate-900 text-white px-3 py-1.5 font-medium hover:bg-slate-800 cursor-pointer"
                >
                  <ClipboardCopy className="h-3.5 w-3.5" />
                  {copiedPrompt ? '已复制修复提示包' : '复制 AI 修复提示包'}
                </button>
              </div>
            </div>

            {/* Compact Cross-Version Strip + 3-Stage Summary */}
            <div className="grid grid-cols-1 md:grid-cols-3 gap-3 text-xs">
              {checkupResult.stages.map((s) => (
                <div key={s.stage} className="rounded-xl border border-slate-200 bg-slate-50/70 p-3.5">
                  <div className="flex justify-between font-semibold">
                    <span>Stage {s.stage} · {s.name}</span>
                    <span className={s.status === 'fail' ? 'text-rose-600' : s.status === 'warn' ? 'text-amber-600' : 'text-emerald-600'}>
                      {s.status}
                    </span>
                  </div>
                  <p className="text-slate-600 mt-1.5 leading-relaxed">{s.summary}</p>
                </div>
              ))}
            </div>

            <div className="space-y-2">
              {checkupResult.findings.map((f) => (
                <div key={f.id} className="rounded-xl border border-slate-200 p-3.5 text-xs space-y-1.5">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <span
                        className={`px-2 py-0.5 rounded font-mono text-[10px] font-bold ${
                          f.blame === 'target-mod' ? 'bg-rose-100 text-rose-700' : 'bg-amber-100 text-amber-800'
                        }`}
                      >
                        blame: {f.blame}
                      </span>
                      <span className="font-semibold text-slate-900">{f.title}</span>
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
                        className="inline-flex items-center gap-1 rounded-md bg-rose-600 text-white px-2.5 py-1 font-medium cursor-pointer"
                      >
                        <Bug className="h-3 w-3" />
                        Audit 复现 #{f.seed}
                      </button>
                    )}
                  </div>
                  {f.symbolDiff && (
                    <div className="rounded-lg bg-slate-900 text-slate-100 p-2.5 font-mono text-[11px]">
                      <div className="text-rose-300">- {f.symbolDiff.expected}</div>
                      {f.symbolDiff.actualOverloads.map((o) => (
                        <div key={o} className="text-emerald-300">+ {o}</div>
                      ))}
                    </div>
                  )}
                </div>
              ))}
            </div>

            <div className="flex flex-wrap items-center gap-2 pt-1 text-[11px] text-slate-600">
              <span className="font-semibold">跨版本矩阵：</span>
              {checkupResult.crossVersionMatrix.map((m) => (
                <span key={m.gameVersion} className="px-2.5 py-1 rounded-full bg-slate-100 font-mono">
                  {m.gameVersion}: <strong>{m.verdict}</strong>
                </span>
              ))}
              <span className="ml-auto font-mono">
                闭包：{MOD_CLOSURE.length} Mods (含 --dep-override) · ModelDb {checkupResult.discoveredContent.cards} 牌 / {checkupResult.discoveredContent.relics} 遗物
              </span>
            </div>
          </section>

          {/* SECTION 2: OUTCOME & FLOW STOP */}
          <section id="sec-outcome" className="scroll-mt-20 rounded-2xl border border-slate-200 bg-white p-6 space-y-4">
            <div className="text-xs font-mono text-indigo-600 font-semibold">02 · OUTCOME TAXONOMY & FUNNEL</div>
            <h2 className="text-lg font-bold">完结胜率与 4 类 Flow Stop 故障严格剥离</h2>
            {overlayAB &&
              compareReport.alignmentWarnings
                .filter((w) => w.active)
                .map((w) => (
                  <div key={w.code} className="rounded-xl border border-amber-200 bg-amber-50 px-4 py-2.5 text-xs text-amber-900 flex items-center gap-2">
                    <AlertTriangle className="h-4 w-4 shrink-0 text-amber-600" />
                    <span>
                      <strong>{w.code}</strong> — {w.detail}
                    </span>
                  </div>
                ))}
            <div className="grid grid-cols-1 md:grid-cols-3 gap-4 tabular-nums">
              <div className="rounded-xl bg-slate-50 border border-slate-200 p-4">
                <div className="text-xs text-slate-500">完结胜率 (不含故障)</div>
                <div className="mt-1 flex items-baseline gap-2">
                  <span className="text-2xl font-bold text-emerald-600">{selectedCohort.completedWinRate.toFixed(1)}%</span>
                  {overlayAB && (
                    <span className="text-xs font-bold px-1.5 py-0.5 rounded bg-emerald-100 text-emerald-700">
                      +{compareReport.balanceShift.deltaCompletedWinRatePp}pp (p=0.006)
                    </span>
                  )}
                </div>
                <div className="text-[11px] text-slate-500 mt-1">
                  95% Wilson CI [{selectedCohort.completedWinRateCi95[0]}%, {selectedCohort.completedWinRateCi95[1]}%]
                </div>
              </div>
              <div className="rounded-xl bg-rose-50/60 border border-rose-200 p-4">
                <div className="text-xs text-rose-700">Flow Stop 故障率</div>
                <div className="mt-1 flex items-baseline gap-2">
                  <span className="text-2xl font-bold text-rose-600">{selectedCohort.flowStopRate}%</span>
                  {overlayAB && (
                    <span className="text-xs font-bold px-1.5 py-0.5 rounded bg-rose-200 text-rose-800">
                      +{compareReport.stabilityRegression.deltaFlowStopPp}pp (触发回归)
                    </span>
                  )}
                </div>
                <div className="text-[11px] text-rose-700/80 mt-1">
                  Crash {selectedCohort.flowStopCrash} · Softlock {selectedCohort.flowStopSoftlock} · Budget {selectedCohort.flowStopBudget} · Unsup {selectedCohort.flowStopUnsupported}
                </div>
              </div>
              <div className="rounded-xl bg-slate-50 border border-slate-200 p-4">
                <div className="text-xs text-slate-500">毛通关率 / 策略指纹</div>
                <div className="text-2xl font-bold mt-1">{selectedCohort.grossVictoryRate}%</div>
                <div className="text-[11px] font-mono text-slate-500 mt-1">
                  {selectedCohort.policyPreset} / {selectedCohort.draftMode} · {selectedCohort.policyHintId}
                </div>
              </div>
            </div>
            <OutcomeFunnelChart cohort={selectedCohort} height={220} />
          </section>

          {/* SECTION 3: ANOMALIES & PAIRED SEED FLIPS */}
          <section id="sec-anomalies" className="scroll-mt-20 rounded-2xl border border-slate-200 bg-white p-6 space-y-4">
            <div className="text-xs font-mono text-indigo-600 font-semibold">03 · TRIAGE & AUDIT REPRO HANDOFF</div>
            <h2 className="text-lg font-bold">
              {overlayAB ? '配对种子翻转榜 (Seed Flips) 与异常签名' : '去重异常签名 (Anomaly Signatures)'}
            </h2>
            <div className="grid grid-cols-1 md:grid-cols-2 gap-3 text-xs">
              {(overlayAB ? compareReport.seedFlips.slice(0, 4) : []).map((sf) => (
                <div key={sf.seed} className="rounded-xl border border-slate-200 p-3.5 flex items-center justify-between gap-2">
                  <div>
                    <div className="flex items-center gap-2">
                      <span className="font-mono font-bold">#{sf.seed}</span>
                      <span
                        className={`px-1.5 py-0.5 rounded text-[10px] font-semibold ${
                          sf.priority.includes('Crash') ? 'bg-rose-100 text-rose-700' : 'bg-amber-100 text-amber-800'
                        }`}
                      >
                        {sf.priority}
                      </span>
                    </div>
                    <div className="text-slate-500 mt-1">
                      {sf.actFloor} · {sf.encounterName}
                    </div>
                  </div>
                  <button
                    type="button"
                    onClick={() =>
                      openRepro({
                        seed: sf.seed,
                        encounterName: sf.encounterName,
                        sourceContext: `Canvas Seed Flip · ${sf.priority}`,
                      })
                    }
                    className="shrink-0 inline-flex items-center gap-1 rounded-lg bg-indigo-600 text-white px-2.5 py-1.5 font-medium hover:bg-indigo-700 cursor-pointer"
                  >
                    <Bug className="h-3.5 w-3.5" />
                    复现
                  </button>
                </div>
              ))}
              {!overlayAB &&
                selectedCohort.anomalies.map((a) => (
                  <div key={a.key} className="rounded-xl border border-rose-200 bg-rose-50/40 p-3.5 flex items-center justify-between gap-2">
                    <div>
                      <div className="font-semibold text-rose-800">
                        {a.classification} · {a.exceptionType} (×{a.count})
                      </div>
                      <div className="text-slate-600 mt-1">{a.encounterName}</div>
                    </div>
                    <button
                      type="button"
                      onClick={() =>
                        openRepro({
                          seed: a.seeds[0],
                          encounterName: a.encounterName,
                          sourceContext: `Anomaly · ${a.classification}`,
                        })
                      }
                      className="shrink-0 rounded-lg bg-rose-600 text-white px-2.5 py-1.5 font-mono cursor-pointer"
                    >
                      #{a.seeds[0]}
                    </button>
                  </div>
                ))}
            </div>
          </section>

          {/* SECTION 4: DRAFT & PICK LIFT (with In-Place A/B Diff Table when overlayAB=true) */}
          <section id="sec-draft" className="scroll-mt-20 rounded-2xl border border-slate-200 bg-white p-6 space-y-4">
            <div className="text-xs font-mono text-indigo-600 font-semibold">04 · DRAFT FUNNEL & PICK LIFT</div>
            <h2 className="text-lg font-bold">AI 选牌漏斗、商店购买率与抓取胜率提升</h2>
            <div className="rounded-xl bg-indigo-50/70 border border-indigo-100 px-4 py-2.5 text-xs text-indigo-950">
              <strong>简报解读：</strong>「碎冰新星 (+11.8pp)」「冰川庇护 (+10.3pp)」「寒冰穿刺 (+8.4pp)」领跑正面 Pick Lift；「霜雾壁垒 (-4.9pp)」被抓时胜率低于跳过，提示数值偏弱或卡手。
            </div>
            <DraftLiftChart cards={selectedCohort.cards} height={270} />
            {overlayAB ? (
              <div className="space-y-2">
                <div className="text-xs font-semibold text-indigo-700">
                  已开启原地 A/B 对比视图（BH FDR q &lt; 0.10 + n &lt; 20 防噪抑制）
                </div>
                <CardCompareTable rows={compareReport.cardDiffs} />
              </div>
            ) : (
              <CardTelemetryTable cards={selectedCohort.cards} />
            )}
          </section>

          {/* SECTION 5: TWO-TIER DAMAGE & CONTINUOUS PROPORTIONAL BLOCK */}
          <section id="sec-combat" className="scroll-mt-20 rounded-2xl border border-slate-200 bg-white p-6 space-y-5">
            <div className="text-xs font-mono text-indigo-600 font-semibold">05 · COMBAT DAMAGE & EFFECTIVE BLOCK</div>
            <h2 className="text-lg font-bold">攻击牌两层伤害归因 & 防御牌连续比例池有效格挡</h2>
            <div className="grid grid-cols-1 xl:grid-cols-2 gap-6">
              <div>
                <h3 className="text-xs font-bold text-slate-700 mb-2">
                  两层伤害（Tier-1 原生直伤 + Tier-2 霜蚀/宝珠/傀儡溯源）
                </h3>
                <DamageTierChart cards={selectedCohort.cards} height={260} />
              </div>
              <div>
                <h3 className="text-xs font-bold text-slate-700 mb-2">
                  连续比例池有效格挡（原始 = 吸收 + 衰减 + 剥离 + 战终未用）
                </h3>
                <EffectiveBlockPoolChart cards={selectedCohort.cards} height={260} />
              </div>
            </div>
            {overlayAB && (
              <div className="pt-2">
                <div className="text-xs font-semibold text-slate-600 mb-2">当前版本完整单卡表（展开升级分桶 +0/+1/+2+）</div>
                <CardTelemetryTable cards={selectedCohort.cards} compact />
              </div>
            )}
          </section>

          {/* SECTION 6: ENCOUNTER THREAT MATRIX */}
          <section id="sec-encounters" className="scroll-mt-20 rounded-2xl border border-slate-200 bg-white p-6 space-y-4">
            <div className="text-xs font-mono text-indigo-600 font-semibold">06 · ENCOUNTER THREAT MATRIX</div>
            <h2 className="text-lg font-bold">各怪物遭遇未格挡承伤 (P50 / P90) 与胜率</h2>
            <EncounterThreatChart encounters={selectedCohort.encounters} height={270} />
          </section>
        </article>

        {/* Sticky Right TOC & Health Pulse Rail */}
        <aside className="hidden lg:block lg:col-span-3 sticky top-20 space-y-4">
          <div className="rounded-2xl border border-slate-200 bg-white p-4 space-y-2.5 text-xs">
            <div className="font-mono text-[11px] font-semibold uppercase tracking-wider text-slate-400">
              简报目录 & 健康脉冲
            </div>
            <nav className="space-y-1">
              {toc.map((item) => (
                <a
                  key={item.id}
                  href={`#${item.id}`}
                  className="flex items-center justify-between rounded-lg px-2.5 py-2 hover:bg-slate-50 text-slate-700 font-medium"
                >
                  <span>{item.label}</span>
                  <span
                    className={`h-2 w-2 rounded-full ${
                      item.status === 'err' ? 'bg-rose-500' : 'bg-emerald-500'
                    }`}
                  />
                </a>
              ))}
            </nav>
          </div>

          <div className="rounded-2xl border border-slate-200 bg-white p-4 text-xs space-y-2">
            <div className="font-semibold text-slate-800 flex items-center gap-1.5">
              <CheckCircle2 className="h-4 w-4 text-emerald-600" />
              环境与透明 CLI
            </div>
            <div className="text-slate-500 leading-relaxed">
              配置入口已收拢到右上角「发起体检 / 队列压测」浮动发射台，阅读报告时零干扰。
            </div>
            <div className="rounded-lg bg-slate-950 text-emerald-300 p-2.5 font-mono text-[10px] break-all">
              <Terminal className="h-3 w-3 inline mr-1" />
              {equivalentCli}
            </div>
          </div>
        </aside>
      </div>

      {/* Floating Launch Modal (Checkup + Cohort Launcher) */}
      {launcherOpen && (
        <div className="fixed inset-0 z-40 flex items-center justify-center bg-black/50 backdrop-blur-[1px] p-4">
          <div className="w-full max-w-xl rounded-2xl bg-white border border-slate-200 shadow-2xl p-6 space-y-4">
            <div className="flex items-center justify-between">
              <div>
                <div className="text-xs font-mono text-indigo-600">FLOATING LAUNCHER</div>
                <h3 className="text-lg font-bold">发起体检或大样本无头压测</h3>
              </div>
              <button
                type="button"
                onClick={() => setLauncherOpen(false)}
                className="p-1.5 rounded-lg hover:bg-slate-100 cursor-pointer"
              >
                <X className="h-5 w-5" />
              </button>
            </div>

            <div className="grid grid-cols-2 gap-3 text-xs">
              <div className="rounded-xl border border-slate-200 p-3.5 space-y-2">
                <div className="font-bold">一键兼容体检</div>
                <select
                  value={checkupDepth}
                  onChange={(e) => setCheckupDepth(e.target.value as typeof checkupDepth)}
                  className="w-full rounded border border-slate-300 px-2 py-1.5"
                >
                  <option value="static">仅静态扫描 (static)</option>
                  <option value="quick">Act 1 快速冒烟 (quick)</option>
                  <option value="full">完整一局 (full)</option>
                </select>
                <button
                  type="button"
                  onClick={() => {
                    runCheckup('fail');
                    setLauncherOpen(false);
                  }}
                  className="w-full rounded-lg bg-slate-900 text-white py-2 font-semibold hover:bg-slate-800 cursor-pointer"
                >
                  执行 3 阶段体检
                </button>
              </div>

              <div className="rounded-xl border border-indigo-200 bg-indigo-50/40 p-3.5 space-y-2">
                <div className="font-bold text-indigo-950">批量无头队列 (Stats)</div>
                <div className="flex gap-1.5">
                  <select
                    value={launchConfig.cohortKind}
                    onChange={(e) => setLaunchConfig((c) => ({ ...c, cohortKind: e.target.value as typeof c.cohortKind }))}
                    className="flex-1 rounded border border-slate-300 px-1.5 py-1.5 bg-white"
                  >
                    <option value="full-run">Full-run</option>
                    <option value="encounter">Encounter</option>
                  </select>
                  <select
                    value={launchConfig.sampleCount}
                    onChange={(e) => setLaunchConfig((c) => ({ ...c, sampleCount: Number(e.target.value) }))}
                    className="w-20 rounded border border-slate-300 px-1.5 py-1.5 bg-white font-mono"
                  >
                    <option value={100}>100</option>
                    <option value={500}>500</option>
                    <option value={2000}>2000</option>
                  </select>
                </div>
                <button
                  type="button"
                  onClick={() => {
                    startCohort();
                    setLauncherOpen(false);
                  }}
                  className="w-full inline-flex items-center justify-center gap-1.5 rounded-lg bg-indigo-600 text-white py-2 font-semibold hover:bg-indigo-700 cursor-pointer"
                >
                  <Play className="h-3.5 w-3.5" />
                  立即在顶部横幅运行
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      <AuditReproDrawer sim={sim} />
    </div>
  );
}
