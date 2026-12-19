namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Crown_eff()
    {
        if (Card.Location == CardLocation.Hand || (Card.Location == CardLocation.SpellZone && Card.HasPosition(CardPosition.FaceDown)))
        {
            if (!spell_trap_activate()) return false;
            if (Duel.Phase <= DuelPhase.Main1 && Ts_reborn())
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
                return true;
            }
            return false;
        }
        if (Bot.HasInHand(CardId.Pink) && DefaultCheckWhetherCardIdIsNegated(CardId.Pink))
        {
            AI.SelectCard(CardId.Pink);
            return true;
        }
        if (Enemy.GetMonsterCount() == 0)
        {
            foreach (ClientCard hand in Bot.Hand)
            {
                if (hand.IsMonster() && IsTrickstar(hand))
                {
                    if (hand.Attack >= Enemy.LifePoints) return true;
                    if (!hand.IsCode(CardId.Yellow))
                    {
                        if (Util.GetOneEnemyBetterThanValue(hand.Attack, false) == null) return true;
                    }
                }
            }
        }
        return false;
    }

    public bool Ts_reborn()
    {
        if (Util.IsTurn1OrMain2()) return false;
        if (Duel.Player == 0 && Enemy.LifePoints <= 1000)
        {
            AI.SelectCard(CardId.Pink);
            return true;
        }
        bool can_summon = (Duel.Player == 0 && NormalSummoned);
        if (can_summon)
        {
            if ((Duel.Phase < DuelPhase.Main2) && Bot.HasInGraveyard(CardId.Pink))
            {
                AI.SelectCard(CardId.Pink);
                return true;
            }
            else
            {
                AI.SelectCard(CardId.Red, CardId.White, CardId.Yellow, CardId.Pink);
                return true;
            }
        }
        else
        {
            AI.SelectCard(CardId.Red, CardId.White, CardId.Yellow, CardId.Pink);
            return true;
        }
    }
}
