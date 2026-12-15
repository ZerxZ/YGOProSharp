namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor : Executor
{
    protected DefaultExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        AddExecutor(ExecutorType.Activate, _CardId.ChickenGame, DefaultChickenGame);
        AddExecutor(ExecutorType.Activate, _CardId.VaylantzWorld_ShinraBansho, DefaultVaylantzWorld_ShinraBansho);
        AddExecutor(ExecutorType.Activate, _CardId.VaylantzWorld_KonigWissen, DefaultVaylantzWorld_KonigWissen);
        AddExecutor(ExecutorType.Activate, _CardId.SantaClaws);
        AddExecutor(ExecutorType.SpellSet, DefaultSetForDiabellze);
    }

    public override bool OnPreActivate(ClientCard card)
    {
        ClientCard lastChain = Util.GetLastChainCard();
        if (lastChain != null && Duel.Phase == DuelPhase.Standby &&
            lastChain.IsCode(
                _CardId.SandaionTheTimelord,
                _CardId.GabrionTheTimelord,
                _CardId.MichionTheTimelord,
                _CardId.ZaphionTheTimelord,
                _CardId.HailonTheTimelord,
                _CardId.RaphionTheTimelord,
                _CardId.SadionTheTimelord,
                _CardId.MetaionTheTimelord,
                _CardId.KamionTheTimelord,
                _CardId.LazionTheTimelord
                ))
            return false;
        if ((card.Location == CardLocation.Hand || card.Location == CardLocation.SpellZone && card.IsFacedown()) &&
            (card.IsSpell() && DefaultSpellWillBeNegated(card) || card.IsTrap() && DefaultTrapWillBeNegated(card)))
            return false;
        return true;
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (AI.HaveSelectedPosition())
            return 0;
        return CardDatabase.Get(cardId)?.Attack == 0 ? CardPosition.FaceUpDefence : 0;
    }

    public override bool OnSelectMonsterSummonOrSet(ClientCard card) =>
        card.Level <= 4 && !Bot.GetMonsters().Any(m => m.IsFaceup()) && Util.IsAllEnemyBetterThanValue(card.Attack, true);

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        ChainInfo currentSolving = Duel.GetCurrentSolvingChainInfo();
        if (currentSolving != null &&
            currentSolving.IsActivateCode(_CardId.DogmatikaAlbaZoa) &&
            currentSolving.ActivatePlayer == 1)
        {
            Logger.DebugWriteLine("Dogmatika Alba Zoa solved");
            List<ClientCard> extraDeck = new List<ClientCard>(Bot.ExtraDeck);
            int shuffleCount = extraDeck.Count;
            while (shuffleCount-- > 1)
            {
                int index = WindBotRuntime.Random.Next(extraDeck.Count);
                ClientCard tempCard = extraDeck[shuffleCount];
                extraDeck[shuffleCount] = extraDeck[index];
                extraDeck[index] = tempCard;
            }

            return Util.CheckSelectCount(extraDeck, cards, min, max);
        }

        return null;
    }
}
