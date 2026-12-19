namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool HaveUG() => Bot.HasInHand(CardId.MalissInUnderground) || Bot.HasInSpellZone(CardId.MalissInUnderground);

    private bool HasSelfSSAvailable(int id)
    {
        if (id == CardId.MalissP_Dormouse) return !ssDormouse;
        if (id == CardId.MalissP_WhiteRabbit) return !ssWhiteRabbit;
        if (id == CardId.MalissP_ChessyCat) return !ssChessyCat;
        if (id == CardId.MalissP_MarchHare) return !ActiveMarchHare;
        return true;
    }

    private int PickUG_DHG_DormouseFirst()
    {
        int[] pref = {
                        CardId.MalissP_Dormouse,
                        CardId.MalissP_WhiteRabbit,
                        CardId.MalissP_ChessyCat,
                        CardId.MalissP_MarchHare
                    };

        foreach (var id in pref)
        {
            if (!HasSelfSSAvailable(id)) continue;
            if (ExistsForUnderground(id))
                return id;
        }
        return 0;
    }

    private bool Flow3_UnderGround_Available_SSAnyPawn()
    {
        if (!step2Done) return false;
        if (!HaveUG()) return false;
        if (Card.Id != CardId.MalissInUnderground) return false;
        if (resultSuccessFlag) return false;
        if (GetMMZCount() >= 5)
        {
            AI.SelectYesNo(false);
            return true;
        }
        if (enemyActivateLancea)
        {
            AI.SelectYesNo(false);
            return true;
        }

        int pick = 0;

        if (Bot.HasInDeck(CardId.MalissInTheMirror) && nsplan)
        {
            pick = CardId.MalissInTheMirror;
        }
        else if (Bot.HasInDeck(CardId.MalissInTheMirror) && NSDorMouse)
        {
            pick = CardId.MalissInTheMirror;
        }
        else
        {
            pick = PickUG_DHG_DormouseFirst();
        }

        if (pick == 0)
        {
            AI.SelectYesNo(false);
            return true;
        }

        AI.SelectYesNo(true);
        AI.SelectCard(pick);
        resultSuccessFlag = true;
        return true;
    }

    private bool Mirror_Banish()
    {
        if (DescIs(CardId.MalissInTheMirror, 1))
        {
            var gy = PickMirrorGYTargetForSearch();
            if (gy == null) return false;

            AI.SelectCard(gy);

            var wants = Mirror_SearchOrderForType(false, gy.IsMonster());
            AI.SelectNextCard(wants);
            return true;
        }

        if (CheckSpellWillBeNegate()) return false;
        if (CheckWhetherNegated()) return false;
        var cost = PickMirrorCostCandidate();
        if (cost == null) return false;
        foreach (ClientCard m in Enemy.GetMonsters())
        {
            if (m.IsMonsterShouldBeDisabledBeforeItUseEffect() && !m.IsDisabled() && Duel.LastChainPlayer != 0)
            {
                if (Card.Location == CardLocation.Hand)
                {
                    SelectSTPlace(Card, true);
                }
                AI.SelectCard(m);
                AI.SelectNextCard(cost);
                return true;
            }
        }
        ClientCard LastChainCard = Util.GetLastChainCard();
        if ((LastChainCard == null || LastChainCard.Controller != 1 || LastChainCard.Location != CardLocation.MonsterZone
            || LastChainCard.IsDisabled() || LastChainCard.IsShouldNotBeTarget() || LastChainCard.IsShouldNotBeSpellTrapTarget()))
            return false;

        if (Card.Location == CardLocation.Hand)
        {
            SelectSTPlace(Card, true);
        }
        if (LastChainCard != null) AI.SelectCard(LastChainCard);
        else
        {
            List<ClientCard> enemyMonsters = Enemy.GetMonsters();
            enemyMonsters.Sort(CardContainer.CompareCardAttack);
            enemyMonsters.Reverse();
            foreach (ClientCard card in enemyMonsters)
            {
                if (card.IsFaceup() && !card.IsShouldNotBeTarget() && !card.IsShouldNotBeSpellTrapTarget())
                {
                    AI.SelectCard(card);
                }
            }
        }
        AI.SelectNextCard(cost);
        return true;
    }

    private bool Flow3_Link_Accesscode()
    {
        if (Bot.HasInExtra(CardId.AlliedCodeTalkerIgnister)) return false;
        if (BlockAccesscodeOnT1()) return false;

        var avoid = new[] { CardId.AlliedCodeTalkerIgnister, CardId.FirewallDragon };

        var mats = PickLinkMatsMinCount(
                                            targetLink: 4,
                                            isEligible: m => m.HasType(CardType.Effect),
                                            minCount: 2,
                                            maxCount: 4,
                                            avoidIds: avoid
                                        );

        if (mats.Count < 2) return false;
        AI.SelectMaterials(mats);
        return true;
    }

    private bool Flow3_BackupIgnister_AfterMakeIt3()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!madeIt3) return false;
        if (Card.Location != CardLocation.Hand) return false;

        avoidLinkedZones = true;
        return true;
    }

    private bool Flow3_WizardIgnister_AfterMakeIt3()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!madeIt3) return false;
        if (Card.Location != CardLocation.Hand) return false;

        var revive = PickGYMalissPriority();
        if (revive == null) return false;

        avoidLinkedZones = true;
        AI.SelectCard(revive);
        return true;
    }
}
