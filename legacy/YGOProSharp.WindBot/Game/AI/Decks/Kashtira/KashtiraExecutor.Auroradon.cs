namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private bool MechaPhantomBeastAuroradonEffect()
    {
        if (ActivateDescription == -1) return true;
        bool summon = Bot.HasInDeck(CardId.MechaPhantom);
        bool destroy = GetEnemyOnFields().Count > 0;
        bool recover = Bot.Graveyard.Any(c => c != null && c.HasType(CardType.Trap));
        if (!summon && !destroy && !recover) return false;

        int count = Bot.GetMonsters().Count(CanTributeForAuroradon);
        canDestroyWithAuroradon = count >= 1 && destroy;
        canSummonWithAuroradon = count >= 2 && summon;
        canRecoverWithAuroradon = count >= 3 && recover;
        return canDestroyWithAuroradon || canSummonWithAuroradon || canRecoverWithAuroradon;
    }

    private static bool CanTributeForAuroradon(ClientCard card) =>
        card != null && (!card.IsExtraCard() || card.Id == CardId.DiablosistheMindHacker) && !card.IsFacedown();

    private IList<ClientCard> SelectAuroradonTributes(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        var eligible = cards.Where(CanTributeForAuroradon).ToList();
        var tokens = eligible.Where(c => c.Id is CardId.Token or CardId.Token_2).ToList();
        var others = eligible.Where(c => c.Id is not (CardId.Token or CardId.Token_2)).ToList();
        if (canSummonWithAuroradon)
            others.AddRange(CardsIdToClientCards([CardId.Token, CardId.Token_2], tokens, uniqueId: false));
        else
            others.InsertRange(0, tokens);
        return others.Count == 0 ? null : Util.CheckSelectCount(others, cards, min, max);
    }
}
