// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Apache ECharts visualizations grounded in ADR-0015 (workbench-telemetry/v1).

import { useMemo } from 'react';
import type { EChartsOption } from 'echarts';
import { EChartBox } from './EChartBox';
import type { CardTelemetryRow, CohortSummary, EncounterThreatRow } from '../types';

interface ThemeProps {
  dark?: boolean;
  height?: number;
}

function palette(dark?: boolean) {
  return {
    text: dark ? '#CBD5E1' : '#334155',
    subText: dark ? '#94A3B8' : '#64748B',
    grid: dark ? '#1E293B' : '#E2E8F0',
    tooltipBg: dark ? '#0F172A' : '#FFFFFF',
    tooltipBorder: dark ? '#334155' : '#CBD5E1',
  };
}

export function OutcomeFunnelChart({
  cohort,
  dark = false,
  height = 240,
}: { cohort: CohortSummary } & ThemeProps) {
  const p = palette(dark);
  const option: EChartsOption = useMemo(
    () => ({
      backgroundColor: 'transparent',
      tooltip: {
        trigger: 'axis',
        axisPointer: { type: 'shadow' },
        backgroundColor: p.tooltipBg,
        borderColor: p.tooltipBorder,
        textStyle: { color: p.text, fontSize: 12 },
      },
      grid: { left: 120, right: 28, top: 16, bottom: 24 },
      xAxis: {
        type: 'value',
        max: 100,
        axisLabel: { color: p.subText, formatter: '{value}%' },
        splitLine: { lineStyle: { color: p.grid } },
      },
      yAxis: {
        type: 'category',
        inverse: true,
        data: cohort.actFunnel.map((a) => a.stage),
        axisLabel: { color: p.text, fontSize: 12 },
        axisLine: { lineStyle: { color: p.grid } },
      },
      series: [
        {
          type: 'bar',
          barWidth: 20,
          data: cohort.actFunnel.map((a, idx) => ({
            value: a.reachedPct,
            itemStyle: {
              borderRadius: [0, 6, 6, 0],
              color: idx === 3 ? '#10B981' : dark ? '#38BDF8' : '#2563EB',
            },
          })),
          label: {
            show: true,
            position: 'right',
            color: p.text,
            fontSize: 11,
            formatter: (params) => {
              const row = cohort.actFunnel[params.dataIndex];
              return `${row.reachedPct}% (${row.runs})`;
            },
          },
        },
      ],
    }),
    [cohort, dark, p.grid, p.subText, p.text, p.tooltipBg, p.tooltipBorder],
  );
  return <EChartBox option={option} height={height} />;
}

export function DraftLiftChart({
  cards,
  dark = false,
  height = 270,
}: { cards: CardTelemetryRow[] } & ThemeProps) {
  const p = palette(dark);
  const draftCards = useMemo(
    () => cards.filter((c) => c.origin === 'deck' && c.rewardOffered > 0),
    [cards],
  );

  const option: EChartsOption = useMemo(
    () => ({
      backgroundColor: 'transparent',
      tooltip: {
        trigger: 'item',
        backgroundColor: p.tooltipBg,
        borderColor: p.tooltipBorder,
        textStyle: { color: p.text, fontSize: 12 },
        formatter: (params: unknown) => {
          const idx = (params as { dataIndex: number }).dataIndex;
          const c = draftCards[idx];
          if (!c) return '';
          return `<b>${c.name}</b> (${c.cardId})<br/>
            奖励抓取率: <b>${c.pickRate}%</b> (${c.rewardPicked}/${c.rewardOffered})<br/>
            Pick Lift (抓 vs 跳): <b>${c.pickLift > 0 ? '+' : ''}${c.pickLift}pp</b><br/>
            买得起商店购买率: <b>${c.shopBuyRate ?? '—'}%</b><br/>
            终盘构筑胜率: <b>${c.winRateInFinalDeck}%</b>`;
        },
      },
      grid: { left: 52, right: 24, top: 24, bottom: 42 },
      xAxis: {
        name: '奖励抓取率 pick_rate (%)',
        nameLocation: 'middle',
        nameGap: 26,
        nameTextStyle: { color: p.subText, fontSize: 11 },
        type: 'value',
        min: 20,
        max: 90,
        axisLabel: { color: p.subText },
        splitLine: { lineStyle: { color: p.grid } },
      },
      yAxis: {
        name: '抓取胜率提升 pick_lift (pp)',
        nameTextStyle: { color: p.subText, fontSize: 11 },
        type: 'value',
        axisLabel: { color: p.subText, formatter: (v: number) => `${v > 0 ? '+' : ''}${v}` },
        splitLine: { lineStyle: { color: p.grid } },
      },
      series: [
        {
          type: 'scatter',
          symbolSize: (val: number[]) => Math.max(14, Math.min(34, Math.sqrt(val[2]) * 1.4)),
          data: draftCards.map((c) => ({
            value: [c.pickRate, c.pickLift, c.rewardOffered],
            name: c.name,
            itemStyle: {
              color:
                c.rewardOffered < 20
                  ? '#94A3B8'
                  : c.pickLift >= 4
                    ? '#10B981'
                    : c.pickLift <= -3
                      ? '#F43F5E'
                      : '#3B82F6',
              opacity: 0.88,
            },
          })),
          label: {
            show: true,
            position: 'top',
            formatter: '{b}',
            color: p.text,
            fontSize: 11,
          },
          markLine: {
            silent: true,
            symbol: 'none',
            lineStyle: { type: 'dashed', color: p.subText },
            data: [{ yAxis: 0 }],
          },
        },
      ],
    }),
    [draftCards, p.grid, p.subText, p.text, p.tooltipBg, p.tooltipBorder],
  );

  return <EChartBox option={option} height={height} />;
}

