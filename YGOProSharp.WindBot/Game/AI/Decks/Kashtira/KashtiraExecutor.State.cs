namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    bool isSummoned = false;
    bool onlyXyzSummon = false;
    bool activate_KashtiraUnicorn_1 = false;
    bool activate_KashtiraFenrir_1 = false;
    bool activate_KashtiraRiseheart_1 = false;
    bool activate_KashtiraRiseheart_2 = false;
    bool activate_PrimePlanetParaisos = false;
    bool activate_KashtiraScareclaw_1 = false;
    bool activate_KashtiraShangriIra = false;
    bool activate_KashtiraTearlaments_1 = false;
    bool activate_DimensionShifter = false;
    bool pendingPlanetSearch = false;
    bool planetActivated = false;
    bool active_KashtiraPapiyas_1 = false;
    bool active_KashtiraPapiyas_2 = false;
    bool active_KashtiraBirth = false;
    bool active_NemesesCorridor = false;
    bool selectingCalledByTheGrave = false;
    bool summon_KashtiraUnicorn = false;
    bool summon_KashtiraFenrir = false;
    bool link_mode = false;
    bool canDestroyWithAuroradon = false;
    bool canSummonWithAuroradon = false;
    bool canRecoverWithAuroradon = false;
    int shifterTurns = -1;
    int preferredLinkMode = -1;
    private readonly List<ClientCard> pendingBanishCosts = new List<ClientCard>();

    private readonly List<int> should_not_negate = new List<int>
    {
        81275020, 28985331
    };
}
