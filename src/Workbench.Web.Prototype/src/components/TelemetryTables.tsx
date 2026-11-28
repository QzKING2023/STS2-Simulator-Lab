// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// TanStack Table v8 card telemetry & FDR-protected A/B comparison tables.

import { Fragment, useMemo, useState } from 'react';
import {
  createColumnHelper,
  flexRender,
  getCoreRowModel,
  getSortedRowModel,
  useReactTable,
  type SortingState,
} from '@tanstack/react-table';
import { ArrowUpDown, ChevronDown, ChevronRight } from 'lucide-react';
import type { CardDiffRow, CardTelemetryRow } from '../types';

const cardCol = createColumnHelper<CardTelemetryRow>();

export function CardTelemetryTable({
  cards,
  dark = false,
  compact = false,
  onSelectCard,
  selectedCardId,
}: {
  cards: CardTelemetryRow[];
  dark?: boolean;
  compact?: boolean;
  onSelectCard?: (card: CardTelemetryRow) => void;
  selectedCardId?: string;
}) {
  const [sorting, setSorting] = useState<SortingState>([{ id: 'pickLift', desc: true }]);
  const [originFilter, setOriginFilter] = useState<'all' | 'deck' | 'generated_in_combat'>('all');
  const [typeFilter, setTypeFilter] = useState<'all' | 'Attack' | 'Skill' | 'Power'>('all');
  const [expanded, setExpanded] = useState<Record<string, boolean>>({});

  const filtered = useMemo(
    () =>
      cards.filter((c) => {
        if (originFilter !== 'all' && c.origin !== originFilter) return false;
        if (typeFilter !== 'all' && c.type !== typeFilter) return false;
        return true;
      }),
    [cards, originFilter, typeFilter],
  );

  const columns = useMemo(
    () => [
      cardCol.accessor('name', {
        header: '卡牌 (cardId)',
        cell: (info) => {
          const row = info.row.original;
          const isOpen = !!expanded[row.cardId];
          return (
            <div className="flex items-center gap-1.5">
              <button
                type="button"
                onClick={(e) => {
                  e.stopPropagation();
                  setExpanded((prev) => ({ ...prev, [row.cardId]: !prev[row.cardId] }));
                }}
                className="opacity-70 hover:opacity-100"
                title="展开升级分桶 (+0 / +1 / +2+)"
              >
                {isOpen ? <ChevronDown className="h-3.5 w-3.5" /> : <ChevronRight className="h-3.5 w-3.5" />}
              </button>
              <div>
                <div className="font-medium leading-tight flex items-center gap-1.5">
                  <span>{row.name}</span>
                  <span
                    className={`text-[10px] px-1.5 py-0.5 rounded ${
                      row.origin === 'generated_in_combat'
                        ? dark
                          ? 'bg-purple-500/20 text-purple-300'
                          : 'bg-purple-100 text-purple-700'
                        : dark
                          ? 'bg-slate-800 text-slate-400'
                          : 'bg-slate-100 text-slate-600'
                    }`}
                  >
                    {row.origin === 'generated_in_combat' ? '战中衍生' : `${row.cost}费`}
                  </span>
                </div>
                <div className="text-[10px] font-mono opacity-55">{row.cardId}</div>
              </div>
            </div>
          );
        },
      }),
      cardCol.accessor('pickRate', {
        header: '奖励抓取率',
        cell: (info) => {
          const r = info.row.original;
          if (r.origin === 'generated_in_combat') return <span className="opacity-45">— (非选牌)</span>;
          return (
            <div className="tabular-nums">
              <div className="font-medium">{r.pickRate.toFixed(1)}%</div>
              <div className="text-[10px] opacity-60">
                {r.rewardPicked}/{r.rewardOffered}
              </div>
            </div>
          );
        },
      }),
      cardCol.accessor('pickLift', {
        header: 'Pick Lift',
        cell: (info) => {
          const r = info.row.original;
          if (r.origin === 'generated_in_combat') return <span className="opacity-45">—</span>;
          if (r.rewardOffered < 20) {
            return <span className="text-xs opacity-60 tabular-nums">n={r.rewardOffered} 样本不足</span>;
          }
          const pos = r.pickLift >= 0;
          return (
            <span
              className={`tabular-nums font-semibold ${
                pos ? 'text-emerald-500' : 'text-rose-500'
              }`}
            >
              {pos ? '+' : ''}
              {r.pickLift.toFixed(1)}pp
            </span>
          );
        },
      }),
      cardCol.accessor('directCardDamagePerPlay', {
        header: 'Tier-1 直伤 / 次',
        cell: (info) => (
          <span className="tabular-nums">
            {info.getValue() > 0 ? info.getValue().toFixed(1) : '—'}
          </span>
        ),
      }),
      cardCol.accessor('derivedIndirectDamagePerPlay', {
        header: 'Tier-2 派生伤 / 次',
        cell: (info) => {
          const r = info.row.original;
          if (r.derivedIndirectDamagePerPlay <= 0) return <span className="opacity-45">—</span>;
          return (
            <div className="tabular-nums">
              <div className="font-medium text-amber-500">{r.derivedIndirectDamagePerPlay.toFixed(1)}</div>
              <div className="text-[10px] opacity-60">{r.derivedSourceLabel}</div>
            </div>
          );
        },
      }),
      cardCol.accessor('damagePerEnergy', {
        header: '伤 / 费',
        cell: (info) => (
          <span className="tabular-nums">
            {info.getValue() === null ? '— (0费)' : info.getValue()! > 0 ? info.getValue()!.toFixed(1) : '—'}
          </span>
        ),
      }),
      cardCol.accessor('effectiveBlockRate', {
        header: '有效格挡吸收',
        cell: (info) => {
          const r = info.row.original;
          if (r.rawBlockPerPlay <= 0) return <span className="opacity-45">—</span>;
          return (
            <div className="tabular-nums">
              <div className="font-medium text-sky-500">
                {r.effectiveBlockPerPlay.toFixed(1)} / {r.rawBlockPerPlay.toFixed(1)}
              </div>
              <div className="text-[10px] opacity-65">吸收率 {r.effectiveBlockRate.toFixed(1)}%</div>
            </div>
          );
        },
      }),
    ],
    [dark, expanded],
  );

  const table = useReactTable({
    data: filtered,
    columns,
    state: { sorting },
    onSortingChange: setSorting,
    getCoreRowModel: getCoreRowModel(),
    getSortedRowModel: getSortedRowModel(),
  });

  const borderCls = dark ? 'border-slate-800' : 'border-slate-200';
  const headBg = dark ? 'bg-slate-900/90 text-slate-400' : 'bg-slate-50 text-slate-500';
  const cellPad = compact ? 'px-2.5 py-1.5 text-xs' : 'px-3.5 py-2.5 text-sm';

  return (
    <div className="space-y-2.5">
      <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
        <div className="flex items-center gap-1.5">
          {(['all', 'deck', 'generated_in_combat'] as const).map((o) => (
            <button
              key={o}
              type="button"
              onClick={() => setOriginFilter(o)}
              className={`px-2.5 py-1 rounded-md border transition ${
                originFilter === o
                  ? dark
                    ? 'bg-sky-500/20 border-sky-400/50 text-sky-200'
                    : 'bg-blue-600 border-blue-600 text-white'
                  : dark
                    ? 'border-slate-700 text-slate-300 hover:bg-slate-800'
                    : 'border-slate-200 text-slate-600 hover:bg-slate-100'
              }`}
            >
              {o === 'all' ? '全部来源' : o === 'deck' ? '构筑卡牌 (deck)' : '战中衍生 (generated)'}
            </button>
          ))}
        </div>
        <div className="flex items-center gap-1.5">
          {(['all', 'Attack', 'Skill', 'Power'] as const).map((t) => (
            <button
              key={t}
              type="button"
              onClick={() => setTypeFilter(t)}
              className={`px-2 py-1 rounded border transition ${
                typeFilter === t
                  ? dark
                    ? 'bg-slate-700 border-slate-500 text-white'
                    : 'bg-slate-800 border-slate-800 text-white'
                  : dark
                    ? 'border-slate-800 text-slate-400 hover:bg-slate-800'
                    : 'border-slate-200 text-slate-600 hover:bg-slate-50'
              }`}
            >
              {t === 'all' ? '全类型' : t === 'Attack' ? '攻击' : t === 'Skill' ? '技能' : '能力'}
            </button>
          ))}
        </div>
      </div>

      <div className={`overflow-x-auto rounded-lg border ${borderCls}`}>
        <table className="w-full border-collapse text-left">
          <thead className={`${headBg} text-[11px] uppercase tracking-wide`}>
            {table.getHeaderGroups().map((hg) => (
              <tr key={hg.id} className={`border-b ${borderCls}`}>
                {hg.headers.map((header) => (
                  <th key={header.id} className={cellPad}>
                    <button
                      type="button"
                      onClick={header.column.getToggleSortingHandler()}
                      className="inline-flex items-center gap-1 font-medium hover:opacity-100 opacity-85"
                    >
                      {flexRender(header.column.columnDef.header, header.getContext())}
                      <ArrowUpDown className="h-3 w-3 opacity-60" />
                    </button>
                  </th>
                ))}
              </tr>
            ))}
          </thead>
          <tbody>
            {table.getRowModel().rows.map((row) => {
              const card = row.original;
              const isSelected = selectedCardId === card.cardId;
              return (
                <Fragment key={row.id}>
                  <tr
                    onClick={() => onSelectCard?.(card)}
                    className={`border-b ${borderCls} transition ${
                      onSelectCard ? 'cursor-pointer' : ''
                    } ${
                      isSelected
                        ? dark
                          ? 'bg-sky-500/15'
                          : 'bg-blue-50'
                        : dark
                          ? 'hover:bg-slate-800/50'
                          : 'hover:bg-slate-50/80'
                    }`}
                  >
                    {row.getVisibleCells().map((cell) => (
                      <td key={cell.id} className={cellPad}>
                        {flexRender(cell.column.columnDef.cell, cell.getContext())}
                      </td>
                    ))}
                  </tr>
                  {expanded[card.cardId] && (
                    <tr className={`border-b ${borderCls} ${dark ? 'bg-slate-900/70' : 'bg-slate-50/70'}`}>
                      <td colSpan={columns.length} className="px-6 py-2 text-xs">
                        <div className="font-medium opacity-75 mb-1">
                          升级分桶拆解 (upgradeBucket: 0 / 1 / 2+) · 商店买得起购买率：
                          {card.shopBuyRate !== null ? `${card.shopBuyRate}% (${card.shopBought}/${card.shopAffordableSeen})` : '—'}
                        </div>
                        <div className="flex flex-wrap gap-3">
                          {card.upgradeBuckets.map((b) => (
                            <div
                              key={b.bucket}
                              className={`px-2.5 py-1.5 rounded border tabular-nums ${
                                dark ? 'border-slate-700 bg-slate-950/60' : 'border-slate-200 bg-white'
                              }`}
                            >
                              <span className="font-mono font-semibold mr-2">+{b.bucket}</span>
                              <span className="opacity-70 mr-2">打出 {b.timesPlayed}</span>
                              {b.effectiveDamagePerPlay > 0 && (
                                <span className="text-amber-500 mr-2">有效伤 {b.effectiveDamagePerPlay}</span>
                              )}
                              {b.rawBlockPerPlay > 0 && (
                                <span className="text-sky-500">
                                  格挡 {b.rawBlockPerPlay} ({b.effectiveBlockRate}% 吸收)
                                </span>
                              )}
                            </div>
                          ))}
                        </div>
                      </td>
                    </tr>
                  )}
                </Fragment>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>
  );
}

const diffCol = createColumnHelper<CardDiffRow>();

export function CardCompareTable({
  rows,
  dark = false,
  compact = false,
}: {
  rows: CardDiffRow[];
  dark?: boolean;
  compact?: boolean;
}) {
  const [sorting, setSorting] = useState<SortingState>([{ id: 'fdrQ', desc: false }]);

  const columns = useMemo(
    () => [
      diffCol.accessor('name', {
        header: '卡牌',
        cell: (info) => (
          <div>
            <div className="font-medium">{info.getValue()}</div>
            <div className="text-[10px] font-mono opacity-55">
              nA={info.row.original.samplesA} / nB={info.row.original.samplesB}
            </div>
          </div>
        ),
      }),
      diffCol.accessor('deltaPickRatePp', {
        header: 'Δ 抓取率',
        cell: (info) => {
          const r = info.row.original;
          const muted = r.verdict === 'insufficient_sample' || r.verdict === 'within_noise';
          return (
            <div className="tabular-nums">
              <div
                className={
                  muted
                    ? 'opacity-50'
                    : r.deltaPickRatePp >= 0
                      ? 'text-emerald-500 font-semibold'
                      : 'text-rose-500 font-semibold'
                }
              >
                {r.deltaPickRatePp > 0 ? '+' : ''}
                {r.deltaPickRatePp.toFixed(1)}pp
              </div>
              <div className="text-[10px] opacity-55">
                {r.pickRateA}% → {r.pickRateB}%
              </div>
            </div>
          );
        },
      }),
      diffCol.accessor('deltaPickLiftPp', {
        header: 'Δ Pick Lift',
        cell: (info) => {
          const r = info.row.original;
          const muted = r.verdict === 'insufficient_sample' || r.verdict === 'within_noise';
          return (
            <span
              className={`tabular-nums ${
                muted
                  ? 'opacity-50'
                  : r.deltaPickLiftPp >= 0
                    ? 'text-emerald-500 font-semibold'
                    : 'text-rose-500 font-semibold'
              }`}
            >
              {r.deltaPickLiftPp > 0 ? '+' : ''}
              {r.deltaPickLiftPp.toFixed(1)}pp
            </span>
          );
        },
      }),
      diffCol.accessor('deltaEffDmgPct', {
        header: 'Δ 有效伤害',
        cell: (info) => {
          const r = info.row.original;
          if (r.effDmgA === 0 && r.effDmgB === 0) return <span className="opacity-40">—</span>;
          const muted = r.verdict === 'insufficient_sample' || r.verdict === 'within_noise';
          return (
            <div className="tabular-nums">
              <span className={muted ? 'opacity-50' : r.deltaEffDmgPct >= 0 ? 'text-emerald-500 font-semibold' : 'text-rose-500 font-semibold'}>
                {r.deltaEffDmgPct > 0 ? '+' : ''}
                {r.deltaEffDmgPct.toFixed(1)}%
              </span>
              <div className="text-[10px] opacity-55">
                {r.effDmgA} → {r.effDmgB}
              </div>
            </div>
          );
        },
      }),
      diffCol.accessor('deltaEffBlockPp', {
        header: 'Δ 有效格挡率',
        cell: (info) => {
          const r = info.row.original;
          if (r.effBlockRateA === 0 && r.effBlockRateB === 0) return <span className="opacity-40">—</span>;
          const muted = r.verdict === 'insufficient_sample' || r.verdict === 'within_noise';
          return (
            <span className={`tabular-nums ${muted ? 'opacity-50' : r.deltaEffBlockPp >= 0 ? 'text-sky-500 font-semibold' : 'text-rose-500 font-semibold'}`}>
              {r.deltaEffBlockPp > 0 ? '+' : ''}
              {r.deltaEffBlockPp.toFixed(1)}pp
            </span>
          );
        },
      }),
      diffCol.accessor('fdrQ', {
        header: 'BH FDR q / 判定',
        cell: (info) => {
          const r = info.row.original;
          const badge =
            r.verdict === 'significant_shift'
              ? dark
                ? 'bg-emerald-500/20 text-emerald-300 border-emerald-500/40'
                : 'bg-emerald-50 text-emerald-700 border-emerald-200'
              : r.verdict === 'minor_shift'
                ? dark
                  ? 'bg-amber-500/20 text-amber-300 border-amber-500/40'
                  : 'bg-amber-50 text-amber-700 border-amber-200'
                : r.verdict === 'insufficient_sample'
                  ? dark
                    ? 'bg-slate-800 text-slate-400 border-slate-700'
                    : 'bg-slate-100 text-slate-500 border-slate-200'
                  : dark
                    ? 'bg-slate-800/60 text-slate-400 border-slate-700'
                    : 'bg-slate-50 text-slate-500 border-slate-200';
          const label =
            r.verdict === 'significant_shift'
              ? '显著变动 (q<0.10)'
              : r.verdict === 'minor_shift'
                ? '轻微变动'
                : r.verdict === 'insufficient_sample'
                  ? '样本不足 (抑制高亮)'
                  : '噪声区间';
          return (
            <div className="flex items-center gap-2 tabular-nums">
              <span className={`text-[11px] px-2 py-0.5 rounded border font-medium ${badge}`}>{label}</span>
              <span className="text-[10px] font-mono opacity-55">q={r.fdrQ.toFixed(3)}</span>
            </div>
          );
        },
      }),
    ],
    [dark],
  );

  const table = useReactTable({
    data: rows,
    columns,
    state: { sorting },
    onSortingChange: setSorting,
    getCoreRowModel: getCoreRowModel(),
    getSortedRowModel: getSortedRowModel(),
  });

  const borderCls = dark ? 'border-slate-800' : 'border-slate-200';
  const headBg = dark ? 'bg-slate-900/90 text-slate-400' : 'bg-slate-50 text-slate-500';
  const cellPad = compact ? 'px-2.5 py-1.5 text-xs' : 'px-3.5 py-2.5 text-sm';

  return (
    <div className={`overflow-x-auto rounded-lg border ${borderCls}`}>
      <table className="w-full border-collapse text-left">
        <thead className={`${headBg} text-[11px] uppercase tracking-wide`}>
          {table.getHeaderGroups().map((hg) => (
            <tr key={hg.id} className={`border-b ${borderCls}`}>
              {hg.headers.map((header) => (
                <th key={header.id} className={cellPad}>
                  <button
                    type="button"
                    onClick={header.column.getToggleSortingHandler()}
                    className="inline-flex items-center gap-1 font-medium"
                  >
                    {flexRender(header.column.columnDef.header, header.getContext())}
                    <ArrowUpDown className="h-3 w-3 opacity-60" />
                  </button>
                </th>
              ))}
            </tr>
          ))}
        </thead>
        <tbody>
          {table.getRowModel().rows.map((row) => (
            <tr key={row.id} className={`border-b ${borderCls} ${dark ? 'hover:bg-slate-800/40' : 'hover:bg-slate-50'}`}>
              {row.getVisibleCells().map((cell) => (
                <td key={cell.id} className={cellPad}>
                  {flexRender(cell.column.columnDef.cell, cell.getContext())}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
