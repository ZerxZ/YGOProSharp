namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private bool ZefraDivineStrikeEffect()
    {
        if (Duel.LastChainPlayer == 0) return false;
        AI.SelectCard(CardId.RitualBeastTamerZeframpilica, CardId.SatellarknightZefrathuban, CardId.StellarknightZefraxciton, CardId.FlameBeastoftheNekroz, CardId.ShaddollZefracore,
            CardId.SecretoftheYangZing, CardId.Zefraxi_TreasureoftheYangZing);
        return BeforeResult(ExecutorType.Activate);
    }

    private bool NinePillarsofYangZingEffect()
    {
        if (Duel.LastChainPlayer == 0) return false;
        List<ClientCard> cards = CardsIdToClientCards(new List<int> { CardId.SecretoftheYangZing }, Bot.MonsterZone);
        cards.AddRange(CardsIdToClientCards(new List<int> { CardId.SecretoftheYangZing, CardId.Zefraxi_TreasureoftheYangZing }, Bot.SpellZone));
        AI.SelectCard(cards);
        should_destory = true;
        return BeforeResult(ExecutorType.Activate);
    }

    private bool SpellSet()
    {
        if (Card.HasType(CardType.Trap))
        {
            AI.SelectPlace(Zones.z1 | Zones.z2 | Zones.z3 | Zones.z4 | Zones.z0);
            return true;
        }
        return false;
    }

    private bool SpellSet_2()
    {
        if (Card.HasType(CardType.QuickPlay))
        {
            AI.SelectPlace(Zones.z1 | Zones.z2 | Zones.z3 | Zones.z4 | Zones.z0);
            return true;
        }
        return false;
    }

    private bool HeraldoftheArcLightEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            return Duel.LastChainPlayer != 0 && BeforeResult(ExecutorType.Activate);
        }
        return false;
    }

    private bool CalledbytheGraveEffect()
    {
        if ((Bot.SpellZone[5] == Card || Bot.SpellZone[0] == Card) && Duel.Player == 0) return BeforeResult(ExecutorType.Activate);
        ClientCard card = Util.GetLastChainCard();
        if (card == null) return false;
        int id = card.Id;
        List<ClientCard> g_cards = FilterCards(Enemy.Graveyard, it => it.IsCode(id));
        if (Duel.LastChainPlayer != 0)
        {
            if (card.Location == CardLocation.Grave && card.HasType(CardType.Monster))
            {
                AI.SelectCard(card);
                return BeforeResult(ExecutorType.Activate);
            }
            else if (g_cards.Count() > 0 && card.HasType(CardType.Monster))
            {
                AI.SelectCard(g_cards);
                return BeforeResult(ExecutorType.Activate);
            }
        }
        return false;
    }
}
