namespace WindBot.Game.AI.Decks;

internal partial class Rank8Executor
{
    private int GetColumnCardCount(int column) =>
        Bot.GetColumnCount(column) + Enemy.GetColumnCount(4 - column);

    private static int MonsterColumn(ClientCard card) => card.Sequence switch
    {
        >= 0 and < 5 => card.Sequence,
        5 => 1,
        6 => 3,
        _ => -1
    };

    private int GetMekkKnightSummonZones(ClientCard leaving = null)
    {
        int sourceColumn = leaving == null ? -1 : MonsterColumn(leaving);
        int zones = 0;
        for (int column = 0; column < 5; column++)
        {
            var occupying = Bot.MonsterZone[column];
            if (occupying != null && occupying != leaving) continue;
            int remaining = GetColumnCardCount(column) - (column == sourceColumn ? 1 : 0);
            if (remaining >= 2) zones |= 1 << column;
        }
        return zones;
    }

    private int GetMekkKnightSetupSpellZones()
    {
        int zones = 0;
        for (int column = 0; column < 5; ++column)
        {
            if (Bot.MonsterZone[column] == null
                && Bot.SpellZone[column] == null
                && GetColumnCardCount(column) >= 1)
                zones |= 1 << column;
        }
        return zones;
    }

    private bool HasMekkKnightSummonInHand()
    {
        return (Bot.HasInHand(CardId.MekkKnightPurpleNightfall) && !_purpleNightfallSummoned)
            || (Bot.HasInHand(CardId.MekkKnightIndigoEclipse) && !_indigoEclipseSummoned);
    }

    private bool MekkKnightPurpleNightfallEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        bool needsTradeInMaterial = Bot.HasInHand(CardId.TradeIn) && !Bot.Hand.Any(c => c.Level == 8);
        bool opensColumn = !_indigoEclipseSummoned && GetMekkKnightSummonZones(Card) != 0;
        if (!needsTradeInMaterial && !opensColumn) return false;
        AI.SelectCard(Card);
        AI.SelectNextCard(CardId.MekkKnightIndigoEclipse);
        return true;
    }

    private bool MekkKnightIndigoEclipseEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card) || !HasMekkKnightSummonInHand()) return false;

        // 选择移走后原纵列仍保留两张卡的机界骑士。
        var target = Bot.GetMonsters()
            .Where(c => c.IsFaceup() && c.IsCode(CardId.MekkKnightPurpleNightfall, CardId.MekkKnightIndigoEclipse))
            .OrderByDescending(c => c == Card)
            .FirstOrDefault(c =>
            {
                int column = MonsterColumn(c);
                return column >= 0 && GetColumnCardCount(column) >= 3;
            });
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool MekkKnightSpSummon()
    {
        int zones = GetMekkKnightSummonZones();
        if (zones != 0)
            AI.SelectPlace(zones);
        if (Card.IsCode(CardId.MekkKnightPurpleNightfall))
            _purpleNightfallSummoned = true;
        else if (Card.IsCode(CardId.MekkKnightIndigoEclipse))
            _indigoEclipseSummoned = true;
        return true;
    }

    private bool MekkKnightSetupSpellSet()
    {
        if (!HasMekkKnightSummonInHand()
            || GetMekkKnightSummonZones() != 0
            || Card.IsCode(CardId.MagicalMeltdown, CardId.WallsOfTheImperialTomb))
            return false;

        int zones = GetMekkKnightSetupSpellZones();
        if (zones == 0)
            return false;

        AI.SelectPlace(zones);
        return true;
    }
}
