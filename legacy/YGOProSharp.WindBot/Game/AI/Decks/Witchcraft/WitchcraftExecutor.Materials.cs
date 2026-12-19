namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    /// <summary>
    /// Get all link summon material combinations.
    /// </summary>
    /// <param name="LinkCount">Link monster's link count.</param>
    /// <param name="MaterialCount">Link monster's least material count.</param>
    /// <param name="cards">Cards that can be considered as materials.</param>
    /// <param name="extra">Extra monster use for material check.</param>
    public List<List<ClientCard>> GetLinkMaterials(int LinkCount, int MaterialCount, List<ClientCard> cards, List<ClientCard> extra = null)
    {
        List<ClientCard> candidates = cards == null
            ? new List<ClientCard>()
            : cards.Where(card => card != null).Distinct().ToList();
        if (extra != null)
            candidates = candidates.Union(extra.Where(card => card != null)).ToList();

        return Util.GetLinkMaterials(candidates, LinkCount, MaterialCount, LinkCount)
            .Where(materials => extra == null || extra.All(card => card == null || materials.Contains(card)))
            .ToList();
    }

    private List<ClientCard> GetLinkMaterialCandidates()
    {
        List<ClientCard> monsters = Bot.GetFaceupMonsters().ToList();
        List<ClientCard> preferred = monsters.Where(card => card.IsCode(CardId.PSYGamma, CardId.PSYDriver)).ToList();
        int remaindiscard = CheckDiscardableSpellCount();
        int enemybest = Util.GetBestAttack(Enemy);
        List<ClientCard> other = monsters.Where(card => !preferred.Contains(card)
            && !(card.HasSetcode(Witchcraft_setcode) && (card.Level >= 5 || remaindiscard >= 2))
            && card.Attack < enemybest
            && (!card.HasType(CardType.Link) || card.LinkCount <= 2))
            .OrderBy(card => card.Attack)
            .ToList();
        return preferred.Concat(other).ToList();
    }
}
