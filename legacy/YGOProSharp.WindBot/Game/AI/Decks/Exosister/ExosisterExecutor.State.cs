namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    const int SetcodeTimeLord = 0x4a;
    const int SetcodeShadoll = 0x9d;
    const int SetcodeInferoid = 0xbb;
    const int SetcodeOrcust = 0x11b;
    const int SetcodeExosister = 0x172;
    const int SetcodeTearlaments = 0x181;
    private readonly List<int> SetcodeForDiamond = new List<int> { SetcodeShadoll, SetcodeInferoid, SetcodeTearlaments };
    private readonly List<int> affectGraveCardIdList = new List<int>{
        71344451, 40975243, 87746184, 70534340, 45906428, 71490127, 3659803, 12071500, 6077601, 11827244, 95238394, 81223446, 40003819,
        72490637, 21011044, 59419719, 14735698, 45410988
    };
    private readonly Dictionary<int, int> ExosisterMentionTable = new Dictionary<int, int>{
        {CardId.ExosisterElis, CardId.ExosisterStella}, {CardId.ExosisterStella, CardId.ExosisterElis},
        {CardId.ExosisterIrene, CardId.ExosisterSophia}, {CardId.ExosisterSophia, CardId.ExosisterIrene},
        {CardId.ExosisterMartha, CardId.ExosisterElis}
    };
    private readonly List<int> ExosisterSpellTrapList = new List<int> { CardId.ExosisterPax, CardId.ExosisterArment, CardId.ExosisterVadis, CardId.ExosisterReturnia };
    private readonly List<int> currentNegatingIdList = new List<int>();
    bool enemyMoveGrave = false;
    bool paxCallToField = false;
    bool summoned = false;
    bool elisEffect1Activated = false;
    bool stellaEffect1Activated = false;
    bool irenaEffect1Activated = false;
    bool sophiaEffect1Activated = false;
    bool marthaEffect1Activated = false;
    bool mikailisEffect1Activated = false;
    bool mikailisEffect3Activated = false;
    bool kaspitellEffect1Activated = false;
    bool kaspitellEffect3Activated = false;
    bool gibrineEffect1Activated = false;
    bool asophielEffect1Activated = false;
    bool sakitamaEffect1Activated = false;
    private readonly List<int> exosisterTransformEffectList = new List<int>();
    private readonly List<int> oncePerTurnEffectActivatedList = new List<int>();
    private readonly List<ClientCard> activatedMagnificaList = new List<ClientCard>();
    private readonly List<ClientCard> targetedMagnificaList = new List<ClientCard>();
    private readonly List<int> transformDestList = new List<int>();
    private readonly List<ClientCard> spSummonThisTurn = new List<ClientCard>();
    bool potActivate = false;
    private readonly List<ClientCard> removeChosenList = new List<ClientCard>();
}
