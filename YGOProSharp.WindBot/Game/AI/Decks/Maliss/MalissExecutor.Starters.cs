namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool GoldSarc_StartPiece()
    {
        if (CheckSpellWillBeNegate()) return false;
        if (enemyActivateLancea) { return false; }
        if (Bot.HasInHand(CardId.MalissP_Dormouse) || Bot.HasInHand(CardId.MalissP_WhiteRabbit)) { return false; }
        int pick = 0;
        if (!Bot.HasInMonstersZone(CardId.MalissP_Dormouse) && Bot.HasInDeck(CardId.MalissP_Dormouse) && !ssDormouse)
        { pick = CardId.MalissP_Dormouse; }
        else if (!Bot.HasInMonstersZone(CardId.MalissP_WhiteRabbit) && Bot.HasInDeck(CardId.MalissP_WhiteRabbit) && !ssWhiteRabbit)
        { pick = CardId.MalissP_WhiteRabbit; }
        else if (madeIt3 && !ssChessyCat)
        { pick = CardId.MalissP_ChessyCat; }
        else { return false; }
        if (pick == 0) return false;

        AI.SelectCard(pick);
        if (Card.Location == CardLocation.Hand)
        {
            SelectSTPlace(Card, true);
        }
        goldstart = true;
        return true;
    }

    private bool ExistsForUnderground(int id)
    {
        return Bot.HasInDeck(id)
            || Bot.HasInHand(id)
            || Bot.HasInGraveyard(id);
    }

    private bool Underground_ActivateStarter()
    {
        if (enemyActivateLancea) return false;
        if (Bot.GetMonsterCount() != 0) return false;
        if (step1Done) return false;

        int pick = 0;
        if (ExistsForUnderground(CardId.MalissP_Dormouse))
            pick = CardId.MalissP_Dormouse;
        else if (ExistsForUnderground(CardId.MalissP_WhiteRabbit))
            pick = CardId.MalissP_WhiteRabbit;
        else if (ExistsForUnderground(CardId.MalissP_ChessyCat))
            pick = CardId.MalissP_ChessyCat;

        if (pick == 0) return false;

        AI.SelectYesNo(true);
        AI.SelectCard(pick);
        ActiveUnderground = true;
        undergroundstart = true;
        return true;
    }

    private bool Terra_GrabUnderground()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (CheckSpellWillBeNegate()) return false;
        if (ActiveUnderground) return false;
        if (Bot.HasInHand(CardId.MalissInUnderground) || Bot.HasInSpellZone(CardId.MalissInUnderground))
            return false;
        AI.SelectCard(CardId.MalissInUnderground);
        if (Card.Location == CardLocation.Hand)
        {
            SelectSTPlace(Card, true);
        }
        return true;
    }

    private bool HaveBackupOrWizardInHand()
    {
        return Bot.HasInHand(CardId.BackupIgnister) || Bot.HasInHand(CardId.WizardIgnister);
    }

    private bool HaveMHInHand()
    {
        return Bot.HasInHand(CardId.MalissP_MarchHare);
    }

    private bool IsMalissBody(ClientCard c)
    {
        return c != null && c.IsFaceup() && c.HasSetcode(SetcodeMaliss)
                           && c.IsCode(CardId.MalissP_Dormouse,
                                       CardId.MalissP_WhiteRabbit,
                                       CardId.MalissP_ChessyCat,
                                       CardId.MalissP_MarchHare);
    }

    private bool Emergency_NormalCat()
    {
        if (Bot.GetMonsterCount() != 0) return false;
        if (usedNormalSummon) return false;
        if (Bot.HasInHand(CardId.MalissP_Dormouse) || Bot.HasInHand(CardId.MalissP_WhiteRabbit) ||
            Bot.HasInHand(CardId.MalissInUnderground) || Bot.HasInHand(CardId.TERRAFORMING) ||
            Bot.HasInHand(CardId.GoldSarcophagus)) return false;
        if (!HaveMHInHand())
        {
            return false;
        }

        usedNormalSummon = true;
        return true;
    }

    private bool OneBody_Link1_Linguriboh()
    {
        if (!HaveBackupOrWizardInHand()) return false;
        if (Bot.HasInMonstersZone(CardId.Linguriboh)) return false;
        if (Bot.GetMonsterCount() != 1) return false;
        return true;
    }

    private bool OneBody_Link1_Almiraj()
    {
        if (!HaveBackupOrWizardInHand()) return false;
        if (Bot.HasInMonstersZone(CardId.SALAMANGREAT_ALMIRAJ)) return false;
        if (Bot.GetMonsterCount() != 1) return false;
        return true;
    }

    private bool OneBody_Backup_SS()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        bool haveLinkAnchor = Bot.HasInMonstersZone(CardId.Linguriboh) || Bot.HasInMonstersZone(CardId.SplashMage);
        if (!haveLinkAnchor) return false;
        if (Card.Location != CardLocation.Hand) return false;

        avoidLinkedZones = true;
        return true;
    }

    private bool OneBody_Backup_SearchWizard()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!Card.IsCode(CardId.BackupIgnister)) return false;

        if (Bot.Hand.Count == 0) return false;

        bool haveWizard = Bot.HasInHand(CardId.WizardIgnister);

        int searchId = 0;
        if (haveWizard && Bot.HasInDeck(CardId.MalissP_MarchHare) && Bot.Hand.Count > 0)
            searchId = CardId.MalissP_MarchHare;
        else if (Bot.HasInDeck(CardId.MalissP_Dormouse) && nsplan && Bot.HasInMonstersZone(CardId.SALAMANGREAT_ALMIRAJ))
            searchId = CardId.MalissP_Dormouse;
        else if (Bot.HasInDeck(CardId.MalissP_WhiteRabbit) && nsBackupplan)
            searchId = CardId.MalissP_WhiteRabbit;
        else if (!haveWizard && Bot.HasInDeck(CardId.WizardIgnister) && Bot.Hand.Count > 0)
            searchId = CardId.WizardIgnister;
        else if (Bot.HasInDeck(CardId.MalissP_WhiteRabbit))
            searchId = CardId.MalissP_WhiteRabbit;
        else
            return false;

        AI.SelectCard(searchId);

        var hand = Bot.Hand.Where(h => h != null).ToList();
        var candidates = hand.Where(h => h.Id != CardId.WizardIgnister).ToList();
        var discards = new List<ClientCard>(hand.Count);
        if (searchId == CardId.MalissP_Dormouse)
        {
            discards.AddRange(candidates.Where(c => c.Id == CardId.MalissP_Dormouse));
        }
        Func<IEnumerable<ClientCard>> OthersExcludingTarget = () =>
        {
            if (searchId == CardId.MalissP_MarchHare)
                return candidates.Where(c => c.Id != CardId.MalissP_MarchHare);
            return candidates;
        };
        var othersExcludingTarget = OthersExcludingTarget().ToList();
        var dupGroups = othersExcludingTarget.GroupBy(c => c.Id)
                                             .Where(g => g.Count() >= 2);

        discards.AddRange(dupGroups.SelectMany(g => g));

        int[] lowValueSinglesOrder = {  CardId.NibiruThePrimalBeing,
                                        CardId.Lancea,
                                        CardId.TERRAFORMING,
                                        CardId.GoldSarcophagus
                                     };

        foreach (var id in lowValueSinglesOrder)
        {
            discards.AddRange(othersExcludingTarget
                .Where(c => c.Id == id && dupGroups.All(g => g.Key != id)));
        }

        var already = new HashSet<ClientCard>(discards);
        discards.AddRange(othersExcludingTarget.Where(c => !already.Contains(c)));

        discards = discards.Where(c => c != null).Distinct().ToList();

        if (searchId == CardId.MalissP_Dormouse)
        {
            AI.SelectNextCard(searchId);
        }
        if (searchId == CardId.MalissP_WhiteRabbit)
        {
            AI.SelectNextCard(searchId);
        }
        else if (discards != null)
        {
            AI.SelectNextCard(discards);
        }
        else
        {
            return false;
        }

        avoidLinkedZones = true;
        if (Bot.HasInMonstersZone(CardId.Linguriboh)) blockWicckid = true;
        return true;
    }

    private bool OneBody_Wizard_SS()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!Bot.HasInMonstersZone(CardId.Linguriboh) && !Bot.HasInMonstersZone(CardId.SALAMANGREAT_ALMIRAJ)) return false;
        if (Card.Location != CardLocation.Hand) return false;

        var revive = PickGYCybersePriority();
        if (revive == null) return false;

        avoidLinkedZones = true;
        blockWicckid = true;

        AI.SelectCard(revive);
        return true;
    }

    private ClientCard PickGYCybersePriority()
    {
        var m = PickGYMalissPriority();
        if (m != null) return m;

        var list = Bot.Graveyard.GetMatchingCards(c =>
            c != null && c.IsMonster() && c.HasRace(CardRace.Cyberse) && c.Level <= 4).ToList();
        return list.FirstOrDefault();
    }

    private ClientCard PickGYMalissPriority()
    {
        int[] pref = {
                        CardId.MalissP_Dormouse,
                        CardId.MalissP_WhiteRabbit,
                        CardId.MalissP_ChessyCat,
                        CardId.MalissP_MarchHare
                    };
        foreach (var id in pref)
        {
            var c = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(id) && g.IsMonster());
            if (c != null) return c;
        }
        return null;
    }
}
