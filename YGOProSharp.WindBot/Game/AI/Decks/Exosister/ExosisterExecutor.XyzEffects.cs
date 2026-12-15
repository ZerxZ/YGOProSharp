namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool ExosisterMikailisActivate()
    {
        // banish
        if (ActivateDescription == Util.GetStringId(CardId.ExosisterMikailis, 0))
        {
            // activate after search
            if (Duel.Player == 0 && !mikailisEffect3Activated && Duel.Phase < DuelPhase.End && !DefaultOnBecomeTarget())
            {
                return false;
            }

            // banish problem card
            ClientCard target = GetProblematicEnemyCard(true);
            if (target != null && Duel.LastChainPlayer != 0)
            {
                removeChosenList.Add(target);
                mikailisEffect1Activated = true;
                AI.SelectCard(target);
                return true;
            }

            // banish target
            if (Duel.LastChainPlayer == 1)
            {
                List<ClientCard> targetList = Duel.LastChainTargets.Where(card => card.Controller == 1 &&
                    (card.Location == CardLocation.Grave || card.Location == CardLocation.MonsterZone || card.Location == CardLocation.SpellZone || card.Location == CardLocation.FieldZone)).ToList();
                if (targetList.Count() > 0)
                {
                    mikailisEffect1Activated = true;
                    AI.SelectCard(Util.ShuffleList(targetList));
                    return true;
                }
            }

            // dump banish
            target = GetBestEnemyCard(false, true, true);
            if ((DefaultOnBecomeTarget() && !Util.ChainContainsCard(_CardId.EvenlyMatched)) || Bot.UnderAttack || (Duel.Phase == DuelPhase.End && Duel.LastChainPlayer != 0)
                || (Duel.Player == 0 && Bot.GetMonsters().Count(card => card.HasType(CardType.Xyz) && card.Rank == 4 && card.HasSetcode(SetcodeExosister)) == 2 && Duel.LastChainPlayer != 0)
                || (Duel.Player == 1 && Enemy.GetMonsterCount() >= 2))
            {
                mikailisEffect1Activated = true;
                AI.SelectCard(target);
                return true;
            }
            return false;
        }

        // search
        if (CheckWhetherNegated(true))
        {
            return false;
        }

        List<int> searchTarget = new List<int>{
            CardId.ExosisterReturnia,
            CardId.ExosisterVadis,
            CardId.ExosisterPax,
            CardId.ExosisterArment
        };
        List<int> firstSearchList = new List<int>();
        List<int> lastSearchList = new List<int>();
        foreach (int cardId in searchTarget)
        {
            if (Bot.HasInHandOrInSpellZone(cardId) || !Bot.HasInDeck(cardId))
            {
                lastSearchList.Add(cardId);
                continue;
            }
            if (cardId == CardId.ExosisterReturnia && Bot.GetMonsters().Any(card => card.IsFacedown() || !card.HasSetcode(SetcodeExosister)))
            {
                lastSearchList.Add(cardId);
                continue;
            }
            firstSearchList.Add(cardId);
        }
        firstSearchList.AddRange(lastSearchList);

        mikailisEffect3Activated = true;
        SelectDetachMaterial(Card);
        AI.SelectNextCard(firstSearchList);
        return true;
    }

    public bool ExosisterKaspitellActivate()
    {
        // block spsummon from GY
        if (ActivateDescription == Util.GetStringId(CardId.ExosisterKaspitell, 0) || ActivateDescription == -1)
        {
            if (Enemy.HasInMonstersZone(CardId.InspectorBoarder, true))
            {
                return false;
            }
            kaspitellEffect1Activated = true;
            return true;
        }

        // search
        if (CheckWhetherNegated(true))
        {
            return false;
        }

        // search martha for activate
        if (CheckMarthaActivatable() && Bot.HasInDeck(CardId.ExosisterMartha) && !Bot.HasInHand(CardId.ExosisterMartha))
        {
            kaspitellEffect3Activated = true;
            SelectDetachMaterial(Card);
            AI.SelectNextCard(CardId.ExosisterMartha);
            return true;
        }
        // search sophia for draw
        if (!summoned && !sophiaEffect1Activated && CheckCalledbytheGrave(CardId.ExosisterSophia) == 0 && !Bot.HasInHand(CardId.ExosisterSophia)
             && (Bot.GetMonsters().Count(card => CheckAbleForXyz(card)) == 1 || (Bot.HasInHand(CardId.ExosisterElis) && !elisEffect1Activated)))
        {
            kaspitellEffect3Activated = true;
            SelectDetachMaterial(Card);
            AI.SelectNextCard(CardId.ExosisterSophia);
            return true;
        }
        // search stella for next xyz
        if (!summoned && !Bot.HasInHand(CardId.ExosisterStella) && !stellaEffect1Activated && CheckCalledbytheGrave(CardId.ExosisterStella) == 0
            && Bot.HasInDeck(CardId.ExosisterStella) && Bot.Hand.Any(card => card?.Data != null && card.IsMonster() && card.HasSetcode(SetcodeExosister)))
        {
            kaspitellEffect3Activated = true;
            SelectDetachMaterial(Card);
            AI.SelectNextCard(CardId.ExosisterStella);
            return true;
        }
        kaspitellEffect3Activated = true;
        SelectDetachMaterial(Card);
        AI.SelectNextCard(CardId.ExosisterMartha, CardId.ExosisterStella, CardId.ExosisterElis, CardId.ExosisterSophia, CardId.ExosisterIrene);
        return true;
    }

    public bool ExosisterGibrineActivate()
    {
        // negate
        if (ActivateDescription == Util.GetStringId(CardId.ExosisterGibrine, 0))
        {
            if (Duel.Player == 1)
            {
                ClientCard target = Enemy.MonsterZone.GetShouldBeDisabledBeforeItUseEffectMonster();
                if (target != null)
                {
                    gibrineEffect1Activated = true;
                    AI.SelectCard(target);
                    return true;
                }
            }

            ClientCard LastChainCard = Util.GetLastChainCard();
            if (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.MonsterZone &&
            !LastChainCard.IsDisabled() && !LastChainCard.IsShouldNotBeTarget() && !LastChainCard.IsShouldNotBeMonsterTarget())
            {
                gibrineEffect1Activated = true;
                AI.SelectCard(LastChainCard);
                return true;
            }

            return false;
        }

        // gain atk
        if (CheckWhetherNegated(true))
        {
            return false;
        }
        SelectDetachMaterial(Card);
        return true;
    }

    public bool ExosisterAsophielActivate()
    {
        // block activate from GY
        if (ActivateDescription == Util.GetStringId(CardId.ExosisterAsophiel, 0) || ActivateDescription == -1)
        {
            if (Enemy.HasInMonstersZone(CardId.InspectorBoarder, true))
            {
                return false;
            }
            asophielEffect1Activated = true;
            return true;
        }

        // return hand
        if (CheckWhetherNegated(true))
        {
            return false;
        }
        ClientCard targetCard = Util.GetProblematicEnemyMonster(0, true);
        if (targetCard != null)
        {
            SelectDetachMaterial(Card);
            AI.SelectNextCard(targetCard);
            return true;
        }

        return false;
    }
}