export function DamageTierChart({
  cards,
  dark = false,
  height = 260,
}: { cards: CardTelemetryRow[] } & ThemeProps) {
  const p = palette(dark);
  const dmgCards = useMemo(
    () =>
      cards
        .filter((c) => c.directCardDamagePerPlay + c.derivedIndirectDamagePerPlay > 0)
        .sort(
          (a, b) =>
            b.directCardDamagePerPlay +
            b.derivedIndirectDamagePerPlay -
            (a.directCardDamagePerPlay + a.derivedIndirectDamagePerPlay),
        ),
    [cards],
  );

  const option: EChartsOption = useMemo(
    () => ({
      backgroundColor: 'transparent',
      tooltip: {
        trigger: 'axis',
        axisPointer: { type: 'shadow' },
        backgroundColor: p.tooltipBg,
        borderColor: p.tooltipBorder,
        textStyle: { color: p.text, fontSize: 12 },
      },
      legend: {
        top: 0,
        textStyle: { color: p.subText, fontSize: 11 },
      },
      grid: { left: 108, right: 24, top: 32, bottom: 26 },
      xAxis: {
        type: 'value',
        name: '场均单次打出有效伤害',
        nameTextStyle: { color: p.subText, fontSize: 10 },
        axisLabel: { color: p.subText },
        splitLine: { lineStyle: { color: p.grid } },
      },
      yAxis: {
        type: 'category',
        inverse: true,
        data: dmgCards.map((c) => c.name),
        axisLabel: { color: p.text, fontSize: 12 },
        axisLine: { lineStyle: { color: p.grid } },
      },
      series: [
        {
          name: 'Tier-1 直接伤害 (Native)',
          type: 'bar',
          stack: 'eff',
          barWidth: 18,
          itemStyle: { color: '#EF4444' },
          data: dmgCards.map((c) => c.directCardDamagePerPlay),
        },
        {
          name: 'Tier-2 派生间接伤害 (溯源)',
          type: 'bar',
          stack: 'eff',
          barWidth: 18,
          itemStyle: { color: '#F59E0B', borderRadius: [0, 4, 4, 0] },
          data: dmgCards.map((c) => c.derivedIndirectDamagePerPlay),
        },
        {
          name: '溢出伤害 Overkill (参考)',
          type: 'bar',
          barWidth: 6,
          itemStyle: { color: dark ? '#475569' : '#CBD5E1' },
          data: dmgCards.map((c) => c.overkillPerPlay),
        },
      ],
    }),
    [dmgCards, dark, p.grid, p.subText, p.text, p.tooltipBg, p.tooltipBorder],
  );

  return <EChartBox option={option} height={height} />;
}

