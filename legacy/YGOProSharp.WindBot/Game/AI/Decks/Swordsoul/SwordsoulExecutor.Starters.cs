namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool SwordsoulOfMoYeActivate()
    {
        // draw effect
        if (Card.Location != CardLocation.MonsterZone)
        {
            return true;
        }

        // special summon token
        if (CheckWhetherNegated())
        {
            return false;
        }
        List<ClientCard> revealList = Bot.Hand.Where(card => card.HasSetcode(SetcodeSwordsoul) || card.HasRace(CardRace.Wyrm)).ToList();
        if (revealList.Count() > 0)
        {
            Util.ShuffleListInPlace(revealList);
            AI.SelectCard(revealList);
            AI.SelectPosition(CardPosition.FaceUpDefence);
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        return false;
    }

    public bool SwordsoulOfMoYeSummon()
    {
        if (SummonLevel4ForSynchro())
        {
            summoned = true;
            return true;
        }
        if (CheckWhetherNegated())
        {
            return false;
        }
        if (SwordsoulOfMoYeEffectCheck() && !activatedCardIdList.Contains(CardId.SwordsoulOfMoYe))
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool SwordsoulOfMoYeEffectCheck(List<ClientCard> exceptList = null)
    {
        if (exceptList == null)
        {
            exceptList = new List<ClientCard> { Card };
        }
        return Bot.Hand.Count(card => !exceptList.Contains(card) && (card.HasSetcode(SetcodeSwordsoul) || card.HasRace(CardRace.Wyrm))) > 0;
    }

    public bool SummonLevel4ForSynchro()
    {
        bool hasNonTuner = Bot.GetMonsters().Any(card => card.IsFaceup() && !card.HasType(CardType.Xyz | CardType.Link) && !card.IsTuner());
        if (hasNonTuner)
        {
            return false;
        }
        List<ClientCard> tunerList = Bot.GetMonsters().Where(card =>
            card.IsFaceup() && !card.HasType(CardType.Xyz | CardType.Link) && card.IsTuner()).ToList();
        if (tunerList.Count() > 0)
        {
            foreach (ClientCard tuner in tunerList)
            {
                int checkLevel = tuner.Level + 4;
                if (Bot.ExtraDeck.Any(card => card.HasType(CardType.Synchro) && card.Level == checkLevel))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool IncredibleEcclesiaTheVirtuousActivate()
    {
        if (Card.Location == CardLocation.Grave)
        {
            return true;
        }
        if (Duel.Player == 0 && !CheckWhetherNegated())
        {
            bool canActivateMoye = !activatedCardIdList.Contains(CardId.SwordsoulOfMoYe) && Bot.HasInDeck(CardId.SwordsoulOfMoYe)
                && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0 && SwordsoulOfMoYeEffectCheck();
            bool canActivateTaia = !activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && Bot.HasInDeck(CardId.SwordsoulOfTaia)
                && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0 && SwordsoulOfTaiaEffectCheck();
            if (canActivateMoye && !summoned && !Bot.HasInHand(CardId.SwordsoulOfMoYe))
            {
                AI.SelectCard(CardId.SwordsoulOfMoYe);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
            if (canActivateTaia && !summoned && !Bot.HasInHand(CardId.SwordsoulOfTaia))
            {
                AI.SelectCard(CardId.SwordsoulOfTaia);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
            if (canActivateMoye)
            {
                AI.SelectCard(CardId.SwordsoulOfMoYe);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
            if (canActivateTaia)
            {
                AI.SelectCard(CardId.SwordsoulOfTaia);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }

        return false;
    }

    public bool IncredibleEcclesiaTheVirtuousSummon()
    {
        if (CheckWhetherNegated())
        {
            return false;
        }
        if (SwordsoulOfMoYeSummon() && Bot.HasInDeck(CardId.SwordsoulOfMoYe))
        {
            summoned = true;
            return true;
        }
        if (SwordsoulOfTaiaSummon() && Bot.HasInDeck(CardId.SwordsoulOfTaia))
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool IncredibleEcclesiaTheVirtuousSpSummon()
    {
        if (CheckWhetherNegated())
        {
            return false;
        }
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Extra))
        {
            return false;
        }

        return true;
    }
}
