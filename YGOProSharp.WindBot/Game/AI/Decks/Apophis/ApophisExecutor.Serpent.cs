namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool ApophisTheSerpentActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (currentSummoningCount + Bot.GetMonsters().Count(c => c.Sequence < 5) >= 5) return false;
        if (Bot.GetSpells().Any(c => c.IsFacedown() && c.IsCode(CardId.ApophisTheSwampDeity) && !infiniteImpermanenceNegatedColumns.Contains(c.Sequence)))
        {
            if (!(Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2))
            {
                return false;
            }
        }
        currentSummoningCount++;
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool SpellNegateActivate()
    {
        if (CheckWhetherNegated() || Duel.LastChainPlayer != 1) return false;

        ClientCard prevChainCard = Util.GetLastChainCard();
        if (prevChainCard != null && !CheckCardShouldNegate(prevChainCard))
        {
            return false;
        }
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool SolemnReportBanishActivate()
    {
        if (SpellNegateActivate())
        {
            ClientCard prevChainCard = Util.GetLastChainCard();
            if (prevChainCard != null && prevChainCard.IsCode(solemnReportBanishIdList))
            {
                return true;
            }
        }
        return false;
    }

    public bool DivineSerpentApophisSpSummonCheck()
    {
        if (Duel.Player != 0) return false;
        bool checkFlag = false;
        // recycle
        if (CheckWhetherCanActivateMonsterEffect(CardAttribute.Earth) && !CheckWhetherNegated(true, true, CardType.Monster)
            && Bot.GetSpellCountWithoutField() < 5)
        {
            checkFlag |= Bot.HasInGraveyard(new List<int> { CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity });
            checkFlag |= !DefaultCheckWhetherBotWillBeBanished(CardType.Trap, CardLocation.MonsterZone);
        }

        // for attack
        checkFlag |= GetBotBestPower(true) <= Util.GetBestPower(Enemy) && Util.GetBestPower(Enemy) < 2800;

        return checkFlag;
    }

    public bool DivineSerpentApophisSpSummon()
    {
        if (!DivineSerpentApophisSpSummonCheck()) return false;
        // select material with different name
        ClientCard apophisTheSerpent = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && c.IsCode(CardId.ApophisTheSerpent));
        ClientCard apophisTheSwampDeity = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && c.IsCode(CardId.ApophisTheSwampDeity));
        AI.SelectMaterials(new List<ClientCard> { apophisTheSerpent, apophisTheSwampDeity }, HintMsg.Release);
        return true;
    }

    public bool DivineSerpentApophisActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (ActivateDescription == Util.GetStringId(CardId.DivineSerpentApophis, 0))
        {
            // set trap
            activatedDivineSerpent1stList.Add(Card);
        }
        else
        {
            // destroy
            List<ClientCard> targetList = GetNormalEnemyTargetList(true, false, CardType.Monster);
            if (targetList.Count() == 0)
            {
                return false;
            }
            activatedDivineSerpent2ndList.Add(Card);
        }
        return true;
    }
}
