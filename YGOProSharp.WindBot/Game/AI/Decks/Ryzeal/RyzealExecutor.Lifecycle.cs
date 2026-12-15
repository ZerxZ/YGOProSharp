namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public override void OnNewTurn()
    {
        if (Duel.Turn <= 1)
        {
            // for doom bot
            maxSummonCount = 1;
            hardToDestroyCardList.Clear();
            cannotDestroyCardList.Clear();
        }

        summonCount = maxSummonCount;
        ClearChainSelections();
        botActivateMulcharmy = false;
        activatedCardIdList.Clear();
        spSummonedCardIdList.Clear();
        botSolvedCardIdList.Clear();
        enemyPlaceThisTurn.Clear();
        summonThisTurn.Clear();
        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        Duel.LastChainTargets.Clear();
        if (card == null) return;

        if (player == 1 && card.HasSetcode(SetcodeFloowandereeze))
            RecordEnemyDeckType(SetcodeFloowandereeze, card.Id);
        if (player == 0 && card.IsCode(_CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus))
            botActivateMulcharmy = true;
        base.OnChaining(player, card);
    }

    public override void OnChainSolved(int chainIndex)
    {
        botSolvingCross = false;
        var link = Duel.GetCurrentSolvingChainInfo();
        if (link?.ActivatePlayer == 0 && !Duel.IsCurrentSolvingChainNegated())
        {
            foreach (int id in CheckBotSolvedList)
                if (link.IsActivateCode(id)) botSolvedCardIdList.Add(id);
        }
        base.OnChainSolved(chainIndex);
    }

    public override void OnChainEnd()
    {
        RecordSurvivingTargets();
        ClearChainSelections();
        enemyPlaceThisTurn.RemoveAll(c => c == null || !c.IsOnField());
        base.OnChainEnd();
    }

    private void ClearChainSelections()
    {
        currentNegateCardList.Clear();
        currentDestroyCardList.Clear();
        currentCanActivateEffect.Clear();
        botSolvingCross = false;
        deadnaderDestroySelf = null;
    }

    private void RecordSurvivingTargets()
    {
        hardToDestroyCardList.RemoveAll(c => c == null || !c.IsOnField());
        cannotDestroyCardList.RemoveAll(c => c == null || !c.IsOnField());
        foreach (var target in currentDestroyCardList)
        {
            if (target == null || !target.IsOnField()) continue;
            if (!hardToDestroyCardList.Contains(target))
                hardToDestroyCardList.Add(target);
            else if (!cannotDestroyCardList.Contains(target))
                cannotDestroyCardList.Add(target);
        }
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
    {
        if (card != null)
        {

            if (card.Owner == 1)
            {
                RecordEnemyDeckType(card);
                if (card.IsCode(AlbazFusionList))
                {
                    RecordEnemyDeckType(SetcodeBranded, card.Id);
                }
            }
            if (currentControler == 1 && (currentLocation == (int)CardLocation.MonsterZone || currentLocation == (int)CardLocation.SpellZone))
            {
                enemyPlaceThisTurn.Add(card);
            }

            if (previousControler == 0 && previousLocation == (int)CardLocation.MonsterZone && currentLocation != (int)CardLocation.MonsterZone && summonThisTurn.Contains(card))
            {
                summonThisTurn.Remove(card);
            }
            if (currentControler == 0 && currentLocation == (int)CardLocation.MonsterZone)
            {
                summonThisTurn.Add(card);
            }
        }

        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    private void RecordEnemyDeckType(ClientCard card)
    {
        bool hasTearlamentsAndKashtira = card.HasSetcode(SetcodeTearlaments) && card.HasSetcode(SetcodeKashtira);
        foreach (int setcode in CheckSetcodeList)
        {
            // A dual-archetype card is used by both decks, so it is not reliable evidence for either one.
            if (hasTearlamentsAndKashtira && (setcode == SetcodeTearlaments || setcode == SetcodeKashtira)) continue;
            if (card.HasSetcode(setcode))
            {
                RecordEnemyDeckType(setcode, card.Id);
            }
        }
    }

    private void RecordEnemyDeckType(int setcode, int cardId)
    {
        HashSet<int> cardIds;
        if (!enemyDeckTypeRecord.TryGetValue(setcode, out cardIds))
        {
            cardIds = new HashSet<int>();
            enemyDeckTypeRecord.Add(setcode, cardIds);
        }
        cardIds.Add(cardId);
    }

    private bool EnemyDeckHasType(int setcode, int minimumCardIdCount = 1)
    {
        HashSet<int> cardIds;
        return enemyDeckTypeRecord.TryGetValue(setcode, out cardIds) && cardIds.Count >= minimumCardIdCount;
    }

    public override void OnSpSummoned()
    {
        // not special summoned by chain
        if (Duel.GetCurrentSolvingChainInfo() == null)
        {
            foreach (ClientCard card in Duel.LastSummonedCards)
            {
                if (card.Controller == 0 && card.IsCode(CardId.IceRyzeal, CardId.ThodeRyzeal, CardId.NodeRyzeal, CardId.ExRyzeal))
                {
                    spSummonedCardIdList.Add(card.GetOriginCode());
                }
            }
        }
        base.OnSpSummoned();
    }
}
