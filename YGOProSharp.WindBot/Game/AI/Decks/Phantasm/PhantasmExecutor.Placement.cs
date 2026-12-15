namespace WindBot.Game.AI.Decks;

public partial class PhantasmExecutor
{
    private bool PotOfDesireseff()
    {
        return Bot.Deck.Count >= 18;
    }

    private bool StarlightRoadset()
    {
        if (Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster())
            return false;
        if (Bot.HasInSpellZone(CardId.TheHugeRevolutionIsOver)) return false;
        return true;
    }

    private bool TheHugeRevolutionIsOverset()
    {
        if (Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster())
            return false;
        if (Bot.HasInSpellZone(CardId.StarlightRoad)) return false;
        return true;
    }

    private bool InfiniteImpermanenceset()
    {
        return !Bot.IsFieldEmpty();
    }

    private bool NoSetAlreadyDone()
    {
        if (Duel.Turn > 1 && Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster())
            return false;
        if (Bot.HasInSpellZone(Card.Id)) return false;
        return true;
    }

    private bool SpellSeteff()
    {
        if (Card.HasType(CardType.Field)) return false;
        if (CardOfDemiseeff_used) return true;
        if (Bot.HasInHandOrInSpellZone(CardId.CardOfDemise) && !CardOfDemiseeff_used)
        {
            int hand_spell_count = 0;
            foreach (ClientCard s in Bot.Hand)
            {
                if (s.HasType(CardType.Trap) || s.HasType(CardType.Spell) && !s.HasType(CardType.Field))
                    hand_spell_count++;
            }
            int zone_count = 5 - Bot.GetSpellCountWithoutField();
            return zone_count - hand_spell_count >= 1;
        }
        if (Card.IsCode(CardId.PhantasmSprialBattle, CardId.PhantasmSpiralPower))
        {
            if (Bot.HasInMonstersZone(CardId.MegalosmasherX) &&
                !Bot.HasInHandOrInSpellZone(CardId.PacifisThePhantasmCity) &&
                !Bot.HasInHandOrInSpellZone(CardId.Metaverse))
                return true;
        }
        return false;
    }
}
