namespace WindBot.Game.AI.Decks;

internal partial class DragunExecutor
{
    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var chain = Duel.GetCurrentSolvingChainInfo();
        if (hint != HintMsg.AddToHand || chain?.ActivatePlayer != 0 || !chain.IsActivateCode(CardId.Sangan))
            return base.OnSelectCard(cards, min, max, hint, cancelable);

        var targets = Util.SelectPreferredCards(SanganPriority().Distinct().ToList(), cards, min, max);
        return Util.CheckSelectCount(targets, cards, min, max);
    }

    private IEnumerable<int> SanganPriority()
    {
        if (Bot.HasInMonstersZone(CardId.SalamangreatAlmiraj) && !Bot.HasInHand(CardId.CrusadiaArboria))
            yield return CardId.CrusadiaArboria;
        if (!Bot.HasInHand(CardId.MaxxC)) yield return CardId.MaxxC;
        if (!Bot.HasInHand(CardId.AshBlossomJoyousSpring)) yield return CardId.AshBlossomJoyousSpring;
        if (!Bot.HasInHand(CardId.MagiciansSouls)) yield return CardId.MagiciansSouls;
        if (!Bot.HasInHand(CardId.CrusadiaArboria)) yield return CardId.CrusadiaArboria;
        yield return CardId.AshBlossomJoyousSpring;
        yield return CardId.MaxxC;
        yield return CardId.CrusadiaArboria;
    }

    private bool TourGuideFromTheUnderworldSummon()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (!Bot.HasInDeck(CardId.TourGuideFromTheUnderworld) && !Bot.HasInDeck(CardId.Sangan))
            return false;
        return true;
    }

    private bool TourGuideFromTheUnderworldEffect()
    {
        AI.SelectCard(CardId.Sangan);
        return true;
    }

    private bool SanganSummon()
    {
        return true;
    }

    private bool NeedMonster()
    {
        if (!NeedsVerte() || Bot.GetMonsterCount() >= 2) return false;
        if (Bot.GetMonsters().Any(c => c.Level >= 8)) return false;
        return Bot.GetMonsterCount() != 0 || Bot.Hand.Any(c => c.IsMonster() && c.Level <= 4);
    }

    private bool InstantFusionEffect()
    {
        if (Bot.LifePoints <= 1000) return false;
        if (!NeedMonster())
            return false;

        if (Enemy.GetMonsterCount() > 0)
            AI.SelectCard(CardId.ThousandEyesRestrict);
        else
            AI.SelectCard(CardId.SeaMonsterofTheseus);
        return true;
    }

    private bool SummonForMaterial() => NeedsVerte()
        && (Bot.MonsterZone.GetMatchingCardsCount(card => (card.HasType(CardType.Effect) || card.IsTuner()) && card.Level < 8) == 1
            || Bot.HasInHand(CardId.MagiciansSouls));

    private bool MagiciansSoulsEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if (RedEyesFusionUsed || Bot.GetMonsterCount() >= 2) return false;
            AI.SelectOption(1);
            AI.SelectYesNo(true);
            return true;
        }

        int[] costs = [CardId.RedEyesInsight, CardId.RedEyesFusion];
        if (!Bot.HasInHand(costs)) return false;
        AI.SelectCard(costs);
        return true;
    }

    private bool FoolishBurialEffect()
    {
        if (RedEyesFusionUsed) return false;
        if (Bot.HasInHand(CardId.MagicalizedFusion) && SendMissingFusionMaterial()) return true;
        if (!NeedMonster()) return false;
        AI.SelectCard(CardId.MechaPhantomBeastOLion);
        return true;
    }

    private bool SendMissingFusionMaterial()
    {
        bool hasMagician = Bot.HasInGraveyard(CardId.DarkMagician);
        if (hasMagician == HasDragonInGraveyard()) return false;
        if (hasMagician) AI.SelectCard(CardId.RedEyesWyvern, CardId.RedEyesBDragon);
        else AI.SelectCard(CardId.DarkMagician);
        return true;
    }

    private bool MonsterRebornEffect()
    {
        if (Bot.HasInGraveyard(CardId.DragunofRedEyes))
            AI.SelectCard(CardId.DragunofRedEyes);
        else if (NeedMonster())
            AI.SelectCard(CardId.PredaplantVerteAnaconda, CardId.Sangan, CardId.ThousandEyesRestrict,
                CardId.MechaPhantomBeastOLion, CardId.CrusadiaArboria, CardId.AshBlossomJoyousSpring);
        else
            return false;
        return true;
    }

    private bool MechaPhantomBeastOLionEffect()
    {
        if (ActivateDescription != -1) return !BeastOLionUsed;
        BeastOLionUsed = true;
        return true;
    }
}
