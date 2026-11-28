// THROWAWAY UI PROTOTYPE (Wayfinder #68)
// Three structurally distinct Workbench GUI variants on one route via ?variant=A|B|C.

export type VariantId = 'A' | 'B' | 'C';

export type CheckupDepth = 'static' | 'quick' | 'full';
export type CheckupVerdict =
  | 'Pass'
  | 'PassWithWarnings'
  | 'ModIncompatible'
  | 'DependencyBlocked'
  | 'EnvOrEngineBlocked';

export type BlameOwner =
  | 'target-mod'
  | 'dependency-mod'
  | 'workbench-engine'
  | 'environment';

export interface GameInstall {
  id: string;
  version: string;
  commit: string;
  branch: string;
  path: string;
  source: 'steam' | 'custom';
  workerAbiOk: boolean;
}

export interface ModClosureEntry {
  modId: string;
  name: string;
  version: string;
  tier: 1 | 2 | 3 | 4;
  tierLabel: string;
  variantSelected: string;
  fallbackWarning?: string;
  shadowedCount?: number;
}

export interface CheckupFinding {
  id: string;
  code: string;
  stage: 1 | 2 | 3;
  severity: 'error' | 'warning' | 'info';
  blame: BlameOwner;
  title: string;
  detail: string;
  symbolDiff?: {
    expected: string;
    actualOverloads: string[];
  };
  seed?: number;
}

export interface CrossVersionRow {
  gameVersion: string;
  verdict: CheckupVerdict;
  errors: number;
  warnings: number;
  deltaNote: string;
}

export interface CheckupResult {
  schemaVersion: 'workbench-checkup/v1';
  depth: CheckupDepth;
  verdict: CheckupVerdict;
  exitCode: 0 | 1 | 2;
  elapsedSec: number;
  stages: {
    stage: 1 | 2 | 3;
    name: string;
    status: 'pending' | 'running' | 'pass' | 'warn' | 'fail' | 'skipped';
    elapsedSec: number;
    summary: string;
  }[];
  discoveredContent: {
    cards: number;
    relics: number;
    potions: number;
    characters: number;
    powers: number;
  };
  findings: CheckupFinding[];
  crossVersionMatrix: CrossVersionRow[];
  fixPromptBundle: string;
}

export type CohortKind = 'full-run' | 'encounter';
export type PolicyPreset = 'balanced' | 'aggressive' | 'defensive';
export type DraftMode = 'heuristic' | 'explore';

export interface CohortLaunchConfig {
  cohortKind: CohortKind;
  targetEncounterId: string;
  sampleCount: number;
  seedStart: number;
  policyPreset: PolicyPreset;
  draftMode: DraftMode;
  usePolicyHint: boolean;
  policyHintPath: string;
  workers: number;
  gameVersion: string;
  modVersion: string;
}

export interface WorkerLane {
  id: string;
  status: 'idle' | 'running' | 'recycling' | 'respawned';
  completed: number;
  currentSeed: number;
  ramMb: number;
  recycles: number;
}

export interface ActiveCohortJob {
  jobId: string;
  status: 'idle' | 'running' | 'completed' | 'cancelled';
  config: CohortLaunchConfig;
  completedRuns: number;
  targetRuns: number;
  throughputPerSec: number;
  elapsedSec: number;
  liveCompletedWinRate: number;
  liveFlowStops: number;
  workers: WorkerLane[];
  logs: { ts: string; level: 'info' | 'warn' | 'err'; msg: string }[];
}

export interface CardUpgradeBucket {
  bucket: '0' | '1' | '2+';
  timesPlayed: number;
  effectiveDamagePerPlay: number;
  rawBlockPerPlay: number;
  effectiveBlockRate: number;
}

export interface CardTelemetryRow {
  cardId: string;
  name: string;
  type: 'Attack' | 'Skill' | 'Power';
  cost: number;
  origin: 'deck' | 'generated_in_combat';
  rarity: 'Starter' | 'Common' | 'Uncommon' | 'Rare';
  combatsPresent: number;
  timesDrawn: number;
  timesPlayed: number;
  playRateWhenDrawn: number;
  // Draft funnels (permanent deck only)
  rewardOffered: number;
  rewardPicked: number;
  rewardSkipped: number;
  rewardRerolledAway: number;
  pickRate: number;
  shopAffordableSeen: number;
  shopBought: number;
  shopBuyRate: number | null;
  winRateWhenPicked: number;
  winRateWhenSkipped: number;
  pickLift: number;
  winRateInFinalDeck: number;
  avgCopiesFinalDeck: number;
  // Damage (ADR-0015 two-tier)
  directCardDamagePerPlay: number;
  derivedIndirectDamagePerPlay: number;
  derivedSourceLabel?: string;
  overkillPerPlay: number;
  damagePerEnergy: number | null;
  // Block (ADR-0015 Continuous Proportional Pool)
  rawBlockPerPlay: number;
  effectiveBlockPerPlay: number;
  wastedBlockPerPlay: number;
  strippedBlockPerPlay: number;
  combatEndUnusedBlockPerPlay: number;
  effectiveBlockRate: number;
  upgradeBuckets: CardUpgradeBucket[];
}

