namespace WindBot.Game.AI.Decks;

public partial class GrenMajuThunderBoarderExecutor
{
    private bool InspectBoardersummon() =>
        PreferOuterMonsterZone();
    private bool GrenMajuDaEizosummon() =>
        Duel.Turn > 1 && Bot.Banished.Count >= 6 && PreferOuterMonsterZone();
    private bool ThunderKingRaiOhsummon() =>
        PreferOuterMonsterZone();

    private bool ThunderKingRaiOheff()
    {
        if (DefaultOnlyHorusSpSummoning()) return false;
        if (Duel.SummoningCards.Count > 0)
        {
            foreach (ClientCard m in Duel.SummoningCards)
            {
                if (m.Attack >= 1900)
                    return true;
            }
        }
        return false;
    }

    private bool EaterOfMillionssp()
    {
        if (Bot.HasInMonstersZone(CardId.InspectBoarder) && !eater_eff) return false;
        if (!CanSummonEaterOfMillions(CardId.KnightmareGryphon)) return false;
        var cost = Bot.ExtraDeck.Concat(Bot.GetSpells()).Take(5).ToList();
        if (cost.Count < 5) return false;

        AI.SelectPosition(CardPosition.FaceUpAttack);
        AI.SelectMaterials(cost, HintMsg.Remove);
        return PreferOuterMonsterZone();
    }

    private bool EaterOfMillionseff() =>
        BanishBattleOpponent();

    private bool WakingTheDragoneff()
    {
        AI.SelectCard(new[] { CardId.RaidraptorUltimateFalcon });
        return true;
    }

    private bool MetalSnakesp()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == Util.GetStringId(CardId.MetalSnake, 0) && !Bot.HasInMonstersZone(CardId.MetalSnake))
        {
            if (Duel.Player == 1 && Duel.Phase >= DuelPhase.BattleStart)
                return Bot.Deck.Count >= 12;
            if (Duel.Player == 0 && Duel.Phase >= DuelPhase.Main1)
                return Bot.Deck.Count >= 12;
        }
        return false;
    }

    private bool MetalSnakeeff()
    {
        ClientCard target = Util.GetOneEnemyBetterThanMyBest(true, true);
        if (ActivateDescription == Util.GetStringId(CardId.MetalSnake, 1) && target != null)
        {
            AI.SelectCard(new[]
            {
                CardId.HeavymetalfoesElectrumite,
                CardId.BrandishMaidenKagari,
                CardId.CrystronNeedlefiber,
                CardId.RaidraptorUltimateFalcon,
                CardId.NingirsuTheWorldChaliceWarrior
            });
            AI.SelectNextCard(target);
            return true;
        }
        return false;

    }
}
