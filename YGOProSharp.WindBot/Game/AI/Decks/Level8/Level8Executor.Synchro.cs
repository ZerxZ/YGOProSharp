namespace WindBot.Game.AI.Decks;

internal partial class Level8Executor
{
    private bool BorreloadSavageDragonSummon() => Bot.HasInGraveyard(new[]
    {
        CardId.ScrapWyvern, CardId.CrystronNeedlefiber, CardId.MekkKnightCrusadiaAstram
    });

    private bool BorreloadSavageDragonEffect()
    {
        if (ActivateDescription == -1)
            AI.SelectCard(CardId.MekkKnightCrusadiaAstram, CardId.CrystronNeedlefiber, CardId.ScrapWyvern);
        return true;
    }

    private bool CrystalWingSynchroDragonEffect()
    {
        return Duel.LastChainPlayer != 0;
    }

    private bool PSYFramelordOmegaEffect()
    {
        if (Card.Location == CardLocation.Grave) return false;
        if (Duel.Player == 0) return DefaultOnBecomeTarget();
        if (Duel.Phase != DuelPhase.Standby)
            return Enemy.MonsterZone.GetMatchingCards(card => card.IsAttack()).Sum(card => card.Attack) < Bot.LifePoints;

        if (Bot.HasInBanished(CardId.JetSynchron) && !Bot.HasInGraveyard(CardId.JetSynchron))
            AI.SelectCard(CardId.JetSynchron);
        else if (Bot.HasInBanished(CardId.CrystronNeedlefiber))
            AI.SelectCard(CardId.CrystronNeedlefiber);
        else
            return false;
        return true;
    }

    private bool CoralDragonEffect()
    {
        if (Card.Location == CardLocation.Grave)
            return true;

        ClientCard target = Util.GetProblematicEnemyCard(canBeTarget: true);
        if (target != null)
        {
            AI.SelectCard(HandCosts);
            AI.SelectNextCard(target);
            return true;
        }
        return false;
    }

    private bool ShootingRiserDragonSummon()
    {
        return Bot.MonsterZone.GetMatchingCardsCount(card => card.IsFaceup() && !card.IsTuner()) >= 2;
    }

    private bool ShootingRiserDragonEffect()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.ShootingRiserDragon, 0))
            return AdjustRiserLevel();

        if (Duel.LastChainPlayer == 0) return false;
        AI.SelectCard(CardId.BlackRoseMoonlightDragon, CardId.PSYFramelordOmega, CardId.ScrapDragon);
        return true;
    }

    private bool AdjustRiserLevel()
    {
        // 七星的流星登龙以送墓怪兽的等级降星，依场上非调整等级凑出八星。
        bool HasPartner(int level) => Bot.MonsterZone.IsExistingMatchingCard(
            c => c.Level == level && c.IsFaceup() && !c.IsTuner());

        if (HasPartner(3) && Bot.HasInDeck(CardId.MechaPhantomBeastOLion))
            AI.SelectCard(CardId.MechaPhantomBeastOLion);
        else if (HasPartner(4))
            AI.SelectCard(CardId.ScrapRecycler, CardId.RedRoseDragon);
        else if (HasPartner(5))
            AI.SelectCard(CardId.ScrapBeast, CardId.PhotonThrasher, CardId.Goblindbergh,
                CardId.WorldCarrotweightChampion, CardId.WhiteRoseDragon, CardId.RaidenHandofTheLightsworn,
                CardId.AngelTrumpeter, CardId.PerformageTrickClown, CardId.MaskedChameleon);
        else
            return FoolishBurialEffect();
        return true;
    }
}
