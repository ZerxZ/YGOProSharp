namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool NibiruThePrimalBeingActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Duel.Player == 0 || Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasType(CardType.Synchro)))
        {
            return false;
        }

        if (Util.GetBestAttack(Enemy) > Util.GetBestAttack(Bot))
        {
            // end main phase
            if ((CurrentTiming & hintTimingMainEnd) != 0)
            {
                SelectNibiruPosition();
                return true;
            }

            // avoid Baronne de Fleur
            List<ClientCard> tunerList = Enemy.GetMonsters().Where(card => card.IsFaceup() && card.IsTuner() && !card.HasType(CardType.Xyz | CardType.Link)).ToList();
            List<ClientCard> nonTunerList = Enemy.GetMonsters().Where(card => card.IsFaceup() && !card.IsTuner() && !card.HasType(CardType.Xyz | CardType.Link)).ToList();
            foreach (ClientCard tuner in tunerList)
            {
                foreach (ClientCard nonTuner in nonTunerList)
                {
                    if (tuner.Level + nonTuner.Level == 10)
                    {
                        SelectNibiruPosition();
                        return true;
                    }
                }
            }
        }

        return false;
    }

    public void SelectNibiruPosition()
    {
        int totalAttack = Bot.GetMonsters().Where(card => card.IsFaceup()).Sum(m => (int?)m.Attack) ?? 0;
        totalAttack += Enemy.GetMonsters().Where(card => card.IsFaceup()).Sum(m => (int?)m.Attack) ?? 0;
        Logger.DebugWriteLine("Nibiru token attack: " + totalAttack.ToString());
        if (totalAttack >= 3000)
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            AI.SelectPosition(CardPosition.FaceUpDefence);
        }
        else
        {
            AI.SelectPosition(CardPosition.FaceUpAttack);
            AI.SelectPosition(CardPosition.FaceUpAttack);
        }
    }

    public bool AshBlossomActivate()
    {
        if (CheckWhetherNegated() || !CheckLastChainShouldNegated()) return false;
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard()?.IsCode(_CardId.MaxxC) == true && CheckAtAdvantage())
            return false;
        if (!DefaultAshBlossomAndJoyousSpring()) return false;
        CheckDeactiveFlag();
        return true;
    }

    public bool MaxxCActivate()
    {
        if (CheckWhetherNegated() || Duel.LastChainPlayer == 0) return false;
        return DefaultMaxxC();
    }

    public bool EffectVeilerActivate()
    {
        if (CheckWhetherNegated()) return false;

        List<ClientCard> shouldNegateList = GetMonsterListForTargetNegate(true);
        if (shouldNegateList.Count() > 0)
        {
            ClientCard target = shouldNegateList[0];
            currentNegateMonsterList.Add(target);
            AI.SelectCard(target);
            return true;
        }

        return false;
    }
}
