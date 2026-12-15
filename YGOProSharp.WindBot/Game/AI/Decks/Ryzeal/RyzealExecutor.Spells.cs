namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public bool SeventhTachyonActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        bool flag = !spSummonedCardIdList.Contains(CardId.ExRyzeal) && !Bot.HasInHand(CardId.ExRyzeal);
        flag &= !(!activatedCardIdList.Contains(CardId.IceRyzeal) && summonCount > 0 && Bot.HasInHand(CardId.IceRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.IceRyzeal));
        if (flag)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public bool TripleTacticsTalentActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (TripleTacticsTalentDecision(null) == -1) return false;
        SelectSTPlace(Card, true);
        return true;
    }

    public int TripleTacticsTalentDecision(IList<int> options)
    {
        // gain control?
        bool dangerFlag = Enemy.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() && (c.IsFloodgate()
        || c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir) && c.HasPosition(CardPosition.FaceUpDefence)));
        if (dangerFlag)
        {
            if (options == null) return 1;
            int res = options.IndexOf(Util.GetStringId(CardId.TripleTacticsTalent, 1));
            if (res >= 0) return res;
        }
        // draw?
        if (DefaultCheckWhetherBotCanDraw())
        {
            bool checkFlag = CheckCanContinueSummon();
            if (!checkFlag)
            {
                if (options == null) return 1;
                int res = options.IndexOf(Util.GetStringId(CardId.TripleTacticsTalent, 0));
                if (res >= 0) return res;
            }
        }
        // shuffle hand
        if (Enemy.Hand.Count() > 0)
        {
            if (options == null) return 1;
            int res = options.IndexOf(Util.GetStringId(CardId.TripleTacticsTalent, 2));
            if (res >= 0) return res;
        }
        return -1;
    }

    public bool PotOfDesiresActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Bot.Deck.Count >= 15)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public bool PotOfDesireActivateForContinue()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Bot.Deck.Count >= 15 && !CheckCanContinueSummon() && Bot.HasInDeck(CardId.IceRyzeal, CardId.ThodeRyzeal, CardId.ExRyzeal))
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public bool BonfireActivateToSearchNecessary()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        bool flag = !spSummonedCardIdList.Contains(CardId.ExRyzeal) && !Bot.HasInHand(CardId.ExRyzeal);
        flag |= !activatedCardIdList.Contains(CardId.IceRyzeal) && summonCount > 0 && !Bot.HasInHand(CardId.IceRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.IceRyzeal);
        if (flag)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public bool BonfireActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        // activate before no60
        if (!activatedCardIdList.Contains(CardId.Number60DugaresTheTimeless))
        {
            ClientCard no60 = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.Number60DugaresTheTimeless) && !c.IsDisabled());
            if (no60 != null && no60.Overlays.Count() >= 2)
            {
                SelectSTPlace(Card, true);
                return true;
            }
        }

        return false;
    }
}
