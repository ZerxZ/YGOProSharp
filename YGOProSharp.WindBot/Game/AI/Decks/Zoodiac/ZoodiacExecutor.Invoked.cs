namespace WindBot.Game.AI.Decks;

internal partial class ZoodiacExecutor
{
    private bool PhotonThrasherSummon()
    {
        return Bot.HasInHand(CardId.AleisterTheInvoker)
            && !Bot.HasInHand(CardId.Ratpier)
            && !Bot.HasInHand(CardId.Thoroughblade);
    }

    private bool AleisterTheInvokerEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (!(Duel.Phase == DuelPhase.BattleStep
                || Duel.Phase == DuelPhase.BattleStart
                || Duel.Phase == DuelPhase.Damage))
                return false;
            return Duel.Player == 0
                || Util.IsOneEnemyBetter();
        }
        return true;
    }

    private bool InvocationEffect()
    {
        if (Card.Location == CardLocation.Grave) return true;
        // 同属性优先消耗对方墓地的素材。
        var graveyards = Enemy.Graveyard.Concat(Bot.Graveyard).Where(card => card != null).ToList();
        var aleister = graveyards.FirstOrDefault(card => card.IsCode(CardId.AleisterTheInvoker));
        var candidates = graveyards.Where(card => card != aleister);
        var material = candidates.FirstOrDefault(card => card.HasAttribute(CardAttribute.Light))
            ?? candidates.FirstOrDefault(card => card.HasAttribute(CardAttribute.Earth));
        if (material == null) return false;

        AI.SelectCard(material.HasAttribute(CardAttribute.Light) ? CardId.InvokedMechaba : CardId.InvokedMagellanica);
        var materials = new List<ClientCard>();
        if (aleister != null) materials.Add(aleister);
        materials.Add(material);
        AI.SelectMaterials(materials);
        AI.SelectPosition(CardPosition.FaceUpAttack);
        return true;
    }
}
