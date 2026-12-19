namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> result = cards
            .OrderBy(GetMaterialPriority)
            .ThenBy(card => card.Attack)
            .Take(min)
            .ToList();
        return Util.CheckSelectCount(result, cards, min, max);
    }

    // 未列出的怪兽排在密涅瓦之后，保留露米娜、莱登和鳞茎用于展开。
    private static readonly int[] MaterialPriority =
    [
        CardId.PerformageTrickClown, CardId.Wulf, CardId.ThousandBlades, CardId.Goblindbergh,
        CardId.Felis, CardId.Garoth, CardId.Lyla, CardId.Honest, CardId.Minerva
    ];

    private static int GetMaterialPriority(ClientCard card)
    {
        int index = Array.FindIndex(MaterialPriority, card.IsCode);
        if (index >= 0) return index;
        if (card.IsCode(CardId.Lumina)) return 10;
        if (card.IsCode(CardId.Raiden)) return 11;
        if (card.IsCode(CardId.GlowUpBulb)) return 12;
        return 9;
    }

    private bool SelectXyzMaterials(int level, bool defenseOnly = false)
    {
        var combinations = Util.GetXyzMaterials(Bot.GetFaceupMonsters(), level, 2);
        return SelectBestMaterials(combinations.Where(group => !defenseOnly || group.All(card => card.IsDefense())));
    }

    private bool SelectBestMaterials(IEnumerable<List<ClientCard>> groups)
    {
        var preferred = groups.OrderBy(group => group.Count)
            .ThenBy(group => group.Sum(GetMaterialPriority))
            .ThenBy(group => group.Sum(card => card.Attack))
            .FirstOrDefault();
        if (preferred == null) return false;
        AI.SelectMaterials(preferred);
        return true;
    }

    private bool SelectSynchroMaterials(
        int level,
        int nonTunerCount,
        Func<ClientCard, bool> tunerFilter = null,
        Func<ClientCard, bool> nonTunerFilter = null)
    {
        return SelectBestMaterials(Util.GetSynchroMaterials(Bot.GetFaceupMonsters(), level, 1, nonTunerCount,
            false, true, tunerFilter, nonTunerFilter));
    }

    private void SelectXyzDetachMaterial()
    {
        AI.SelectCard(
            CardId.PerformageTrickClown,
            CardId.Wulf,
            CardId.Felis,
            CardId.ThousandBlades,
            CardId.Goblindbergh,
            CardId.Garoth,
            CardId.Lyla,
            CardId.Honest,
            CardId.Minerva,
            CardId.Lumina,
            CardId.Raiden);
    }
}
