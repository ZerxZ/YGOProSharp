namespace WindBot.Game.AI.Decks;

internal partial class RainbowExecutor
{
    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        ClientCard currentChainCard = Duel.GetCurrentChainCard();
        if (currentChainCard != null &&
            currentChainCard.Controller == 0 &&
            currentChainCard.IsCode(CardId.LightningChidori) &&
            hint == HintMsg.ToDeck)
        {
            ClientCard target = Util.GetProblematicEnemyCard();
            if (target == null || !cards.Contains(target))
                target = Util.GetBestEnemyCard();
            if (target != null && cards.Contains(target))
                return Util.CheckSelectCount(
                    new List<ClientCard> { target }, cards, min, max);
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (Bot.HasInMonstersZone(CardId.Number37HopeWovenDragonSpiderShark, true, true))
                attacker.RealPower = attacker.RealPower + 1000;
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
    {
        // 救援兔拉出的同名怪兽应成对用作素材。
        foreach (var first in cards)
        {
            var second = cards.FirstOrDefault(other => other != first && first.IsCode(other.Id));
            if (second != null) return Util.CheckSelectCount([first, second], cards, min, max);
        }
        return Util.CheckSelectCount([], cards, min, max);
    }

    private bool TrapSet()
    {
        return !Bot.HasInMonstersZone(CardId.Number59CrookedCook, true, true);
    }
}
