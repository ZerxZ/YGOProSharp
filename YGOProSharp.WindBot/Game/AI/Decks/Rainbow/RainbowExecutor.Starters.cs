namespace WindBot.Game.AI.Decks;

internal partial class RainbowExecutor
{
    private bool NormalSummoned = false;

    public override void OnNewTurn()
    {
        NormalSummoned = false;
        base.OnNewTurn();
    }

    public override void OnSummoning()
    {
        if (Duel.LastSummonPlayer == 0) NormalSummoned = true;
        base.OnSummoning();
    }

    private bool UnexpectedDaiEffect()
    {
        if (Bot.HasInHand(CardId.RescueRabbit) || NormalSummoned)
            AI.SelectCard(CardId.MysteryShellDragon, CardId.PhantomGryphon, CardId.MegalosmasherX);
        else if (Util.IsTurn1OrMain2())
            MatchMonsterInHand(CardId.MysteryShellDragon, CardId.MegalosmasherX, CardId.AngelTrumpeter);
        else if (!MatchMonsterInHand(CardId.MegalosmasherX, CardId.MasterPendulumTheDracoslayer, CardId.PhantomGryphon)
            && Bot.HasInHand(CardId.AngelTrumpeter))
            AI.SelectCard(CardId.MetalfoesGoldriver, CardId.MasterPendulumTheDracoslayer);
        return true;
    }

    private bool MatchMonsterInHand(params int[] priority)
    {
        int match = priority.FirstOrDefault(Bot.HasInHand);
        if (match == 0) return false;
        AI.SelectCard(match);
        return true;
    }

    private bool RescueRabbitSummon()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Util.GetBotAvailZonesFromExtraDeck() > 0
            || !Enemy.MonsterZone.IsExistingMatchingCard(card => card.GetDefensePower() >= 1900)
            || Enemy.MonsterZone.GetMatchingCardsCount(card => card.GetDefensePower() < 1900) > Bot.MonsterZone.GetMatchingCardsCount(card => card.Attack >= 1900);
    }

    private bool RescueRabbitEffect()
    {
        if (Util.IsTurn1OrMain2())
        {
            AI.SelectCard(
                CardId.MegalosmasherX,
                CardId.MysteryShellDragon
                );
        }
        else
        {
            AI.SelectCard(
                CardId.MasterPendulumTheDracoslayer,
                CardId.PhantomGryphon,
                CardId.MegalosmasherX,
                CardId.MetalfoesGoldriver,
                CardId.AngelTrumpeter
                );
        }
        return true;
    }

    private bool MysteryShellDragonSummon() => Bot.HasInMonstersZone(CardId.MysteryShellDragon);
    private bool PhantomGryphonSummon() => Bot.HasInMonstersZone(CardId.PhantomGryphon);
    private bool MasterPendulumTheDracoslayerSummon() => Bot.HasInMonstersZone(CardId.MasterPendulumTheDracoslayer);
    private bool AngelTrumpeterSummon() => Bot.HasInMonstersZone(CardId.AngelTrumpeter);
    private bool MetalfoesGoldriverSummon() => Bot.HasInMonstersZone(CardId.MetalfoesGoldriver);
    private bool MegalosmasherXSummon() => Bot.HasInMonstersZone(CardId.MegalosmasherX);

    private bool NormalSummon()
    {
        return Card.Id != CardId.RescueRabbit;
    }
}
