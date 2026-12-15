namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    // false: EDOPro
    private readonly bool isYgoPro = true;

    // YGOPro: 0x181
    // EDOPro: 0x182
    private readonly int TearlamentsSetcode = 0x181;
    private bool activate_TearlamentsScheiren_1 = false;
    private bool activate_TearlamentsScheiren_2 = false;
    private bool activate_TearlamentsReinoheart_1 = false;
    private bool activate_TearlamentsReinoheart_2 = false;
    private bool activate_TearlamentsHavnis_1 = false;
    private bool activate_TearlamentsHavnis_2 = false;
    private bool activate_TearlamentsMerrli_1 = false;
    private bool activate_TearlamentsMerrli_2 = false;
    private bool activate_TearlamentsKitkallos_1 = false;
    private bool activate_TearlamentsKitkallos_2 = false;
    private bool activate_TearlamentsKitkallos_3 = false;
    private bool kitkallosToHand = true;
    private bool activate_TearlamentsScream_1 = false;
    private bool activate_TearlamentsScream_2 = false;

    private bool activate_TearlamentsSulliek_2 = false;
    private bool activate_AgidotheAncientSentinel_2 = false;
    private bool activate_KelbektheAncientVanguard_2 = false;

    private bool activate_TearlamentsRulkallos_2 = false;

    private bool activate_PrimevalPlanetPerlereino_1 = false;
    private bool activate_PrimevalPlanetPerlereino_2 = false;
    private bool activate_TearlamentsKaleidoHeart_1 = false;
    private bool activate_TearlamentsKaleidoHeart_2 = false;
    private bool activate_Eva = false;
    private bool activate_DivineroftheHerald = false;
    private bool summoned = false;
    private bool specialSummonedUnderWinda = false;
    private bool summonedKitkallos = false;
    private bool summon_SprightElf = false;
    private bool fusionChainStarted = false;
    private bool pendingPerlereinoSearch = false;
    private bool pendingKitkallosSearch = false;
    private List<ClientCard> remainCards = [];
    private List<ClientCard> fusionExtra = [];
    private List<ClientCard> fusionMaterial = [];
    private List<ClientCard> chainCandidates = [];
    private ClientCard dragostapeliaCard = null;
    private ClientCard dragostapeliaTarget = null;
    private ClientCard sulliekTarget = null;
    private ClientCard tgcard = null;
    private ClientCard reservedMillTarget = null;
    private List<ClientCard> dragostapeliaTargets = [];
    private ClientCard link_card = null;
}
