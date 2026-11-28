// PROTOTYPE (throwaway benchmark for Wayfinder #65)
// Realistic in-memory typed Stats cohort telemetry accumulator (zero State(), zero StateStamp(), zero reflection).
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;

namespace OfflineSearchHarness;

internal sealed class BenchTelemetryAccumulator
{
    private int _historyIndex;

    public int CardsPlayed { get; private set; }
    public int DirectDamage { get; private set; }
    public int IndirectDamage { get; private set; }
    public int BlockGained { get; private set; }
    public int BlockedDamageTaken { get; private set; }
    public int UnblockedDamageTaken { get; private set; }
    public int HistoryEntriesProcessed { get; private set; }

    public Dictionary<string, int> CardPlayCounts { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> CardDirectDamage { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> CardBlockGained { get; } = new(StringComparer.Ordinal);

    public void ResetRun()
    {
        _historyIndex = 0;
        CardsPlayed = 0;
        DirectDamage = 0;
        IndirectDamage = 0;
        BlockGained = 0;
        BlockedDamageTaken = 0;
        UnblockedDamageTaken = 0;
        HistoryEntriesProcessed = 0;
        CardPlayCounts.Clear();
        CardDirectDamage.Clear();
        CardBlockGained.Clear();
    }

    public void OnHistoryClearing()
    {
        _historyIndex = 0;
    }

    public void OnHistoryChanged()
    {
        Player? player = Program.CurrentPlayer;
        if (player is null)
            return;

        Creature playerCreature = player.Creature;
        int index = 0;
        foreach (CombatHistoryEntry entry in CombatManager.Instance.History.Entries)
        {
            if (index++ < _historyIndex)
                continue;

            HistoryEntriesProcessed++;
            switch (entry)
            {
                case CardPlayFinishedEntry play:
                    if (ReferenceEquals(play.CardPlay.Card.Owner, player))
                    {
                        CardsPlayed++;
                        string id = play.CardPlay.Card.Id.ToString();
                        CardPlayCounts[id] = CardPlayCounts.GetValueOrDefault(id) + 1;
                    }
                    break;

                case DamageReceivedEntry dmg:
                    int effective = dmg.Result.UnblockedDamage + dmg.Result.BlockedDamage;
                    if (ReferenceEquals(dmg.Receiver, playerCreature))
                    {
                        BlockedDamageTaken += dmg.Result.BlockedDamage;
                        UnblockedDamageTaken += dmg.Result.UnblockedDamage;
                    }
                    else if (dmg.CardSource is not null && ReferenceEquals(dmg.CardSource.Owner, player))
                    {
                        DirectDamage += effective;
                        string id = dmg.CardSource.Id.ToString();
                        CardDirectDamage[id] = CardDirectDamage.GetValueOrDefault(id) + effective;
                    }
                    else if (ReferenceEquals(dmg.Dealer, playerCreature) || (dmg.Dealer?.IsPet == true && ReferenceEquals(dmg.Dealer.PetOwner, player)))
                    {
                        IndirectDamage += effective;
                    }
                    break;

                case BlockGainedEntry blk:
                    if (ReferenceEquals(blk.Receiver, playerCreature))
                    {
                        BlockGained += blk.Amount;
                        if (blk.CardPlay?.Card is { } blkCard)
                        {
                            string id = blkCard.Id.ToString();
                            CardBlockGained[id] = CardBlockGained.GetValueOrDefault(id) + blk.Amount;
                        }
                    }
                    break;
            }
        }
        _historyIndex = index;
    }
}
