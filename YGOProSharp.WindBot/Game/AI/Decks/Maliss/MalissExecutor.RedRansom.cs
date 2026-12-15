namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool TwoCC_NormalSummon()
    {
        if (usedNormalSummon) return false;
        if (Bot.GetMonsterCount() != 0) return false;

        bool haveOtherStarter =
            Bot.HasInHand(CardId.MalissP_Dormouse) ||
            Bot.HasInHand(CardId.MalissP_WhiteRabbit) ||
            Bot.HasInHand(CardId.GoldSarcophagus) ||
            Bot.HasInHand(CardId.MalissInUnderground);

        if (haveOtherStarter) return false;

        if (Bot.Hand.GetMatchingCards(c => c != null && c.IsCode(CardId.MalissP_ChessyCat)).Count >= 2)
        {
            usedNormalSummon = true;
            return true;
        }
        return false;
    }

    private bool IsMalissCost(ClientCard card)
    {
        if (card == null) return false;

        if (card.IsCode(CardId.MalissP_ChessyCat))
            return true;
        if (card.IsCode(CardId.MalissP_WhiteRabbit) && NSDorMouse && !ssWhiteRabbit)
            return true;
        if (card.IsCode(CardId.MalissP_WhiteRabbit) && ssWhiteRabbit)
            return true;
        if (card.IsCode(CardId.MalissP_Dormouse) && ssDormouse)
            return true;
        if (card.IsCode(CardId.MalissP_MarchHare) && ActiveMarchHare)
            return true;

        return false;
    }

    private bool IsMalissCost2(ClientCard card)
    {
        if (card == null) return false;

        return
            card.IsCode(CardId.MalissP_ChessyCat) ||
            card.IsCode(CardId.MalissP_WhiteRabbit) ||
            card.IsCode(CardId.MalissP_MarchHare) ||
            card.IsCode(CardId.MalissInUnderground);
    }

    private bool AnyDraw()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Id != CardId.MalissP_ChessyCat) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (CheckWhetherNegated()) return false;

        ClientCard target = null;

        target = Bot.Hand.FirstOrDefault(c => c != null && c.IsCode(CardId.MalissInTheMirror));
        if (target == null)
        {
            target = Bot.Hand.FirstOrDefault(IsMalissCost);
        }
        if (target == null)
        {
            var malissDupGroup = Bot.Hand
                .Where(IsMalissCost2)
                .GroupBy(c => c.Id)
                .FirstOrDefault(g => g.Count() >= 2);

            if (malissDupGroup != null)
            {
                target = malissDupGroup.First();
            }
        }
        if (target == null)
        {
            return false;
        }
        AI.SelectCard(target);
        return true;
    }

    private int PickTB11CostCandidateId()
    {
        var field = Bot.GetMonsters()
            .Where(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeMaliss))
            .ToList();

        field = field.Where(c =>
            !(c.IsCode(CardId.MalissP_WhiteRabbit) && ssWhiteRabbit) &&
            !(c.IsCode(CardId.MalissP_ChessyCat) && ssChessyCat) &&
            !(c.IsCode(CardId.MalissP_MarchHare) && ssMarchHare) &&
            !(c.IsCode(CardId.MalissP_Dormouse) && ssDormouse) &&
            !(c.IsCode(CardId.MalissQ_RedRansom) && ssRRThisTurn) &&
            !(c.IsCode(CardId.MalissQ_WhiteBinder) && ssWBThisTurn) &&
            !(c.IsCode(CardId.MalissQ_HeartsCrypter) && ssHCThisTurn)
        ).ToList();

        int[] pref = {
                            CardId.MalissP_WhiteRabbit,
                            CardId.MalissP_ChessyCat,
                            CardId.MalissP_MarchHare,
                            CardId.MalissP_Dormouse,
                            CardId.MalissQ_RedRansom,
                            CardId.MalissQ_WhiteBinder,
                            CardId.MalissQ_HeartsCrypter
                        };
        foreach (var id in pref)
            if (field.Any(c => c.IsCode(id))) return id;

        return 0;
    }

    private int PickPFromGYForSplash()
    {
        if (enemyActivateLancea)
        {
            int[] pref2 = {
                        CardId.MalissP_Dormouse,
                        CardId.MalissP_WhiteRabbit,
                        CardId.MalissP_ChessyCat,
                        CardId.MalissP_MarchHare,
                        CardId.BackupIgnister,
                        CardId.WizardIgnister
                    };
            foreach (var id in pref2)
                if (Bot.HasInGraveyard(id)) return id;
        }
        int[] pref = {
                        CardId.MalissP_Dormouse,
                        CardId.MalissP_WhiteRabbit,
                        CardId.MalissP_ChessyCat,
                        CardId.MalissP_MarchHare
                    };
        foreach (var id in pref)
            if (Bot.HasInGraveyard(id)) return id;
        return 0;
    }

    private bool HaveUndergroundOnHandOrField()
    {
        return Bot.HasInHand(CardId.MalissInUnderground) || Bot.HasInSpellZone(CardId.MalissInUnderground);
    }

    private bool ShouldSearchUnderground()
    {
        if (ActiveUnderground) return false;
        if (HaveUndergroundOnHandOrField()) return false;
        return Bot.HasInDeck(CardId.MalissInUnderground);
    }

    private bool Step2_RedRansom_Search()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        int chooseId = 0;
        bool shouldUG = ShouldSearchUnderground();
        if (shouldUG)
        {
            chooseId = CardId.MalissInUnderground;
        }
        else if (Bot.HasInDeck(CardId.MalissInTheMirror))
        {
            chooseId = CardId.MalissInTheMirror;
        }
        if (chooseId == 0) return false;

        //AI.SelectCard(chooseId); go to onselectcard
        step2Done = true;
        avoidLinkedZones = false;
        return true;
    }

    private List<ClientCard> PickMaterialsForRedRansom()
    {
        var splash = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.SplashMage));
        if (splash == null) return new List<ClientCard>();

        ClientCard revived = null;
        if (lastRevivedIdBySplash != 0)
            revived = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(lastRevivedIdBySplash));

        if (revived == null)
            revived = Bot.MonsterZone.FirstOrDefault(c =>
                c != null && c.IsFaceup() && c.HasSetcode(0x1bf) && c != splash && !c.HasType(CardType.Link));

        if (revived == null) return new List<ClientCard>();
        return new List<ClientCard> { splash, revived };
    }

    private bool Step2_SplashMage_ReviveP()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (step2Done) return false;

        if (!Bot.HasInMonstersZone(CardId.SplashMage)) return false;

        int pick = PickPFromGYForSplash();
        if (pick == 0) return false;

        AI.SelectCard(pick);
        lastRevivedIdBySplash = pick;
        return true;
    }

    private bool Step2N_SplashMage_ReviveP()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!Bot.HasInMonstersZone(CardId.SplashMage)) return false;

        int pick = PickPFromGYForSplash();
        if (pick == 0) return false;

        AI.SelectCard(pick);
        lastRevivedIdBySplash = pick;
        return true;
    }

    private bool Step2_LinkSummon_RedRansom()
    {
        if (step2Done) return false;

        var mats = PickMaterialsForRedRansom();
        if (mats.Count != 2) return false;

        if (Util.GetBotAvailZonesFromExtraDeck(mats) == 0) return false;

        AI.SelectMaterials(mats);
        madeIt3 = true;
        return true;
    }

    private bool Step2N_LinkSummon_WB()
    {
        var mats = PickMaterialsForRedRansom();
        if (mats.Count != 2) return false;

        if (Util.GetBotAvailZonesFromExtraDeck(mats) == 0) return false;

        AI.SelectMaterials(mats);
        return true;
    }

    private bool Step2N_LinkSummon_RedRansom()
    {
        if (!Bot.HasInMonstersZone(CardId.MalissP_MarchHare) || Bot.GetMonsterCount() < 3)
        {
            return false;
        }
        madeIt3 = true;
        return true;
    }

    private bool Step2_Fallback_Wizard_AfterSplashNegated()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!splashNegatedThisTurn) return false;
        if (Card.Location != CardLocation.Hand) return false;

        var revive = PickGYMalissPriority();
        if (revive == null) return false;

        avoidLinkedZones = true;
        blockWicckid = true;
        AI.SelectCard(revive);
        return true;
    }

    private bool Step2_Fallback_Backup_AfterSplashNegated()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!splashNegatedThisTurn) return false;
        if (Card.Location != CardLocation.Hand) return false;

        if (GetMMZCount() >= 5) return false;

        int want = !Bot.HasInHand(CardId.WizardIgnister) && Bot.HasInDeck(CardId.WizardIgnister)
                   ? CardId.WizardIgnister
                   : (Bot.HasInDeck(CardId.MalissP_MarchHare) ? CardId.MalissP_MarchHare : 0);
        if (want == 0) return false;

        AI.SelectCard(want);

        var discard = Bot.Hand.FirstOrDefault(h => h != null && h.Id != CardId.WizardIgnister && h != Card);
        if (discard != null) AI.SelectNextCard(discard);

        avoidLinkedZones = true;
        blockWicckid = true;
        return true;
    }
}
