namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private bool opt_0 = false;
    private bool opt_1 = false;
    private bool opt_2 = false;

    //edo false
    private const bool IS_YGOPRO = true;
    private const int P_ACTIVATE_DESC = 1160;

    //private const int P_SPSUMMON_DESC = 1163;
    private int p_count = 0;
    private bool summoned = false;
    private bool link_summoned = false;
    private bool p_summoned = false;
    private bool activate_SupremeKingDragonDarkwurm_1 = false;
    private bool activate_p_Zefraath = false;
    private bool activate_OracleofZefra = false;
    private bool activate_ZefraProvidence = false;
    private bool activate_SupremeKingDragonDarkwurm_2 = false;
    private bool activate_JetSynchron = false;
    private bool activate_DragonShrine = false;
    private bool activate_SpellPowerMastery = false;
    private bool activate_DestrudotheLostDragon_Frisson = false;
    private bool activate_DarkContractwiththGate = false;
    private bool activate_SecretoftheYangZing = false;
    private bool activate_ShaddollZefracore = false;
    private bool activate_DDLamia = false;
    private bool xyz_mode = false;
    private bool Blackwing_ZephyrostheElite_activate = false;
    private bool HeavymetalfoesElectrumite_activate = false;
    private bool should_destory = false;
    private List<ClientCard> Odd_EyesMeteorburstDragon_materials = new List<ClientCard>();
    private bool duel_start = true;
    private int activate_count = 0;
    private int summon_count = 0;
    private bool enemy_activate = false;

    private enum CustomMessage
    {
        Happy,
        Angry,
        Surprise
    }

}
