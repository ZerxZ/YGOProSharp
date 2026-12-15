namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    public override void OnNewTurn()
    {
        if (preferredLinkMode < 0) preferredLinkMode = WindBotRuntime.Random.Next(2);
        isSummoned = false;
        onlyXyzSummon = false;
        activate_KashtiraUnicorn_1 = false;
        activate_KashtiraFenrir_1 = false;
        activate_KashtiraRiseheart_1 = false;
        activate_KashtiraRiseheart_2 = false;
        activate_PrimePlanetParaisos = false;
        activate_KashtiraScareclaw_1 = false;
        activate_KashtiraTearlaments_1 = false;
        activate_KashtiraShangriIra = false;
        planetActivated = false;
        active_KashtiraPapiyas_1 = false;
        active_KashtiraPapiyas_2 = false;
        active_KashtiraBirth = false;
        active_NemesesCorridor = false;
        link_mode = false;
        summon_KashtiraUnicorn = false;
        summon_KashtiraFenrir = false;
        canDestroyWithAuroradon = false;
        canSummonWithAuroradon = false;
        canRecoverWithAuroradon = false;
        if (shifterTurns >= 0) ++shifterTurns;
        if (shifterTurns >= 2) { shifterTurns = -1; activate_DimensionShifter = false; }
        base.OnNewTurn();
    }

    public override void OnChainEnd()
    {
        pendingBanishCosts.Clear();
        base.OnChainEnd();
    }
}
