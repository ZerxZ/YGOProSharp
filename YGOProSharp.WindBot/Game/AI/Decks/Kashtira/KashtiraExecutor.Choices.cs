namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.PrimePlanetParaisos, 0))
        {
            pendingPlanetSearch = true;
        }
        return base.OnSelectYesNo(desc);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (cardId == 27204312 || cardId == CardId.MechaPhantom)
        {
            return CardPosition.FaceUpDefence;
        }
        return base.OnSelectPosition(cardId, positions);
    }

    public override int OnSelectOption(IList<int> options)
    {
        if (options.Count == 2 && options[1] == Util.GetStringId(CardId.KashtiraBirth, 0))
            return 1;
        if (options.Count == 2 && options.Contains(Util.GetStringId(CardId.KashtiraTearlaments, 1)))
        {
            return (isEffectByRemove() || Enemy.Deck.Count <= 3) ? 1 : 0;
        }
        if (options.Contains(Util.GetStringId(CardId.MechaPhantomBeastAuroradon, 3)))
        {
            if (canSummonWithAuroradon) return options.IndexOf(Util.GetStringId(CardId.MechaPhantomBeastAuroradon, 3));
            else if (canDestroyWithAuroradon) return 0;
            return options.Count - 1;
        }
        return base.OnSelectOption(options);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (cardId == CardId.GalaxyTomahawk)
        {
            if ((available & Zones.z5) > 0) return Zones.z5;
            if ((available & Zones.z6) > 0) return Zones.z6;
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override uint OnSelectDisfield(int hint, int count, uint available)
    {
        ClientCard currentChainCard = Duel.GetCurrentChainCard();
        if (currentChainCard != null && currentChainCard.Controller == 0
            && currentChainCard.IsCode(CardId.KashtiraShangriIra) && count == 1)
        {
            for (int i = 4; i >= 0; --i)
            {
                uint zone = 1u << (16 + i);
                if ((available & zone) != 0) return zone;
            }
            for (int i = 4; i >= 0; --i)
            {
                uint zone = 1u << (24 + i);
                if ((available & zone) != 0) return zone;
            }
        }
        return base.OnSelectDisfield(hint, count, available);
    }

    private bool DefaultRepos()
    {
        if (Card.Id == CardId.KashtiraScareclaw || (Card.Id == CardId.KashtiraShangriIra && Card.Attack < 2000)) return false;
        return DefaultMonsterRepos();
    }
}
