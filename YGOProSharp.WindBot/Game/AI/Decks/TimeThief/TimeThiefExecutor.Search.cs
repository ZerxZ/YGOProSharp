namespace WindBot.Game.AI.Decks;

public partial class TimeThiefExecutor
{
    private IList<ClientCard> SelectWinderSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        int[] searchOrder = Bot.HasInMonstersZone(XYZs.TimeThiefRedoer)
            ? new[]
            {
                Traps.TimeThiefRetrograte,
                Traps.TimeThiefFlyBack,
                Spells.TimeThiefStartup,
                Monsters.TimeThiefBezelShip,
                Monsters.TimeThiefCronocorder,
                Spells.TimeThiefHack
            }
            : new[]
            {
                Spells.TimeThiefStartup,
                Monsters.TimeThiefBezelShip,
                Monsters.TimeThiefCronocorder,
                Traps.TimeThiefRetrograte,
                Traps.TimeThiefFlyBack,
                Spells.TimeThiefHack
            };
        ClientCard target = searchOrder
            .Select(id => cards.FirstOrDefault(card => card.IsCode(id)))
            .FirstOrDefault(card => card != null);
        return SelectOneCard(target, cards, min, max);
    }

    private IList<ClientCard> SelectStartupSummon(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        int[] summonOrder = Bot.GetMonsterCount() == 0
            ? new[]
            {
                Monsters.TimeThiefRegulator,
                Monsters.TimeThiefWinder,
                Monsters.TimeThiefBezelShip,
                Monsters.TimeThiefCronocorder
            }
            : new[]
            {
                Monsters.TimeThiefWinder,
                Monsters.TimeThiefBezelShip,
                Monsters.TimeThiefCronocorder,
                Monsters.TimeThiefRegulator
            };
        ClientCard target = summonOrder
            .Select(id => cards.FirstOrDefault(card => card.IsCode(id)))
            .FirstOrDefault(card => card != null);
        return SelectOneCard(target, cards, min, max);
    }

    private IList<ClientCard> SelectPerpetuaRevival(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        int[] reviveOrder =
        {
            XYZs.TimeThiefRedoer,
            Monsters.TimeThiefRegulator,
            Monsters.TimeThiefWinder,
            Monsters.TimeThiefBezelShip,
            Monsters.TimeThiefCronocorder
        };
        ClientCard target = reviveOrder
            .Select(id => cards.FirstOrDefault(card => card.IsCode(id)))
            .FirstOrDefault(card => card != null);
        return SelectOneCard(target, cards, min, max);
    }

    private IList<ClientCard> SelectRegulatorPair(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        int[] summonOrder =
        {
            Monsters.TimeThiefWinder,
            Monsters.TimeThiefBezelShip,
            Monsters.TimeThiefCronocorder
        };
        // 同名卡只保留第一张，以不同名字补足特殊召唤数量。
        var preferred = summonOrder.Select(id => cards.FirstOrDefault(c => c.IsCode(id))).Where(c => c != null);
        var selected = preferred.Concat(cards).DistinctBy(c => c.Id).Take(max).ToList();
        return Util.CheckSelectCount(selected, cards, min, max);
    }
}