export interface IndirectSourceRow {
  sourceKey: string;
  label: string;
  category: 'POWER' | 'ORB' | 'MINION' | 'RELIC' | 'UNKNOWN_INDIRECT';
  totalEffectiveDamage: number;
  avgPerCombat: number;
  shareOfAllDamage: number;
  tier2AttributedShare: number;
}

export interface EncounterThreatRow {
  encounterId: string;
  name: string;
  roomType: 'Monster' | 'Elite' | 'Boss';
  actIndex: 1 | 2 | 3;
  monsters: string[];
  samples: number;
  winRate: number;
  unblockedDmgMean: number;
  unblockedDmgP50: number;
  unblockedDmgP90: number;
  netHpDeltaMean: number;
  avgTurns: number;
  flowStopCount: number;
}

export interface AnomalySignature {
  key: string;
  classification: 'Crash' | 'Softlock' | 'BudgetExhausted' | 'Unsupported';
  exceptionType: string;
  stackTopFrame: string;
  encounterId: string;
  encounterName: string;
  count: number;
  blame: BlameOwner;
  seeds: number[];
}

export interface CohortSummary {
  jobId: string;
  label: string;
  modVersion: string;
  gameVersion: string;
  cohortKind: CohortKind;
  status: 'completed' | 'cancelled';
  createdAt: string;
  pinned?: boolean;
  tags: string[];
  policyPreset: PolicyPreset;
  draftMode: DraftMode;
  policyHintId: string | null;
  totalRuns: number;
  runVictory: number;
  death: number;
  flowStopCrash: number;
  flowStopSoftlock: number;
  flowStopBudget: number;
  flowStopUnsupported: number;
  completedWinRate: number;
  completedWinRateCi95: [number, number];
  grossVictoryRate: number;
  flowStopRate: number;
  actFunnel: { stage: string; reachedPct: number; runs: number }[];
  cards: CardTelemetryRow[];
  indirectSources: IndirectSourceRow[];
  encounters: EncounterThreatRow[];
  anomalies: AnomalySignature[];
}

export type FlipPriority =
  | 'Completed -> Crash/Softlock'
  | 'Completed -> Budget/Unsupported'
  | 'RunVictory -> Death'
  | 'Death -> RunVictory'
  | 'FlowStop -> Completed';

export interface SeedFlipRow {
  seed: number;
  priority: FlipPriority;
  baselineOutcome: string;
  candidateOutcome: string;
  actFloor: string;
  encounterName: string;
  deltaHp: number;
  anomalyKey?: string;
}

export interface CardDiffRow {
  cardId: string;
  name: string;
  type: 'Attack' | 'Skill' | 'Power';
  samplesA: number;
  samplesB: number;
  pickRateA: number;
  pickRateB: number;
  deltaPickRatePp: number;
  pickLiftA: number;
  pickLiftB: number;
  deltaPickLiftPp: number;
  effDmgA: number;
  effDmgB: number;
  deltaEffDmgPct: number;
  effBlockRateA: number;
  effBlockRateB: number;
  deltaEffBlockPp: number;
  pValue: number;
  fdrQ: number;
  verdict: 'significant_shift' | 'minor_shift' | 'within_noise' | 'insufficient_sample';
}

export interface CompareReport {
  baselineJobId: string;
  baselineLabel: string;
  candidateJobId: string;
  candidateLabel: string;
  pairedOverlapSeeds: number;
  totalSeedsA: number;
  totalSeedsB: number;
  stabilityRegression: {
    triggered: boolean;
    exitCode: 0 | 4;
    reason: string;
    newFaultSignatures: number;
    deltaFlowStopPp: number;
  };
  balanceShift: {
    deltaCompletedWinRatePp: number;
    ci95: [number, number];
    mcnemarP: number;
    classification: 'significant_shift' | 'minor_shift' | 'within_noise';
    optInGateTriggered: boolean;
  };
  alignmentWarnings: {
    code: string;
    title: string;
    detail: string;
    active: boolean;
  }[];
  seedFlips: SeedFlipRow[];
  cardDiffs: CardDiffRow[];
}

export interface AuditReproState {
  open: boolean;
  sourceJobId: string;
  sourceContext: string;
  seed: number;
  encounterName: string;
  running: boolean;
  modChangedSinceCohort: boolean;
  verdict: 'Reproduced' | 'ResolvedAfterModChange' | 'StillFailingDifferentError' | 'Diverged';
  repeatCheck: boolean;
  cliCommand: string;
  exceptionSummary: string;
  visibleTimeline: {
    step: number;
    turn: number;
    phase: string;
    observation: string;
    matchedHintRule?: string;
    action: string;
  }[];
  localFixPrompt: string;
  sanitizedBundlePreview: {
    schemaVersion: 'workbench-diagnostic-bundle/v1';
    gameVersion: string;
    gameCommit: string;
    modClosure: string[];
    seed: number;
    boundaryEventsCount: number;
    scrubbedPaths: string[];
    excludedContent: Record<string, number>;
  };
}
