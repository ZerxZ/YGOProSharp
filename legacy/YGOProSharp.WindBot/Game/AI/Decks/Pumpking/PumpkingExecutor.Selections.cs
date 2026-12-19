namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private IList<ClientCard> SelectFallback(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, cancelable) = prompt;
        if (IsHostileTargetHint(hint)
            && cards != null
            && cards.Any(c => c != null && c.Controller == 1))
        {
            IList<ClientCard> enemyTarget = SelectStrictEnemyTarget(cards, min, max);
            if (enemyTarget != null)
            {
                DebugRoute("GENERIC ENEMY TARGET SAFETY hint=" + hint
                    + " selected="
                    + string.Join(",", enemyTarget.Select(c => c.Id.ToString()).ToArray()));
                return enemyTarget;
            }
        }

        if (!_pumpkingHand.IsPending
            && (hint == HintMsg.ToDeck
                || hint == HintMsg.ToGrave
                || hint == HintMsg.Discard)
            && prompt.AllFromOurHand)
        {
            IList<ClientCard> genericHandSelection =
                SelectGenericHandDisposition(cards, min, max, hint);
            if (genericHandSelection != null)
                return genericHandSelection;
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards,
        int min,
        int max,
        int hint,
        bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var chain = Duel.GetCurrentSolvingChainInfo();
        int activateId = chain?.ActivateId ?? 0;

        // 先处理已承诺的代价和目标。已处理但返回 null 时，不能再尝试其他规则。
        if (TrySelectCostOrSearch(prompt, out var selection)
            || TrySelectRevival(prompt, out selection)
            || TrySelectInterruptTarget(prompt, out selection))
            return selection;

        if (_pumpkingHand.TryChoose(prompt, out var preferred))
            return preferred == null
                ? SelectPumpkingDiscard(cards, min, max)
                : Util.CheckSelectCount([preferred], cards, min, max);

        if (TrySelectRemoval(prompt, activateId, out selection))
            return selection;

        if (IsHublotId(activateId))
            return SelectForHublot(prompt);

        return activateId switch
        {
            CardId.PumpkingTheKingOfGraveGhosts => SelectForPumpkingTheKingOfGraveGhosts(prompt),
            CardId.StareOfTheSnakeHair => SelectForStareOfTheSnakeHair(prompt),
            CardId.EctoplasmicFortification => SelectForEctoplasmicFortification(prompt),
            CardId.DeltaOfInvitation => SelectForDeltaOfInvitation(prompt),
            CardId.FoolishBurial => SelectForFoolishBurial(prompt),
            CardId.OfficiatingReverie => SelectForOfficiatingReverie(prompt),
            CardId.ArmyOfTheHaunted => SelectForArmyOfTheHaunted(prompt),
            CardId.CallOfTheHaunted => SelectForCallOfTheHaunted(prompt),
            CardId.Mezuki => SelectForMezuki(prompt),
            CardId.ChangshiTheSpiridao => SelectForChangshiTheSpiridao(prompt),
            CardId.GreatMammothOfTheNetherworld => SelectForGreatMammothOfTheNetherworld(prompt),
            CardId.EldlichTheGoldenLord => SelectForEldlichTheGoldenLord(prompt, chain),
            CardId.DoomkingBalerdroch => SelectForDoomkingBalerdroch(prompt),
            CardId.PumpkingTheGreatGhostKing => SelectForPumpkingTheGreatGhostKing(prompt),
            CardId.DhampirVampireSheridan => SelectForDhampirVampireSheridan(prompt),
            CardId.OfficiatorOfDoomSamuel => SelectForOfficiatorOfDoomSamuel(prompt),
            CardId.WollowFounderOfTheDrudgeDragons => SelectForWollowFounderOfTheDrudgeDragons(prompt),
            CardId.TheUndyingLegion => SelectUndyingReactiveTarget(cards, min, max),
            CardId.EvolzarLars => SelectEnemyField(cards, min, max),
            CardId.FallenAngelOfTheGoldenLand => SelectForFallenAngelOfTheGoldenLand(prompt),
            CardId.EldlichTheMadGoldenLord => SelectForEldlichTheMadGoldenLord(prompt),
            CardId.FlyingMary => SelectForFlyingMary(prompt),
            CardId.VampireSucker => SelectForVampireSucker(prompt),
            CardId.InfiniteImpermanence => SelectInfiniteImpermanenceTarget(cards, min, max),
            _ => SelectFallback(prompt)
        };
    }
}
