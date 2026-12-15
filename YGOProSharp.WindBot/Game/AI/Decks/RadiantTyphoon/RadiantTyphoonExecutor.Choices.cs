namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    public override int OnSelectOption(IList<int> options)
    {
        int selected;

        ChainInfo solvingChain = Duel.GetCurrentSolvingChainInfo();
        if (solvingChain != null && solvingChain.IsActivateCode(CardId.AlbionTheBrandedDragon))
        {
            // 1153 = Set, 1190 = Add to hand. Preserve the interruption for
            // the opponent's turn whenever the server offers a legal Set.
            selected = options.IndexOf(1153);
            if (selected >= 0)
            {
                return selected;
            }
            selected = options.IndexOf(1190);
            if (selected >= 0)
            {
                return selected;
            }
        }

        if (ContainsOption(options, CardId.TheFallenTheVirtuous, 1, 2))
        {
            // Deck-specific policy: use the destruction branch to start the
            // Albion/Ecclesia resource loop; the shared name once-per-turn
            // makes the revival branch substantially less valuable here.
            selected = GetOptionIndex(options, CardId.TheFallenTheVirtuous, 1);
            if (selected >= 0)
            {
                return selected;
            }
        }

        foreach (int id in QuickPlayOptionOrder)
        {
            if (!ContainsOption(options, id, 2, 3)) continue;
            selected = SelectQuickPlayOption(options, id);
            if (selected >= 0) return selected;
        }

        if (ContainsOption(options, CardId.PhantomFortressEnterblathnir, 1, 2, 3, 4))
        {
            if (Duel.Turn <= 1 && Enemy.Hand.Count > 0)
            {
                selected = GetOptionIndex(options, CardId.PhantomFortressEnterblathnir, 2);
                if (selected >= 0)
                {
                    return selected;
                }
            }
            if (Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
            {
                selected = GetOptionIndex(options, CardId.PhantomFortressEnterblathnir, 1);
                if (selected >= 0)
                {
                    return selected;
                }
            }
            selected = GetOptionIndex(options, CardId.PhantomFortressEnterblathnir, 3);
            if (selected >= 0)
            {
                return selected;
            }
            selected = GetOptionIndex(options, CardId.PhantomFortressEnterblathnir, 4);
            if (selected >= 0)
            {
                return selected;
            }
        }

        return base.OnSelectOption(options);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.FavoriteHEROFlameWingman, 2))
        {
            return CanSummonFromHandAfterPurulia() && Bot.GetMonsterCount() < 5 &&
                Bot.Hand.Any(c => c.IsCode(CardId.RadiantTyphoonMeghala,
                    CardId.RadiantTyphoonSwen, CardId.RadiantTyphoonDachs));
        }
        if (desc == Util.GetStringId(CardId.RadiantTyphoonVaruroonTheVibrantVortex, 3))
        {
            ChainInfo enemyMonsterEffect = Duel.CurrentChainInfo.LastOrDefault(info =>
                info.ActivatePlayer == 1 && (info.ActivateType & (int)CardType.Monster) != 0);
            return enemyMonsterEffect != null && enemyMonsterEffect.RelatedCard != null &&
                enemyMonsterEffect.RelatedCard.IsOnField();
        }
        return base.OnSelectYesNo(desc);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (cardId == CardId.RadiantTyphoonVaruroonTheVibrantVortex &&
            positions.Contains(CardPosition.FaceUpDefence))
        {
            return CardPosition.FaceUpDefence;
        }
        if (cardId == CardId.RadiantTyphoonMeghala && Duel.Turn <= 1 &&
            positions.Contains(CardPosition.FaceUpDefence))
        {
            return CardPosition.FaceUpDefence;
        }
        return base.OnSelectPosition(cardId, positions);
    }
}
