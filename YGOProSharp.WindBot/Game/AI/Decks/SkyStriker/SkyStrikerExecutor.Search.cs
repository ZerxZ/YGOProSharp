namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private int[] GetSkyStrikerSearchPriority(bool includeEngage)
    {
        List<int> result = new List<int>();
        if (includeEngage)
            result.Add(CardId.Engage);
        if (!Bot.HasInHandOrInSpellZone(CardId.HornetDrones))
            result.Add(CardId.HornetDrones);
        if (Util.GetProblematicEnemyMonster() != null)
            result.Add(CardId.WidowAnchor);
        if (EmptyMainMonsterZone() && Util.GetProblematicEnemyMonster() != null)
            result.Add(CardId.Afterburners);
        if (EmptyMainMonsterZone() && Enemy.GetSpells().Any(card =>
            card.IsFacedown() && !IsCurrentChainHandled(card)))
            result.Add(CardId.JammingWaves);
        if (!Bot.HasInHand(CardId.Raye) && !Bot.HasInMonstersZone(CardId.Raye) &&
            !Bot.HasInGraveyard(CardId.Raye))
            result.Add(CardId.Raye);
        if (!Bot.HasInHandOrInSpellZone(CardId.Multirole))
            result.Add(CardId.Multirole);
        if (!Bot.HasInHandOrInSpellZone(CardId.WidowAnchor))
            result.Add(CardId.WidowAnchor);
        result.AddRange(new[]
        {
            CardId.HornetDrones,
            CardId.WidowAnchor,
            CardId.SharkCannon,
            CardId.Afterburners,
            CardId.JammingWaves,
            CardId.AreaZero,
            CardId.Multirole,
            CardId.Raye
        });
        return result.Distinct().Where(Bot.HasInDeck).ToArray();
    }

    private void SelectDiscard()
    {
        List<int> priorities = new List<int>
        {
            CardId.MetalfoesFusion,
            CardId.GlowUpBulb
        };
        if (!Bot.HasInGraveyard(CardId.Raye))
            priorities.Add(CardId.Raye);
        priorities.AddRange(new[]
        {
            CardId.ReinforcementOfTheArmy,
            CardId.FoolishBurialGoods,
            CardId.UpstartGoblin,
            CardId.HerculesBase
        });
        if (HasTopologicComboPayoff() &&
            (TopologicComboStarted || ShouldStartTopologicCombo()) &&
            Bot.HasInHand(CardId.HornetDrones))
        {
            ClientCard discard = Bot.Hand
                .Where(card => card != Card && !card.IsCode(CardId.HornetDrones))
                .OrderBy(card =>
                {
                    int index = priorities.IndexOf(card.Id);
                    return index < 0 ? int.MaxValue : index;
                })
                .FirstOrDefault();
            if (discard != null)
            {
                AI.SelectCard(discard);
                return;
            }
        }
        priorities.Add(CardId.HornetDrones);
        AI.SelectCard(priorities);
    }

    private List<ClientCard> OrderCardsById(IList<ClientCard> cards, IList<int> ids, bool uniqueNames)
    {
        List<ClientCard> result = new List<ClientCard>();
        HashSet<int> addedIds = new HashSet<int>();
        foreach (int id in ids)
        {
            ClientCard card = cards.FirstOrDefault(candidate =>
                candidate.IsCode(id) && (!uniqueNames || !addedIds.Contains(candidate.Id)));
            if (card != null)
            {
                result.Add(card);
                addedIds.Add(card.Id);
            }
        }
        foreach (ClientCard card in cards)
        {
            if (!result.Contains(card) && (!uniqueNames || !addedIds.Contains(card.Id)))
            {
                result.Add(card);
                addedIds.Add(card.Id);
            }
        }
        return result;
    }
}
