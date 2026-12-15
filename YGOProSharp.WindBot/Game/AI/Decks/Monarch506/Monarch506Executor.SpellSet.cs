namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool SpellSet()
    {
        if (!DefaultSpellSet() ||
            Bot.GetSpellCountWithoutField() >= 3)
            return false;

        // 格斯需要完全空场；在没有怪兽保护时不要用普通盖卡关闭它。
        if (Bot.HasInHand(CardId.GorzTheEmissaryOfDarkness) &&
            Bot.GetMonsterCount() == 0 &&
            Bot.GetSpellCount() == 0)
        {
            return Card.IsCode(CardId.TrapDustshoot) &&
                Enemy.Hand.Count >= 4;
        }

        bool needsTreeborn =
            Bot.HasInGraveyard(CardId.TreebornFrog) &&
            Bot.GetMonsterCount() == 0 &&
            HasTributeMonsterInHand();
        if (!needsTreeborn)
            return true;

        if (Card.IsCode(CardId.TrapDustshoot))
            return Enemy.Hand.Count >= 4;
        if (Card.IsCode(CardId.PhoenixWingWindBlast))
            return Bot.Hand.Count >= 2 && Enemy.GetMonsterCount() > 0;
        if (Card.IsCode(CardId.CrushCardVirus))
            return Bot.GetMonsters().Any(card =>
                card.HasAttribute(CardAttribute.Dark) &&
                card.Attack <= 1000);
        if (Card.IsCode(CardId.CallOfTheHaunted))
            return Bot.HasInGraveyard(CardId.ElementalHEROStratos) ||
                DiskCommanderEffectAvailable &&
                Bot.HasInGraveyard(CardId.DestinyHERODiskCommander);
        if (Card.IsCode(CardId.MysticalSpaceTyphoon))
            return Enemy.GetSpellCount() > 0;
        return false;
    }

    private bool SpellSetForHandLimit()
    {
        return Duel.Phase == DuelPhase.Main2 &&
            Bot.Hand.Count > 6 &&
            Card.IsSpell();
    }
}
