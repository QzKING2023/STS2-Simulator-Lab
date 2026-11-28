// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Floating bottom switcher pill (prototype/UI.md): ?variant=A|B|C + Left/Right keyboard navigation.

import { useEffect } from 'react';
import { ChevronLeft, ChevronRight, Layers } from 'lucide-react';
import type { VariantId } from '../types';

export const VARIANT_META: Record<VariantId, { name: string; subtitle: string }> = {
  A: { name: '向导流水线工作台', subtitle: '顶部 4 步流程 · 暖白轻工作室' },
  B: { name: '工程控制台与历史抽屉', subtitle: '3 栏 IDE · 底部实时 Worker 坞' },
  C: { name: '单页诊断简报画布', subtitle: '连续滚动简报 · 原地叠加 A/B' },
};

const ORDER: VariantId[] = ['A', 'B', 'C'];

export function PrototypeSwitcher({
  current,
  onChange,
}: {
  current: VariantId;
  onChange: (next: VariantId) => void;
}) {
  // Hidden in production builds per prototype/UI.md
  if (!import.meta.env.DEV) return null;

  const idx = ORDER.indexOf(current);
  const goPrev = () => onChange(ORDER[(idx - 1 + ORDER.length) % ORDER.length]);
  const goNext = () => onChange(ORDER[(idx + 1) % ORDER.length]);

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      const target = e.target as HTMLElement | null;
      if (
        target &&
        (target.tagName === 'INPUT' ||
          target.tagName === 'TEXTAREA' ||
          target.tagName === 'SELECT' ||
          target.isContentEditable)
      ) {
        return;
      }
      if (e.key === 'ArrowLeft') {
        e.preventDefault();
        goPrev();
      } else if (e.key === 'ArrowRight') {
        e.preventDefault();
        goNext();
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [current]);

  const meta = VARIANT_META[current];

  return (
    <div
      role="region"
      aria-label="UI Prototype Variant Switcher"
      className="fixed bottom-4 left-1/2 -translate-x-1/2 z-50 flex items-center gap-2 rounded-full bg-zinc-950/95 text-white px-2.5 py-1.5 shadow-[0_12px_36px_rgba(0,0,0,0.45)] ring-2 ring-amber-400/80 backdrop-blur-md"
    >
      <span className="hidden sm:inline-flex items-center gap-1 rounded-full bg-amber-400/20 text-amber-300 px-2 py-0.5 text-[10px] font-mono font-semibold uppercase tracking-wider">
        <Layers className="h-3 w-3" />
        PROTOTYPE
      </span>

      <button
        type="button"
        onClick={goPrev}
        title="上一个变体 (←)"
        className="flex h-7 w-7 items-center justify-center rounded-full bg-zinc-800 hover:bg-zinc-700 transition cursor-pointer"
      >
        <ChevronLeft className="h-4 w-4" />
      </button>

      <div className="px-2 text-center select-none min-w-[215px]">
        <div className="text-xs font-semibold leading-tight">
          <span className="text-amber-300 font-mono mr-1.5">{current}</span>
          <span>— {meta.name}</span>
        </div>
        <div className="text-[10px] text-zinc-400 leading-tight mt-0.5">
          {meta.subtitle} · 键盘 ← / → 切换
        </div>
      </div>

      <button
        type="button"
        onClick={goNext}
        title="下一个变体 (→)"
        className="flex h-7 w-7 items-center justify-center rounded-full bg-zinc-800 hover:bg-zinc-700 transition cursor-pointer"
      >
        <ChevronRight className="h-4 w-4" />
      </button>
    </div>
  );
}
