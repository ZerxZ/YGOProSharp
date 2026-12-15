namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool IsDisposableMonster(ClientCard card)
    {
        if (card == null)
            return false;
        if (ControlledEnemyCards.Contains(card) ||
            card.IsCode(CardId.Token, CardId.GlowUpBulb, CardId.Linkuriboh, CardId.AshBlossom,
                CardId.GhostOgre, CardId.EffectVeiler, CardId.MaxxC))
            return true;
        return !card.IsCode(CardId.Raye, CardId.Kagari, CardId.Hayate, CardId.Shizuku,
            CardId.CrystronHalqifibrax, CardId.BorrelswordDragon,
            CardId.TopologicBomberDragon, CardId.KnightmareUnicorn);
    }

    private List<ClientCard> GetLinkMaterials(int linkRating, int minCount, int maxCount,
        bool effectOnly, bool uniqueNames, ClientCard preservedCard = null)
    {
        List<ClientCard> candidates = Bot.GetMonsters()
            .Where(card => card.IsFaceup() && (!effectOnly || card.HasType(CardType.Effect)) &&
                card != preservedCard && !card.IsCode(CardId.BorrelswordDragon))
            .OrderBy(GetLinkMaterialValue)
            .ToList();

        return LinkMaterialSearch.Enumerate(candidates, linkRating, minCount, maxCount)
            .Where(group => !uniqueNames || group.Select(c => c.Id).Distinct().Count() == group.Count)
            .Where(group => Util.GetBotAvailZonesForLink(group) != 0)
            .MinBy(group => group.Sum(GetLinkMaterialValue));
    }

    private int GetLinkMaterialValue(ClientCard card)
    {
        if (ControlledEnemyCards.Contains(card) || card.Controller == 1 ||
            card.IsCode(CardId.Token, CardId.GlowUpBulb))
            return 0;
        if (card.IsCode(CardId.Linkuriboh))
            return 100;
        if (card.IsCode(CardId.AshBlossom, CardId.GhostOgre, CardId.EffectVeiler))
            return 200;
        if (card.IsCode(CardId.Kagari, CardId.Hayate, CardId.Shizuku))
            return 1500 + card.LinkCount * 100;
        return Math.Max(300, card.Attack) + card.LinkCount * 100;
    }
}
