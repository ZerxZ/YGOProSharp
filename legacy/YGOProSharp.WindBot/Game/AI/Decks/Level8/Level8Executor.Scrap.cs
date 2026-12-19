namespace WindBot.Game.AI.Decks;

internal partial class Level8Executor
{
    private bool ScrapRecyclerSummonFirst()
    {
        return Bot.HasInDeck(CardId.ScrapGolem) && Bot.HasInDeck(CardId.MechaPhantomBeastOLion) && Bot.HasInDeck(CardId.JetSynchron);
    }

    private bool ScrapRecyclerEffect()
    {
        bool preferJet = BeastOLionUsed || !JetSynchronUsed && Bot.HasInMonstersZone(CardId.ScrapGolem);
        if (preferJet) AI.SelectCard(CardId.JetSynchron, CardId.MechaPhantomBeastOLion);
        else AI.SelectCard(CardId.MechaPhantomBeastOLion, CardId.JetSynchron);
        return true;
    }

    private bool MechaPhantomBeastOLionEffect()
    {
        if (ActivateDescription != -1) return !BeastOLionUsed;
        BeastOLionUsed = true;
        return true;
    }

    private bool ScrapWyvernSummon()
    {
        if (ScrapWyvernUsed || MaskedChameleonUsed || Bot.HasInMonstersZone(CardId.ScrapWyvern))
            return false;
        if (!Bot.HasInMonstersZone(new[] {
            CardId.ScrapBeast,
            CardId.ScrapGolem,
            CardId.ScrapRecycler,
        }) || !Bot.HasInMonstersZoneOrInGraveyard(CardId.ScrapRecycler))
            return false;

        AI.SelectMaterials(new[] {
            CardId.MechaPhantomBeastOLionToken,
            CardId.PhotonThrasher,
            CardId.Goblindbergh,
            CardId.AngelTrumpeter,
            CardId.PerformageTrickClown,
            CardId.WorldCarrotweightChampion,
            CardId.WhiteRoseDragon,
            CardId.ScrapBeast,
            CardId.ScrapGolem,
            CardId.ScrapRecycler
        });
        return true;
    }

    private bool ScrapWyvernEffect()
    {
        if (ActivateDescription != -1)
        {
            int[] targets = [CardId.ScrapRecycler, CardId.ScrapBeast, CardId.ScrapGolem, CardId.ScrapDragon];
            AI.SelectCard(targets);
            AI.SelectNextCard(targets);
            ScrapWyvernUsed = true;
            return true;
        }

        AI.SelectCard(CardId.ScrapGolem, CardId.ScrapBeast);
        if (Util.GetBestEnemyCard() is { } target) AI.SelectNextCard(target);
        else AI.SelectNextCard(CardId.CalledbyTheGrave, CardId.PhotonThrasher, CardId.PerformageTrickClown,
            CardId.MechaPhantomBeastOLionToken, CardId.WorldCarrotweightChampion, CardId.WhiteRoseDragon,
            CardId.Goblindbergh, CardId.AngelTrumpeter, CardId.ScrapWyvern);
        return true;
    }

    private bool ScrapGolemEffect()
    {
        if (Bot.GetMonstersInMainZone().Count == 5)
            return false;
        AI.SelectCard(CardId.ScrapRecycler);
        AI.SelectOption(0);
        return true;
    }

    private bool JetSynchronEffect()
    {
        if (!Bot.HasInMonstersZone(CardId.BlackRoseMoonlightDragon)
            && Bot.MonsterZone.GetMatchingCardsCount(card => card.IsFaceup() && card.Level >= 2 && card.Level <= 5) < 2)
            return false;
        JetSynchronUsed = true;
        AI.SelectCard(HandCosts);
        return true;
    }

    private bool ScrapGolemSummon()
    {
        return Bot.GetMonsterCount() <= 2 && Bot.HasInMonstersZoneOrInGraveyard(CardId.ScrapRecycler);
    }

    private bool ScrapDragonSummon() => Util.GetProblematicEnemyCard(3000) != null
        || Bot.HasInGraveyard(new[] { CardId.ScrapBeast, CardId.ScrapRecycler, CardId.ScrapGolem, CardId.ScrapWyvern });

    private bool ScrapDragonEffect()
    {
        var destroyCard = Util.GetProblematicEnemyCard(3000);
        if (destroyCard == null && Util.IsOneEnemyBetterThanValue(2799, false))
            destroyCard = Enemy.GetMonsters().Where(c => c.IsAttack()).MaxBy(c => c.Attack);
        if (destroyCard == null) return false;

        AI.SelectCard(new[] {
                CardId.CalledbyTheGrave,
                CardId.MechaPhantomBeastOLionToken,
                CardId.ScrapRecycler,
                CardId.WhiteRoseDragon,
                CardId.PhotonThrasher,
                CardId.Goblindbergh,
                CardId.WorldCarrotweightChampion,
                CardId.PerformageTrickClown,
                CardId.JetSynchron,
                CardId.MechaPhantomBeastOLion,
                CardId.AngelTrumpeter,
                CardId.RaidenHandofTheLightsworn,
                CardId.ScrapBeast,
                CardId.MaskedChameleon
            });
        AI.SelectNextCard(destroyCard);

        return true;
    }
}