export function EffectiveBlockPoolChart({
  cards,
  dark = false,
  height = 250,
}: { cards: CardTelemetryRow[] } & ThemeProps) {
  const p = palette(dark);
  const blockCards = useMemo(
    () => cards.filter((c) => c.rawBlockPerPlay > 0).sort((a, b) => b.rawBlockPerPlay - a.rawBlockPerPlay),
    [cards],
  );

  const option: EChartsOption = useMemo(
    () => ({
      backgroundColor: 'transparent',
      tooltip: {
        trigger: 'axis',
        axisPointer: { type: 'shadow' },
        backgroundColor: p.tooltipBg,
        borderColor: p.tooltipBorder,
        textStyle: { color: p.text, fontSize: 12 },
      },
      legend: {
        top: 0,
        textStyle: { color: p.subText, fontSize: 11 },
      },
      grid: { left: 108, right: 28, top: 34, bottom: 24 },
      xAxis: {
        type: 'value',
        axisLabel: { color: p.subText },
        splitLine: { lineStyle: { color: p.grid } },
      },
      yAxis: {
        type: 'category',
        inverse: true,
        data: blockCards.map((c) => `${c.name} (${c.effectiveBlockRate}%)`),
        axisLabel: { color: p.text, fontSize: 11 },
        axisLine: { lineStyle: { color: p.grid } },
      },
      series: [
        {
          name: '有效吸收 (Effective)',
          type: 'bar',
          stack: 'pool',
          barWidth: 18,
          itemStyle: { color: '#0EA5E9' },
          data: blockCards.map((c) => c.effectiveBlockPerPlay),
        },
        {
          name: '回合自然衰减 (Wasted)',
          type: 'bar',
          stack: 'pool',
          barWidth: 18,
          itemStyle: { color: '#94A3B8' },
          data: blockCards.map((c) => c.wastedBlockPerPlay),
        },
        {
          name: '敌方剥离 (Stripped)',
          type: 'bar',
          stack: 'pool',
          barWidth: 18,
          itemStyle: { color: '#F97316' },
          data: blockCards.map((c) => c.strippedBlockPerPlay),
        },
        {
          name: '战终未用 (Unused)',
          type: 'bar',
          stack: 'pool',
          barWidth: 18,
          itemStyle: { color: '#CBD5E1', borderRadius: [0, 4, 4, 0] },
          data: blockCards.map((c) => c.combatEndUnusedBlockPerPlay),
        },
      ],
    }),
    [blockCards, p.grid, p.subText, p.text, p.tooltipBg, p.tooltipBorder],
  );

  return <EChartBox option={option} height={height} />;
}

export function EncounterThreatChart({
  encounters,
  dark = false,
  height = 260,
}: { encounters: EncounterThreatRow[] } & ThemeProps) {
  const p = palette(dark);
  const option: EChartsOption = useMemo(
    () => ({
      backgroundColor: 'transparent',
      tooltip: {
        trigger: 'axis',
        axisPointer: { type: 'shadow' },
        backgroundColor: p.tooltipBg,
        borderColor: p.tooltipBorder,
        textStyle: { color: p.text, fontSize: 12 },
      },
      legend: { top: 0, textStyle: { color: p.subText, fontSize: 11 } },
      grid: { left: 48, right: 48, top: 34, bottom: 48 },
      xAxis: {
        type: 'category',
        data: encounters.map((e) => e.name.replace(/ \(.*\)/, '')),
        axisLabel: { color: p.text, fontSize: 11, interval: 0, rotate: 12 },
        axisLine: { lineStyle: { color: p.grid } },
      },
      yAxis: [
        {
          type: 'value',
          name: '未格挡承伤',
          nameTextStyle: { color: p.subText, fontSize: 10 },
          axisLabel: { color: p.subText },
          splitLine: { lineStyle: { color: p.grid } },
        },
        {
          type: 'value',
          name: '胜率 %',
          min: 50,
          max: 100,
          nameTextStyle: { color: p.subText, fontSize: 10 },
          axisLabel: { color: p.subText, formatter: '{value}%' },
          splitLine: { show: false },
        },
      ],
      series: [
        {
          name: '未格挡承伤 P50',
          type: 'bar',
          barWidth: 14,
          itemStyle: { color: '#F59E0B', borderRadius: [4, 4, 0, 0] },
          data: encounters.map((e) => e.unblockedDmgP50),
        },
        {
          name: '未格挡承伤 P90',
          type: 'bar',
          barWidth: 14,
          itemStyle: { color: '#EF4444', borderRadius: [4, 4, 0, 0] },
          data: encounters.map((e) => e.unblockedDmgP90),
        },
        {
          name: '遭遇胜率 %',
          type: 'line',
          yAxisIndex: 1,
          smooth: true,
          symbolSize: 7,
          itemStyle: { color: '#10B981' },
          data: encounters.map((e) => e.winRate),
        },
      ],
    }),
    [encounters, p.grid, p.subText, p.text, p.tooltipBg, p.tooltipBorder],
  );

  return <EChartBox option={option} height={height} />;
}
