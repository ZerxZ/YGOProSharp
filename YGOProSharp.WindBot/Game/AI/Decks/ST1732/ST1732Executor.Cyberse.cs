namespace WindBot.Game.AI.Decks;

public partial class ST1732Executor
{
    private bool LinkslayerEffect()
    {
        var targets = Enemy.GetSpells();
        if (targets.Count == 0)
            return false;
        AI.SelectCard(CardId.DualAssembloom, CardId.Bitron, CardId.Digitron, CardId.RecodedAlive);
        AI.SelectNextCard(targets);
        return true;
    }

    private bool BacklinkerEffect()
    {
        return (Bot.MonsterZone[5] == null) && (Bot.MonsterZone[6] == null);
    }

    private bool BootStagguardEffect()
    {
        if (Card.Location != CardLocation.Hand)
            AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool BalancerLordSummon()
    {
        return !BalancerLordUsed;
    }

    private bool BalancerLordEffect()
    {
        if (Card.Location == CardLocation.Removed)
            return true;
        if (BalancerLordUsed || Bot.LifePoints <= 1000)
            return false;
        int[] extraSummons = [CardId.Draconnet, CardId.Kleinant, CardId.BalancerLord,
            CardId.ROMCloudia, CardId.RAMClouder, CardId.DotScaper];
        if (!Bot.HasInHand(extraSummons))
            return false;
        BalancerLordUsed = true;
        return true;
    }

    private static readonly int[] RomRecovery =
    [
        CardId.BootStagguard, CardId.BalancerLord, CardId.Kleinant, CardId.Linkslayer, CardId.Draconnet, CardId.RAMClouder
    ];

    private bool ROMCloudiaSummon() => Bot.HasInGraveyard(RomRecovery);

    private bool ROMCloudiaEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
            AI.SelectCard(RomRecovery);
        else
            AI.SelectCard(CardId.BalancerLord, CardId.Kleinant, CardId.RAMClouder, CardId.DotScaper);
        return true;
    }

    private bool DraconnetSummon()
    {
        return Bot.HasInDeck(CardId.Digitron, CardId.Bitron);
    }

    private bool DraconnetEffect()
    {
        AI.SelectCard(CardId.Bitron);
        return true;
    }

    private bool KleinantEffect()
    {
        // 同名卡可以同时出现在手牌与场上，优先保留场上的素材。
        var hand = new[] { CardId.DualAssembloom, CardId.Bitron, CardId.Digitron, CardId.DotScaper };
        var field = new[] { CardId.StagToken, CardId.Bitron, CardId.Digitron, CardId.DotScaper };
        var target = RankMaterialsByCode(hand, Bot.Hand).FirstOrDefault()
            ?? RankMaterialsByCode(field, Bot.GetMonsters()).FirstOrDefault();
        return SelectTarget(target);
    }

    private bool RAMClouderEffect()
    {
        AI.SelectCard(
            CardId.StagToken,
            CardId.Bitron,
            CardId.Digitron,
            CardId.DotScaper,
            CardId.Draconnet,
            CardId.Backlinker,
            CardId.RAMClouder
            );
        AI.SelectNextCard(RevivalPriority);
        return true;
    }

    private bool DotScaperEffect()
    {
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool LinkSummon()
    {
        return (Util.IsTurn1OrMain2() || Util.IsOneEnemyBetter())
            && Util.GetBestAttack(Bot) < Card.Attack;
    }
}
