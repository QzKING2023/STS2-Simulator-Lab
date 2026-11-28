// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Unified Audit Repro Mode handoff drawer (ADR-0019): Repro Verdict, Local Fix Prompt Bundle, Sanitized Diagnostic Bundle preview.

import { useState } from 'react';
import { Check, Copy, FileDown, RefreshCw, ShieldCheck, Terminal, X } from 'lucide-react';
import type { WorkbenchSim } from '../useWorkbenchSim';

export function AuditReproDrawer({ sim, dark = false }: { sim: WorkbenchSim; dark?: boolean }) {
  const { repro, setRepro, toggleReproVerdictSim } = sim;
  const [tab, setTab] = useState<'timeline' | 'fix-prompt' | 'sanitized'>('timeline');
  const [copied, setCopied] = useState(false);

  if (!repro.open) return null;

  const copyText = (text: string) => {
    navigator.clipboard?.writeText(text).catch(() => {});
    setCopied(true);
    window.setTimeout(() => setCopied(false), 1500);
  };

  return (
    <div className="fixed inset-0 z-40 flex justify-end bg-black/45 backdrop-blur-[1px]">
      <div
        className={`h-full w-full max-w-2xl overflow-y-auto shadow-2xl border-l flex flex-col ${
          dark
            ? 'bg-slate-950 text-slate-100 border-slate-800'
            : 'bg-white text-slate-900 border-slate-200'
        }`}
      >
        <div
          className={`sticky top-0 z-10 flex items-start justify-between gap-3 px-5 py-4 border-b ${
            dark ? 'bg-slate-950/95 border-slate-800' : 'bg-white/95 border-slate-200'
          }`}
        >
          <div>
            <div className="flex items-center gap-2 text-xs font-mono opacity-65">
              <span>AUDIT REPRO MODE (独立新进程)</span>
              <span>·</span>
              <span>{repro.sourceContext}</span>
            </div>
            <h3 className="text-lg font-semibold mt-0.5 flex items-center gap-2">
              <span>Seed #{repro.seed}</span>
              <span className="text-sm font-normal opacity-75">· {repro.encounterName}</span>
            </h3>
          </div>
          <button
            type="button"
            onClick={() => setRepro((p) => ({ ...p, open: false }))}
            className={`p-1.5 rounded-md ${dark ? 'hover:bg-slate-800' : 'hover:bg-slate-100'}`}
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        <div className="p-5 space-y-4 flex-1">
          {repro.modChangedSinceCohort && (
            <div
              className={`rounded-lg border px-3.5 py-2.5 text-xs flex items-start justify-between gap-3 ${
                dark
                  ? 'bg-amber-500/10 border-amber-500/30 text-amber-200'
                  : 'bg-amber-50 border-amber-200 text-amber-900'
              }`}
            >
              <div>
                <div className="font-semibold">MOD_BUILD_CHANGED_SINCE_COHORT（宽松放行，按当前新构建复现）</div>
                <div className="opacity-85 mt-0.5">
                  检测到磁盘上 FrostbladeMod.dll 自源队列后已重新编译。按防御边界策略不锁死哈希，直接验证你的修复是否生效。
                </div>
              </div>
              <button
                type="button"
                onClick={toggleReproVerdictSim}
                className="shrink-0 px-2.5 py-1 rounded bg-amber-600 text-white font-medium hover:bg-amber-500"
              >
                模拟重跑判定
              </button>
            </div>
          )}

          <div
            className={`rounded-xl border p-4 flex flex-wrap items-center justify-between gap-3 ${
              repro.verdict === 'ResolvedAfterModChange'
                ? dark
                  ? 'bg-emerald-500/10 border-emerald-500/40'
                  : 'bg-emerald-50 border-emerald-200'
                : dark
                  ? 'bg-rose-500/10 border-rose-500/40'
                  : 'bg-rose-50 border-rose-200'
            }`}
          >
            <div>
              <div className="text-xs opacity-70">Repro Verdict（复现判定）</div>
              <div className="text-base font-bold mt-0.5 flex items-center gap-2">
                {repro.running ? (
                  <>
                    <RefreshCw className="h-4 w-4 animate-spin" />
                    <span>独立 NativeRun 进程复现中...</span>
                  </>
                ) : repro.verdict === 'ResolvedAfterModChange' ? (
                  <span className="text-emerald-500">ResolvedAfterModChange · 修改后已消除故障</span>
                ) : (
                  <span className="text-rose-500">Reproduced · 100% 稳定复现原异常签名</span>
                )}
              </div>
            </div>
            <label className="inline-flex items-center gap-2 text-xs cursor-pointer">
              <input
                type="checkbox"
                checked={repro.repeatCheck}
                onChange={(e) =>
                  setRepro((p) => ({
                    ...p,
                    repeatCheck: e.target.checked,
                    cliCommand: `sts2-workbench-cli repro --from-job ${p.sourceJobId} --seed ${p.seed}${e.target.checked ? ' --repeat 2' : ''}`,
                  }))
                }
              />
              <span>开启 --repeat 2 确定性校验</span>
            </label>
          </div>

          <div
            className={`rounded-lg border px-3 py-2 font-mono text-xs flex items-center justify-between gap-2 ${
              dark ? 'bg-slate-900 border-slate-800 text-sky-300' : 'bg-slate-50 border-slate-200 text-slate-800'
            }`}
          >
            <div className="flex items-center gap-2 overflow-x-auto">
              <Terminal className="h-3.5 w-3.5 shrink-0 opacity-60" />
              <span className="whitespace-nowrap">{repro.cliCommand}</span>
            </div>
            <button
              type="button"
              onClick={() => copyText(repro.cliCommand)}
              className="shrink-0 text-[11px] px-2 py-1 rounded border border-current/20 hover:opacity-80"
            >
              复制命令
            </button>
          </div>

          <div className={`flex border-b text-xs font-medium ${dark ? 'border-slate-800' : 'border-slate-200'}`}>
            {[
              { id: 'timeline', label: '可见观测与命中规则 (最后 20 步)' },
              { id: 'fix-prompt', label: '本地 AI 修复提示包 (未脱敏)' },
              { id: 'sanitized', label: '外部脱敏诊断包 (v1)' },
            ].map((t) => (
              <button
                key={t.id}
                type="button"
                onClick={() => setTab(t.id as typeof tab)}
                className={`px-3.5 py-2 border-b-2 transition ${
                  tab === t.id
                    ? dark
                      ? 'border-sky-400 text-sky-300'
                      : 'border-blue-600 text-blue-600'
                    : 'border-transparent opacity-65 hover:opacity-100'
                }`}
              >
                {t.label}
              </button>
            ))}
          </div>

          {tab === 'timeline' && (
            <div className="space-y-2.5">
              <div
                className={`rounded-lg p-3 text-xs font-mono border ${
                  dark ? 'bg-rose-950/30 border-rose-800/60 text-rose-200' : 'bg-rose-50 border-rose-200 text-rose-900'
                }`}
              >
                {repro.exceptionSummary}
              </div>
              {repro.visibleTimeline.map((item) => (
                <div
                  key={item.step}
                  className={`rounded-lg border p-3 text-xs space-y-1 ${
                    dark ? 'bg-slate-900/60 border-slate-800' : 'bg-slate-50/70 border-slate-200'
                  }`}
                >
                  <div className="flex items-center justify-between font-mono opacity-70">
                    <span>
                      Step #{item.step} · Turn {item.turn} · {item.phase}
                    </span>
                    <span className="font-semibold text-sky-500">{item.action}</span>
                  </div>
                  <div>{item.observation}</div>
                  {item.matchedHintRule && (
                    <div className="text-[11px] font-mono text-amber-500">
                      命中 Policy Hint: {item.matchedHintRule}
                    </div>
                  )}
                </div>
              ))}
            </div>
          )}

          {tab === 'fix-prompt' && (
            <div className="space-y-2.5">
              <div className="flex items-center justify-between text-xs">
                <span className="opacity-70">含完整本地堆栈与源码行号，可直接贴给 Codex / Claude / Cursor</span>
                <button
                  type="button"
                  onClick={() => copyText(repro.localFixPrompt)}
                  className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-md bg-blue-600 text-white font-medium hover:bg-blue-500"
                >
                  {copied ? <Check className="h-3.5 w-3.5" /> : <Copy className="h-3.5 w-3.5" />}
                  {copied ? '已复制提示包' : '一键复制修复提示包'}
                </button>
              </div>
              <pre
                className={`rounded-lg border p-3.5 text-xs whitespace-pre-wrap leading-relaxed ${
                  dark ? 'bg-slate-900 border-slate-800 text-slate-200' : 'bg-slate-50 border-slate-200 text-slate-800'
                }`}
              >
                {repro.localFixPrompt}
              </pre>
            </div>
          )}

          {tab === 'sanitized' && (
            <div className="space-y-3 text-xs">
              <div
                className={`rounded-lg border p-3 flex items-start gap-2.5 ${
                  dark
                    ? 'bg-emerald-500/10 border-emerald-500/30 text-emerald-200'
                    : 'bg-emerald-50 border-emerald-200 text-emerald-900'
                }`}
              >
                <ShieldCheck className="h-4 w-4 shrink-0 mt-0.5" />
                <div>
                  <div className="font-semibold">
                    workbench-diagnostic-bundle/v1 · 仅手动导出，零后台联网上传
                  </div>
                  <div className="opacity-85 mt-0.5">
                    经 CommunityDiagnosticBundleSafety 白名单投影：自动替换本机绝对路径并剔除存档、Mod 二进制与源码片段。
                  </div>
                </div>
              </div>
              <div className="grid grid-cols-2 gap-2.5">
                <div className={`rounded-lg border p-3 ${dark ? 'border-slate-800 bg-slate-900' : 'border-slate-200 bg-slate-50'}`}>
                  <div className="font-semibold mb-1.5">已脱敏路径占位符</div>
                  <ul className="space-y-1 font-mono text-[11px] opacity-80">
                    {repro.sanitizedBundlePreview.scrubbedPaths.map((s) => (
                      <li key={s}>{s}</li>
                    ))}
                  </ul>
                </div>
                <div className={`rounded-lg border p-3 ${dark ? 'border-slate-800 bg-slate-900' : 'border-slate-200 bg-slate-50'}`}>
                  <div className="font-semibold mb-1.5">ExcludedContent 剔除审计</div>
                  <ul className="space-y-1 font-mono text-[11px] opacity-80">
                    {Object.entries(repro.sanitizedBundlePreview.excludedContent).map(([k, v]) => (
                      <li key={k} className="flex justify-between">
                        <span>{k}</span>
                        <span>{v} 项已剔除</span>
                      </li>
                    ))}
                  </ul>
                </div>
              </div>
              <button
                type="button"
                onClick={() => copyText(JSON.stringify(repro.sanitizedBundlePreview, null, 2))}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-md bg-emerald-600 text-white font-medium hover:bg-emerald-500"
              >
                <FileDown className="h-4 w-4" />
                导出脱敏诊断包 (.zip 预览复制 JSON)
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
