namespace WindBot.Game.AI;

public partial class AIUtil
{
    /// <summary>融合、同调、超量等从额外卡组出场时，素材离场后预计可用的区域。</summary>
    public int GetBotAvailZonesFromExtraDeck(IList<ClientCard> remove) =>
        ExtraDeckZones.Available(Duel, remove, needsLinkZone: false);

    public int GetBotAvailZonesFromExtraDeck(ClientCard remove) => GetBotAvailZonesFromExtraDeck([remove]);

    public int GetBotAvailZonesFromExtraDeck() =>
        ExtraDeckZones.Available(Duel, null, needsLinkZone: false);

    /// <summary>连接召唤和从额外卡组灵摆召唤仍受连接箭头限制。</summary>
    public int GetBotAvailZonesForLink(IList<ClientCard> remove = null) =>
        ExtraDeckZones.Available(Duel, remove, needsLinkZone: true);

    public List<List<ClientCard>> GetSynchroMaterials(IList<ClientCard> candidateMaterials, int synchroLevel,
        int tunerCount, int nonTunerCount, bool allowMoreTuners = false, bool allowMoreNonTuners = true,
        Func<ClientCard, bool> tunerFilter = null, Func<ClientCard, bool> nonTunerFilter = null) =>
        LevelMaterialSearch.Synchro(candidateMaterials, synchroLevel, tunerCount, nonTunerCount,
            allowMoreTuners, allowMoreNonTuners, tunerFilter, nonTunerFilter);

    public List<List<ClientCard>> GetXyzMaterials(IList<ClientCard> candidateMaterials, int materialLevel,
        int materialCount, bool allowMoreMaterials = false, Func<ClientCard, bool> materialFilter = null) =>
        LevelMaterialSearch.Xyz(candidateMaterials, materialLevel, materialCount, allowMoreMaterials, materialFilter);

    public bool CanMakeLinkRating(IList<ClientCard> materials, int linkRating) =>
        LinkMaterialSearch.CanMakeRating(materials, linkRating);

    public List<List<ClientCard>> GetLinkMaterials(IList<ClientCard> candidateMaterials, int linkRating,
        int minCount, int maxCount = 0, Func<ClientCard, bool> materialFilter = null) =>
        LinkMaterialSearch.Enumerate(candidateMaterials, linkRating, minCount, maxCount, materialFilter).ToList();
}
