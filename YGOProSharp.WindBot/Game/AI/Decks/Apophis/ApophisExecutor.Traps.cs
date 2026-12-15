namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool TreasuresOfTheKingsActivate()
    {
        if (CheckWhetherNegated()) return false;

        // search
        if (ActivateDescription == Util.GetStringId(CardId.TreasuresOfTheKings, 0))
        {
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        // activate
        bool activateFlag = false;
        if (Bot.GetSpellCountWithoutField() == 5)
        {
            // for search
            if (!DefaultCheckWhetherBotCanSearch() || !Bot.HasInDeck(CardId.TheManWithTheMark, CardId.AnubisTheLastJudge))
            {
                activateFlag = false;
            }
            else
            {
                bool hasOtherSpellTrapInHand =
                    Bot.Hand.Any(c => (c.IsSpell() || c.IsTrap()) && c != Card);

                bool gyHasTrap =
                    Bot.Graveyard.Any(c => c.IsTrap());

                int otherFacedownOnField =
                    Bot.GetMonsters().Count(m => m.IsFacedown())
                    + Bot.GetSpells().Count(s => s.IsFacedown() && s != Card);

                activateFlag = gyHasTrap || hasOtherSpellTrapInHand || otherFacedownOnField >= 2;
            }
        }
        else
        {
            // for set
            if (Bot.HasInDeck(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity))
                activateFlag = true;
        }

        return activateFlag;
    }

    public bool DominusSparkActivate()
    {
        if (CheckWhetherNegated()) return false;
        // activate from field first
        if (Duel.MainPhase.ActivableCards.Any(c => c.IsCode(CardId.DominusSpark) && c.IsOnField() && c != Card
            && !infiniteImpermanenceNegatedColumns.Contains(c.Sequence)))
        {
            return false;
        }

        bool shouldActivate = false;
        // check whether there is a dangerous monster
        ClientCard dangerousMonster = GetProblematicEnemyMonster(-1, true, false, CardType.Trap);
        shouldActivate |= dangerousMonster != null;

        if (Duel.Phase == DuelPhase.BattleStep && Duel.Player == 1)
        {
            dangerousMonster = GetProblematicEnemyMonster(0, true, false, CardType.Trap);
            shouldActivate |= dangerousMonster != null;
        }

        // check whether it is the end phase and there is a monster on the enemy field
        if (Duel.Phase == DuelPhase.End && Duel.Player == 1 && Duel.Turn == 1)
        {
            List<ClientCard> endPhaseTargets = GetNormalEnemyTargetList(canBeTarget: true, ignoreCurrentDestroy: true, selfType: CardType.Trap);
            shouldActivate |= endPhaseTargets.Any(c => c.IsMonster() && c.IsFaceup());
        }

        shouldActivate |= DefaultOnBecomeTarget() && !CheckWhetherNegated();

        if (shouldActivate)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    public bool InfiniteImpermanenceActivate()
    {
        if (CheckWhetherNegated()) return false;

        ClientCard LastChainCard = Util.GetLastChainCard();

        // negate spells
        if (Card.Location == CardLocation.SpellZone)
        {
            int this_seq = Card.Sequence;
            int that_seq = -1;
            if (LastChainCard != null
                    && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.SpellZone) that_seq = LastChainCard.Sequence;
            if ((this_seq * that_seq >= 0 && this_seq + that_seq == 4)
                || Util.IsChainTarget(Card)
                || (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.IsCode(_CardId.HarpiesFeatherDuster)))
            {
                return true;
            }
        }

        // negate monster
        List<ClientCard> shouldNegateList = GetMonsterListForTargetNegate(true, CardType.Trap);
        if (shouldNegateList.Count > 0)
        {
            SelectSTPlace(Card, true);
            return true;
        }

        return false;
    }

    public bool DominusNegateTrapActivate()
    {
        if (CheckWhetherNegated()) return false;
        // activate from field first
        if (Duel.MainPhase.ActivableCards.Any(c => c.IsCode(Card.Id) && c.IsOnField() && c != Card
            && !infiniteImpermanenceNegatedColumns.Contains(c.Sequence)))
        {
            return false;
        }

        ClientCard LastChainCard = Util.GetLastChainCard();
        if (LastChainCard != null && LastChainCard.Controller == 1 && CheckCardShouldNegate(LastChainCard))
        {
            currentNegateCardList.Add(LastChainCard);
            SelectSTPlace(Card, true);
            if (Card.IsCode(CardId.SongsOfTheDominators) && Card.Location == CardLocation.Hand)
            {
                songsOfTheDominatorsActivatedFromHand = true;
            }
            return true;
        }

        return false;
    }

    public bool SongsOfTheDominatorsActivateFirst()
    {
        return Bot.Graveyard.Any(c => c.HasType(CardType.Trap)) && DominusNegateTrapActivate();
    }
}
