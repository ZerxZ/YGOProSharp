namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    private static bool IsOnfield(ClientCard card)
    {
        return (card.Location & CardLocation.MonsterZone) > 0 || (card.Location & CardLocation.SpellZone) > 0;
    }

    private static bool IsSpellActivation(ClientCard card)
    {
        return card.Location == CardLocation.Hand || (card.Location == CardLocation.SpellZone && card.IsFacedown());
    }

    private static bool IsPendulumActivation(int desc, ClientCard card)
    {
        return desc == P_ACTIVATE_DESC && card.Location == CardLocation.Hand;
    }

    private static Func<ClientCard, bool> PendulumRestriction(ClientCard pcard)
    {
        int setcode = -1;
        int setcode2 = -1;
        switch (pcard.Id)
        {
            case CardId.SecretoftheYangZing:
            case CardId.Zefraxi_TreasureoftheYangZing: { setcode = 0xc4; setcode2 = 0x9e; break; }
            case CardId.FlameBeastoftheNekroz: { setcode = 0xc4; setcode2 = 0xb4; break; }
            case CardId.StellarknightZefraxciton:
            case CardId.SatellarknightZefrathuban: { setcode = 0xc4; setcode2 = 0x109c; break; }
            case CardId.RitualBeastTamerZeframpilica: { setcode = 0xc4; setcode2 = 0x10b5; break; }
            case CardId.ShaddollZefracore: { setcode = 0xc4; setcode2 = 0x9d; break; }
            case CardId.DDSavantKepler: { setcode = 0xaf; break; }
            default: break;
        }
        return card =>
        {
            return (setcode == -1 ? true : card.HasSetcode(setcode))
                || (setcode2 == -1 ? true : card.HasSetcode(setcode2));
        };
    }

    private static int[] GetPScales(ClientField bot)
    {
        int[] pScales = new int[2];
        ClientCard lcard = bot.SpellZone[0];
        ClientCard rcard = bot.SpellZone[4];
        pScales[0] = (lcard == null || lcard.IsFacedown() || !lcard.HasType(CardType.Pendulum)) ? -1 : lcard.RScale;
        pScales[1] = (rcard == null || rcard.IsFacedown() || !rcard.HasType(CardType.Pendulum)) ? -1 : rcard.LScale;
        return pScales;
    }

    private static List<ClientCard> GetPSpSummonMonster(ClientField bot, ClientCard lcard, ClientCard rcard)
    {
        if (lcard == null || rcard == null || !lcard.HasType(CardType.Pendulum) || !rcard.HasType(CardType.Pendulum) || (IsOnfield(lcard) & lcard.IsFacedown()) || (IsOnfield(lcard) & rcard.IsFacedown())) return null;
        int MaxScale = Math.Max(lcard.RScale, rcard.LScale);
        int MinScale = Math.Min(lcard.RScale, rcard.LScale);
        Func<ClientCard, bool> @llimit = PendulumRestriction(lcard);
        Func<ClientCard, bool> @rlimit = PendulumRestriction(rcard);
        return FilterCards(GetZoneCards(bot, CardLocation.Hand | CardLocation.Extra, true),
            card =>
            {
                return card != lcard && card != rcard && card.HasType(CardType.Monster) && card.Level > MinScale && card.Level < MaxScale
           && card.Id != CardId.Zefraath && @llimit(card) && @rlimit(card);
            });
    }

    private static bool CanActivateScale(ClientField bot, ClientCard card)
    {
        ClientCard lcard = bot.SpellZone[0];
        ClientCard rcard = bot.SpellZone[4];
        List<ClientCard> spSummonMonster = null;
        if (lcard != null && rcard != null) return false;
        if (lcard == null && rcard == null) return true;

        spSummonMonster = lcard == null ? GetPSpSummonMonster(bot, card, rcard) : GetPSpSummonMonster(bot, lcard, card);
        return spSummonMonster?.Count() > 0;
    }
}
