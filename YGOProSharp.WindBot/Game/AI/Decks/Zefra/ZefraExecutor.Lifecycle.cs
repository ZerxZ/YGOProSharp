namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    public override void OnNewTurn()
    {
        if (duel_start)
        {
            duel_start = false;
            AI.SendCustomChat((int)CustomMessage.Happy);
        }
        activate_SupremeKingDragonDarkwurm_1 = false;
        activate_SupremeKingDragonDarkwurm_2 = false;
        activate_JetSynchron = false;
        activate_DestrudotheLostDragon_Frisson = false;
        activate_ZefraProvidence = false;
        activate_OracleofZefra = false;
        activate_DragonShrine = false;
        activate_p_Zefraath = false;
        p_summoned = false;
        summoned = false;
        activate_DarkContractwiththGate = false;
        activate_SecretoftheYangZing = false;
        activate_ShaddollZefracore = false;
        activate_SpellPowerMastery = false;
        link_summoned = false;
        activate_DDLamia = false;
        xyz_mode = false;
        Blackwing_ZephyrostheElite_activate = false;
        HeavymetalfoesElectrumite_activate = false;
        p_count = 0;
        activate_count = 0;
        summon_count = 0;
        enemy_activate = false;
        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (card == null) return;
        if (player == 1 && MatchesCode(card, 14558127, 59438930, 94145021, 38814750, 73642296, 97268402))
            enemy_activate = true;
        base.OnChaining(player, card);
    }

    private bool BeforeResult(ExecutorType type)
    {
        if (type == ExecutorType.Activate)
        {
            ResetFlag();
            ++activate_count;
        }
        if (type == ExecutorType.Summon)
        {
            ++summon_count;
        }
        return true;
    }

    private bool GoToEndPhase()
    {
        if (Duel.Player == 0 && Duel.Turn == 1 && CountCards(GetZoneCards(Bot, CardLocation.MonsterZone, true), IsNoLinkCards) <= 0
            && activate_count + summon_count < 5 && !enemy_activate)
        {

            AI.SendCustomChat((int)CustomMessage.Angry);
            return true;
        }
        return false;

    }

    public override bool OnSelectHand()
    {
        return true;
    }

    private bool ResetFlag()
    {
        should_destory = false;
        return true;
    }
}
