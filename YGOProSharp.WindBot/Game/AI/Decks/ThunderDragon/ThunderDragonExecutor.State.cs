namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private enum Select
    {
        NormalThunderDragon,
        TheChaosCreator,
        ChaosSpaceCost,
        ChaosSpaceSearch,
        ThunderDragonColossus,
        AccesscodeTalker,
        DestroyReplace
    }

    private const int THUNDER_COUNTD = 18;
    private readonly HashSet<Select> pendingSelections = [];

    private readonly List<bool> selectAtt = new List<bool>()
    {
        false,false,false,false,false,false,false
    };
    bool isSummoned = false;
    bool handActivated = false;
    bool place_CrossSheep = false;
    bool place_ThunderDragonColossus = false;
    bool place_Link_4 = false;
    bool summon_WhiteDragonWyverburster = false;
    bool summon_BlackDragonCollapserpent = false;
    bool summon_UnionCarrier = false;
    bool summon_TheBystialLubellion = false;
    bool activate_ThunderDragonFusion = false;
    bool activate_ThunderDragondark = false;
    bool activate_ThunderDragonroar = false;
    bool activate_ThunderDragonhawk = false;
    bool activate_ThunderDragonmatrix = false;
    bool activate_TheBystialLubellion_hand = false;
    bool activate_BystialMagnamhut_hand = false;
    bool activate_BystialDruiswurm_hand = false;
    bool activate_ChaosSpace_grave = false;
    bool activate_ChaosSpace_hand = false;
    bool No_SpSummon = false;

    private readonly List<int> SpSummonCardsId = new List<int>()
    {
        CardId.ThunderDragonmatrix,CardId.BatterymanSolar ,
        CardId.AshBlossom,CardId.G,
        CardId.DragonBusterDestructionSword,CardId.AloofLupine
    };

    private readonly List<int> NotSpSummonCardsId = new List<int>()
    {
        CardId.ThunderDragonlord,CardId.TheBystialLubellion,CardId.TheChaosCreator,
        CardId.BlackDragonCollapserpent,CardId.WhiteDragonWyverburster
    };

    private readonly List<int> should_not_negate = new List<int>
    {
        81275020, 28985331
    };
}
