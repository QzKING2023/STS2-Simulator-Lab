// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Plan: Three structurally distinct STS2 Mod Developer Workbench GUI variants on one route, switched via ?variant=A|B|C and a floating bottom bar.

import { useEffect, useState } from 'react';
import type { VariantId } from './types';
import { useWorkbenchSim } from './useWorkbenchSim';
import { PrototypeSwitcher } from './components/PrototypeSwitcher';
import { VariantA } from './variants/VariantA';
import { VariantB } from './variants/VariantB';
import { VariantC } from './variants/VariantC';

function readVariantFromUrl(): VariantId {
  const raw = new URLSearchParams(window.location.search).get('variant')?.toUpperCase();
  if (raw === 'A' || raw === 'B' || raw === 'C') return raw;
  return 'A';
}

export function App() {
  const [variant, setVariant] = useState<VariantId>(() => readVariantFromUrl());
  const sim = useWorkbenchSim();

  const handleVariantChange = (next: VariantId) => {
    setVariant(next);
    const url = new URL(window.location.href);
    url.searchParams.set('variant', next);
    window.history.replaceState({}, '', url.toString());
  };

  useEffect(() => {
    const onPopState = () => setVariant(readVariantFromUrl());
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, []);

  return (
    <>
      {variant === 'A' && <VariantA sim={sim} />}
      {variant === 'B' && <VariantB sim={sim} />}
      {variant === 'C' && <VariantC sim={sim} />}
      <PrototypeSwitcher current={variant} onChange={handleVariantChange} />
    </>
  );
}
