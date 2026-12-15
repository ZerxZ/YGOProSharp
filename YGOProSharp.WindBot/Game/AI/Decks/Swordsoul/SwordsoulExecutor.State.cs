namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    const int SetcodeTimeLord = 0x4a;
    const int SetcodeYangZing = 0x9e;
    const int SetcodePhantom = 0xdb;
    const int SetcodeOrcust = 0x11b;
    const int SetcodeTenyi = 0x12c;
    const int SetcodeSwordsoul = 0x16b;
    const int SetcodeFloowandereeze = 0x16d;

    private readonly List<int> normalCounterList = new List<int>
    {
        _CardId.AshBlossom, CardId.BaronneDeFleur, 27548199, 4280258, 53262004
    };
    private readonly List<int> notToNegateIdList = new List<int>{
        58699500
    };
    const int hintTimingMainEnd = 0x4;
    const int hintReplaceDestroy = 96;
    private readonly List<int> currentNegatingIdList = new List<int>();
    bool summoned = false;
    bool onlyWyrmSpSummon = false;
    private readonly List<int> activatedCardIdList = new List<int>();
    private readonly List<int> canSpSummonLevel10IdList = new List<int>();
    private readonly List<ClientCard> effectUsedBaronneDeFleurList = new List<ClientCard>();
    private readonly List<ClientCard> currentNegateMonsterList = new List<ClientCard>();
}
