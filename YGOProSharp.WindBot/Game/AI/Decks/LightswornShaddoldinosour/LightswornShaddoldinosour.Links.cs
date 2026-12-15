namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    public bool CrystronNeedlefibersp()
    {
        if (Bot.HasInMonstersZone(CardId.ElShaddollConstruct) ||
            Bot.HasInMonstersZone(CardId.ElShaddollGrysra) ||
            Bot.HasInMonstersZone(CardId.ElShaddollShekhinaga) ||
            Bot.HasInMonstersZone(CardId.ElShaddollWinda))
            return false;

        if (CrystronNeedlefibereff_used) return false;
        if (Bot.HasInMonstersZone(CardId.CrystronNeedlefiber)) return false;
        IList<int> check = new[]
        {
            CardId.GlowUpBulb,
            CardId.FairyTailSnow,
            CardId.KeeperOfDragonicMagic,
            CardId.SouleatingOviraptor,
            CardId.GiantRex,
            CardId.Lumina,
            CardId.Raiden,
        };
        int count = 0;
        foreach (ClientCard monster in Bot.GetMonsters())
            if (monster.IsCode(CardId.GlowUpBulb, CardId.FairyTailSnow, CardId.KeeperOfDragonicMagic,
                CardId.SouleatingOviraptor, CardId.GiantRex, CardId.Lumina, CardId.Raiden))
                count++;
        if (!Bot.HasInMonstersZone(CardId.GlowUpBulb) || count < 2)
            return false;
        AI.SelectCard(check);
        AI.SelectNextCard(check);

        return true;
    }

    public bool CrystronNeedlefibereff()
    {
        bool DarkHole = false;
        foreach (ClientCard card in Enemy.GetSpells())
        {
            if (card.IsCode(53129443) && card.IsFaceup())
            {
                DarkHole = true;
            }
        }
        if (Duel.Player == 0)
        {
            CrystronNeedlefibereff_used = true;
            AI.SelectCard(
                CardId.GhostOgre,
                CardId.GlowUpBulb,
                CardId.PlaguespreaderZombie,
                CardId.ShaddollFalco
                );
            return true;
        }

        else if (DarkHole || Util.IsChainTarget(Card) || Util.GetProblematicEnemySpell() != null)
        {
            AI.SelectCard(CardId.TG_WonderMagician);
            return true;
        }

        else if (Duel.Player == 1 && Duel.Phase == DuelPhase.BattleStart && Util.IsOneEnemyBetterThanValue(1500, true))
        {
            AI.SelectCard(CardId.TG_WonderMagician);
            if (Util.IsOneEnemyBetterThanValue(1900, true))
            {
                AI.SelectPosition(CardPosition.FaceUpDefence);
            }
            else
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
            }
            return true;
        }
        return false;
    }

    private bool Sdulldeateff()
    {
        /* if (snake_four_s)
         {
             snake_four_s = false;
             AI.SelectCard(Useless_List());
             return true;
         }
         //if (ActivateDescription == Util.GetStringId(CardId.snake, 2)) return true;
         if (ActivateDescription == Util.GetStringId(CardId.snake, 1))
         {
             foreach (ClientCard hand in Bot.Hand)
             {
                 if (hand.IsCode(CardId.Red, CardId.Pink))
                 {
                     AI.SelectCard(hand);
                     return true;
                 }
                 if (hand.IsCode(CardId.Urara, CardId.Ghost))
                 {
                     if (Tuner_ss())
                     {
                         AI.SelectCard(hand);
                         return true;
                     }
                 }
             }
         }*/
        return false;
    }
}
