namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    public override void OnMove(
        ClientCard card,
        int previousControler,
        int previousLocation,
        int currentControler,
        int currentLocation)
    {
        if (card != null)
        {
            ChainInfo solvingChain = Duel.GetCurrentSolvingChainInfo();
            if (previousControler == 1 &&
                previousLocation == (int)CardLocation.Hand &&
                currentControler == 1 &&
                currentLocation == (int)CardLocation.Removed &&
                solvingChain != null &&
                solvingChain.ActivatePlayer == 0 &&
                solvingChain.IsActivateCode(CardId.PSYFramelordOmega))
            {
                _omegaBanishedEnemyCard = card;
            }
            else if (card.Equals(_omegaBanishedEnemyCard) &&
                currentLocation != (int)CardLocation.Removed)
            {
                _omegaBanishedEnemyCard = null;
            }
        }

        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    private bool PSYFramelordOmegaEffect()
    {
        if (Card.Location == CardLocation.Grave) return ShuffleOmegaTarget();
        if (Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == Util.GetStringId(CardId.PSYFramelordOmega, 1) || Duel.Phase == DuelPhase.Standby)
            return ReturnBanishedCard();
        return Enemy.GetHandCount() > 0 &&
            (Duel.Player == 1 || Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2 || DefaultOnBecomeTarget());
    }

    private bool ShuffleOmegaTarget()
    {
        var target = Enemy.Graveyard.Where(card => card != null)
            .OrderByDescending(card => card.IsMonster())
            .ThenByDescending(card => card.GetDefensePower())
            .FirstOrDefault();
        if (target == null && Bot.Deck.Count <= 8)
            target = Bot.Graveyard.Where(card => card != null && card != Card
                    && !card.IsCode(CardId.MetalfoesFusion, CardId.GalaxyCyclone))
                .OrderBy(GetMaterialPriority).FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool ReturnBanishedCard()
    {
        var target = _omegaBanishedEnemyCard;
        if (target == null || !Enemy.Banished.Contains(target) || !target.IsFaceup())
            target = Bot.Banished.Where(card => card != null && card.IsFaceup())
                .OrderBy(GetMaterialPriority).FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }
}
