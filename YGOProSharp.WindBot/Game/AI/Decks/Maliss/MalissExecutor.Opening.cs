namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private int GetMMZCount() => Bot.MonsterZone.Take(5).Count(c => c != null);
    private bool HasFreeMMZ() => GetMMZCount() < 5;
    private bool HaveTwoBodies() => Bot.GetMonsterCount() >= 2;
    private bool ShouldFastEndToSPLK() =>
        enemyActivateMaxxC || enemyActivateFuwalos;

    private bool Step1Complete()
    {
        return Bot.HasInMonstersZone(CardId.MalissP_Dormouse)
            && Bot.HasInMonstersZone(CardId.MalissP_WhiteRabbit);
    }

    private bool CanStartStep1()
    {
        if (enemyActivateLancea || ShouldFastEndToSPLK()) return false;
        if (HaveTwoBodies()) return false;
        if (!HasFreeMMZ()) return false;
        bool haveStarterInHand =
                                Bot.HasInHand(CardId.MalissP_Dormouse) ||
                                Bot.HasInHand(CardId.MalissP_WhiteRabbit) ||
                                Bot.HasInHand(CardId.GoldSarcophagus) ||
                                Bot.HasInHand(CardId.TERRAFORMING) ||
                                Bot.HasInHand(CardId.MalissInUnderground);
        return haveStarterInHand;
    }

    private bool CanContinueStep1()
    {
        if (enemyActivateLancea) return false;
        return !HaveTwoBodies() && HasFreeMMZ();
    }

    private int PickMalissTrapToSet()
    {
        int pref;
        if (Duel.Player == 0 && Bot.HasInMonstersZone(CardId.MalissP_Dormouse) && Bot.HasInMonstersZone(CardId.MalissP_WhiteRabbit))
        {
            pref = CardId.MalissC_GWC06;
        }
        else if (Duel.Player == 0 && (Bot.HasInMonstersZoneOrInGraveyard(CardId.MalissQ_RedRansom) || Bot.HasInBanished(CardId.MalissQ_RedRansom)))
        {
            pref = CardId.MalissC_GWC06;
        }
        else if (Duel.Player == 0 && Bot.HasInHand(CardId.MalissP_MarchHare) && !ActiveMarchHare && !ssWhiteRabbit)
        {
            pref = CardId.MalissC_GWC06;
        }
        else if (Duel.Player == 0 && nsBackupplan)
        {
            pref = CardId.MalissC_GWC06;
        }
        else if (Duel.Player == 1)
        {
            pref = CardId.MalissC_MTP07;
        }
        else
        {
            pref = CardId.MalissC_MTP07;
        }
        if (Bot.HasInDeck(pref))
        {
            return pref;
        }

        return 0;
    }

    private bool ActLittleKnight()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SP_LITTLE_KNIGHT, 0))
        {
            List<ClientCard> problemCardList = GetProblematicEnemyCardList(true, selfType: CardType.Monster);
            problemCardList.AddRange(GetDangerousCardinEnemyGrave(false));
            problemCardList.AddRange(GetNormalEnemyTargetList(true, true, CardType.Monster));
            problemCardList.AddRange(Enemy.Graveyard.Where(card => card.HasType(CardType.Monster)).OrderByDescending(card => card.Attack));
            problemCardList.AddRange(Enemy.Graveyard.Where(card => !card.HasType(CardType.Monster)));
            if (problemCardList.Count() > 0)
            {
                AI.SelectCard(problemCardList);
                activatedCardIdList.Add(Card.Id);
                return true;
            }
        }
        else if (ActivateDescription == Util.GetStringId(CardId.SP_LITTLE_KNIGHT, 1))
        {
            ClientCard selfMonster = null;
            foreach (ClientCard target in Bot.GetMonsters())
            {
                if (Duel.ChainTargets.Contains(target) && !escapeTargetList.Contains(target))
                {
                    selfMonster = target;
                    break;
                }
            }
            if (selfMonster == null)
            {
                if (Duel.Player == 1)
                {
                    selfMonster = Bot.GetMonsters().Where(card => card.IsAttack()).OrderBy(card => card.Attack).FirstOrDefault();
                    if (!Util.IsOneEnemyBetterThanValue(selfMonster.Attack, true)) selfMonster = null;
                }
            }
            if (selfMonster != null)
            {
                ClientCard nextMonster = null;
                List<ClientCard> selfTargetList = Bot.GetMonsters().Where(card => card != selfMonster).ToList();
                if (Enemy.GetMonsterCount() == 0 && selfTargetList.Count() > 0)
                {
                    selfTargetList.Sort(CompareUsableAttack);
                    nextMonster = selfTargetList[0];
                    escapeTargetList.Add(nextMonster);
                }
                if (Enemy.GetMonsterCount() > 0)
                {
                    nextMonster = GetBestEnemyMonster(true, true);
                    currentDestroyCardList.Add(nextMonster);
                }
                if (nextMonster != null)
                {
                    AI.SelectCard(selfMonster);
                    AI.SelectNextCard(nextMonster);
                    escapeTargetList.Add(selfMonster);
                    activatedCardIdList.Add(Card.Id + 1);
                    return true;
                }
            }
        }

        return false;
    }

    public int CompareUsableAttack(ClientCard cardA, ClientCard cardB)
        => CompareReadyAttack(cardA, cardB, summonThisTurn);

    private bool Step1_Dormouse_NormalSummon()
    {
        if (!CanStartStep1()) return false;
        if (usedNormalSummon) return false;
        usedNormalSummon = true;
        NSDorMouse = true;
        return true;
    }

    private bool Dormouse_ForMH()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!CanContinueStep1()) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        int pick = 0;
        if (goldstart || undergroundstart)
        {
            pick = Bot.HasInDeck(CardId.MalissP_WhiteRabbit)
                ? CardId.MalissP_WhiteRabbit
                : CardId.MalissP_ChessyCat;
        }
        else
        {
            pick = Bot.HasInDeck(CardId.MalissP_MarchHare)
                ? CardId.MalissP_MarchHare
                : Bot.HasInDeck(CardId.MalissP_WhiteRabbit)
                ? CardId.MalissP_WhiteRabbit
                : CardId.MalissP_ChessyCat;
        }
        if (pick == 0) return false;
        AI.SelectCard(pick);
        return true;
    }

    private bool Step1_WhiteRabbit_SS_FromBanished()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (enemyActivateLancea) return false;
        if (Card.Id != CardId.MalissP_WhiteRabbit) return false;
        if (Card.Location != CardLocation.Removed) return false;
        if (Bot.LifePoints <= 300)
        {
            return false;
        }
        ssWhiteRabbit = true;
        return true;
    }

    private bool Step1_WhiteRabbit_SetTrapOnSummon()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Id != CardId.MalissP_WhiteRabbit) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;

        int trapToSet = PickMalissTrapToSet();
        if (trapToSet == 0) return false;

        if (trapToSet == CardId.MalissC_GWC06)
            gwc06SetThisTurn = true;

        if (trapToSet == CardId.MalissC_MTP07)
            mtp07SetThisTurn = true;

        AI.SelectCard(trapToSet);
        SelectSafeSTZoneAwayFromImperm();
        if (Step1Complete()) step1Done = true;
        return true;
    }

    private bool Step1_WhiteRabbit_NormalSummon()
    {
        if (!CanStartStep1()) return false;
        if (Bot.HasInHand(CardId.MalissP_Dormouse)) return false;
        if (usedNormalSummon) return false;
        usedNormalSummon = true;
        return true;
    }

    private bool Dormouse_SS_FromBanished()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Id != CardId.MalissP_Dormouse) return false;
        if (Card.Location != CardLocation.Removed) return false;
        if (enemyActivateLancea) return false;
        if (Bot.LifePoints <= 300)
        {
            return false;
        }
        ssDormouse = true;
        return true;
    }

    private bool ChessyCat_SS_FromBanished()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Id != CardId.MalissP_ChessyCat) return false;
        if (Card.Location != CardLocation.Removed) return false;
        if (enemyActivateLancea) return false;
        if (Bot.LifePoints <= 300)
        {
            return false;
        }
        ssChessyCat = true;
        return true;
    }

    private bool SummonLittleKnightFast()
    {
        if (!(Bot.HasInMonstersZone(CardId.LinkSpider) || Bot.HasInMonstersZone(CardId.Linguriboh))) return false;
        if (!HaveTwoBodies()) return false;

        var mats = Bot.GetMonsters()
            .Where(c => c != null && c.IsFaceup() && c.HasType(CardType.Effect))
            .OrderBy(c => c.Attack)
            .Take(2).ToList();

        if (mats.Count < 2) return false;

        AI.SelectMaterials(mats);
        step1Done = true;
        return true;
    }

    private bool SPEmer()
    {
        if (Bot.HasInMonstersZone(CardId.FirewallDragon) ||
            Bot.HasInMonstersZone(CardId.AlliedCodeTalkerIgnister) ||
            Bot.HasInMonstersZone(CardId.Apollousa) ||
            Bot.HasInMonstersZone(CardId.AccesscodeTalker))
        {
            return false;
        }
        if (!HaveTwoBodies()) return false;

        var mats = PickLinkMatsMinCount(
                targetLink: 2,
                isEligible: m => m.HasType(CardType.Effect),
                minCount: 2,
                maxCount: 2,
                avoidIds: new[] { CardId.Apollousa, CardId.AlliedCodeTalkerIgnister, CardId.AccesscodeTalker }
            );
        if (mats.Count != 2)
        {
            return false;
        }

        AI.SelectMaterials(mats);
        return true;
    }
}
