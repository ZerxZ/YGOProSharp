namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool OwnLightAndDarknessDragonCanNegate()
    {
        return !Duel.CurrentChain.Any(card =>
                card.IsCode(CardId.LightAndDarknessDragon) &&
                card.Controller == 0)
            && Bot.GetMonsters().Any(card =>
                card.IsFaceup() &&
                card.IsCode(CardId.LightAndDarknessDragon) &&
                !card.IsDisabled() &&
                card.Attack >= 500 &&
                card.Defense >= 500);
    }

    private bool HasTributeMonsterInHand()
    {
        return Bot.HasInHand(new[]
        {
            CardId.LightAndDarknessDragon,
            CardId.RaizaTheStormMonarch
        });
    }

    private bool HasRevivalAvailable()
    {
        return (Bot.LifePoints > 800 &&
            Bot.HasInHand(CardId.PrematureBurial)) ||
            Bot.HasInHand(CardId.CallOfTheHaunted) ||
            Bot.GetSpells().Any(card =>
                card.IsFacedown() &&
                card.IsCode(CardId.CallOfTheHaunted));
    }

    private bool IsLowValueTribute(ClientCard card)
    {
        if (card == null)
            return false;
        // 对方持有的怪兽会在洗脑的结束阶段归还，应优先作为解放素材。
        if (card.Owner == 1)
            return true;
        if (card.IsCode(
            CardId.TreebornFrog,
            CardId.DestinyHEROMalicious,
            CardId.Sangan,
            CardId.DestinyHERODiskCommander))
            return true;
        if (card.IsCode(CardId.BreakerTheMagicalWarrior) && card.Attack <= 1600)
            return true;
        if (card.IsCode(
            CardId.ElementalHEROStratos,
            CardId.GravekeepersSpy,
            CardId.DestinyHEROFearMonger) && card.IsFaceup())
            return true;
        return false;
    }

    private List<ClientCard> GetLikelyTributes(int count)
    {
        // GameAI 的通用上级召唤选择会按攻击力从低到高解放。
        return Bot.GetMonsters()
            .OrderBy(card => card.Attack)
            .Take(count)
            .ToList();
    }
}
