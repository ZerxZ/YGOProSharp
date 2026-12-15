namespace WindBot.Game.AI.Decks;

internal partial class Rank8Executor
{
    private bool HarpiesFeatherDusterEffect()
    {
        return Enemy.GetSpellCount() > 0;
    }

    private bool HeavyStormEffect()
    {
        return !HasActiveKingsSarcophagus() && DefaultHeavyStorm();
    }

    private bool MagicalMeltdownEffect()
    {
        if (Bot.HasInSpellZone(CardId.MagicalMeltdown, true, true)) return false;
        return DefaultField();
    }

    private bool TerraformingEffect()
    {
        bool needsWalls = !HasActiveKingsSarcophagus() && !Bot.HasInHandOrInSpellZone(CardId.WallsOfTheImperialTomb);
        if (!Bot.HasInHandOrInSpellZone(CardId.MagicalMeltdown) && (!HasAleisterAccess() || !needsWalls))
            AI.SelectCard(CardId.MagicalMeltdown, CardId.WallsOfTheImperialTomb);
        else
            AI.SelectCard(CardId.WallsOfTheImperialTomb, CardId.MagicalMeltdown);
        return true;
    }

    private bool FoolishBurialEffect()
    {
        AI.SelectCard(GetHorusMonsterPriority());
        return true;
    }

    private bool TradeInEffect()
    {
        // 荷鲁斯在墓地可以借王之棺自跳，优先作为抵价购物的 cost。
        int[] discardPriority = {
            CardId.HapiGuidanceOfHorus,
            CardId.DuamutefBlessingOfHorus,
            CardId.QebehsenuefProtectionOfHorus,
            CardId.ImsetyGloryOfHorus,
            CardId.MekkKnightIndigoEclipse,
            CardId.MekkKnightPurpleNightfall,
        };
        foreach (int id in discardPriority)
        {
            if (Bot.HasInHand(id))
            {
                AI.SelectCard(id);
                return true;
            }
        }
        return false;
    }

    private bool MonsterRebornEffect()
    {
        IEnumerable<ClientCard> ownTargets = Bot.Graveyard
            .Where(c => !c.IsCode(HorusMonsterIds) || !HasActiveKingsSarcophagus());
        ClientCard best = ownTargets.Concat(Enemy.Graveyard)
            .Where(c => c.HasType(CardType.Monster)
                && c.IsCanRevive())
            .OrderByDescending(c => c.Attack)
            .FirstOrDefault();
        if (best == null)
            return false;

        AI.SelectCard(best);
        return true;
    }
}
