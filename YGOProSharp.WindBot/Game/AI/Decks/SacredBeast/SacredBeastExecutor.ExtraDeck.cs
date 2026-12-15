namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool Repos()
    {
        bool enemyBetter = Util.IsAllEnemyBetter(true);

        if (Card.IsAttack() && enemyBetter)
            return true;
        if (Card.IsFacedown())
            return true;
        if (Card.IsDefense() && !enemyBetter && Card.Attack >= Card.Defense)
            return true;
        if (Card.IsAttack() && Card.IsCode(CardId.MartyrOfTheSacredBeasts))
            return true;
        if (Card == null || Card.IsFacedown()) return false;
        if (Card.HasType(CardType.Link)) return false;

        return false;
    }

    private bool VarudrasActivate()
    {
        if (CheckWhetherNegated()) return false;

        List<ClientCard> targetList = GetNormalEnemyTargetList(true, true);
        int desc = ActivateDescription;
        int d1 = Util.GetStringId(CardId.VarudrasTheFinalBringer, 1);
        int d2 = Util.GetStringId(CardId.VarudrasTheFinalBringer, 2);

        var enemyPick = targetList.FirstOrDefault(c => c != null && c.Controller == 1);

        if (desc == d1 && Duel.LastChainPlayer == 1 && Duel.CurrentChain.Count > 0)
        {
            if (!CheckLastChainShouldNegated()) return false;
            return true;
        }

        if (desc == d1 || desc == d2 || desc == -1)
        {
            List<ClientCard> enemyTargets = GetNormalEnemyTargetList(true, true)
                                            .Where(c => c != null && c.Controller == 1)
                                            .ToList();

            if (enemyTargets.Count == 0)
                return false;

            AI.SelectCard(enemyTargets);
            return true;
        }

        return false;
    }

    public bool SPLittleKnightActivate()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 0))
        {
            // banish card
            List<ClientCard> problemCardList = GetProblematicEnemyCardList(true, selfType: CardType.Monster);
            problemCardList.AddRange(GetNormalEnemyTargetList(true, true, CardType.Monster));
            problemCardList.AddRange(Enemy.Graveyard.Where(card => card.HasType(CardType.Monster)).OrderByDescending(card => card.Attack));
            problemCardList.AddRange(Enemy.Graveyard.Where(card => !card.HasType(CardType.Monster)));
            AI.SelectCard(problemCardList);
            return true;
        }
        else if (ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 1))
        {
            ClientCard selfMonster = null;
            foreach (ClientCard target in Bot.GetMonsters())
            {
                if (Duel.ChainTargets.Contains(target))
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
                    if (selfMonster != null && !Util.IsOneEnemyBetterThanValue(selfMonster.Attack, true)) selfMonster = null;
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
                }
                if (Enemy.GetMonsterCount() > 0)
                {
                    nextMonster = GetProblematicEnemyMonster(0, true, false, CardType.Monster);
                }
                if (nextMonster != null)
                {
                    AI.SelectCard(selfMonster);
                    AI.SelectNextCard(nextMonster);
                    return true;
                }
            }
        }

        return false;
    }

    public bool SPLittleKnightSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster)) return false;

        bool forceForZone = ShouldForceSPLittleKnightForZone();

        if (!forceForZone && !HasSPLittleKnightTargetNow())
            return false;

        List<ClientCard> materials = PickSPLittleKnightMaterials();

        if (materials.Count < 2) return false;

        spLittleKnightMaterialPlan = materials.Take(2).ToList();
        resolvingSPLittleKnightSummon = true;

        AI.SelectMaterials(spLittleKnightMaterialPlan);
        return true;
    }

    private List<ClientCard> PickSPLittleKnightMaterials()
    {
        return Bot.GetMonsters()
            .Where(c => c != null
                && c.IsFaceup()
                && c.HasType(CardType.Effect))
            .Select(c => new
            {
                Card = c,
                Score = SPLittleKnightMaterialScore(c)
            })
            .Where(x => x.Score < 9999)
            .OrderBy(x => x.Score)
            .Select(x => x.Card)
            .Take(2)
            .ToList();
    }

    private int SPLittleKnightMaterialScore(ClientCard card)
    {
        if (card == null) return 9999;
        if (card.Level == 10 && card.HasSetcode(SetcodeSacredBeast))
            return 9999;

        if (card.IsCode(
            CardId.PhantasmalSacredBeastsOfChaos,
            CardId.VarudrasTheFinalBringer,
            CardId.ThunderDragonColossus,
            CardId.SuperdreadnoughtRailCannonGustavRocket,
            CardId.SuperdreadnoughtRailCannonGustavMax))
            return 9999;

        if (card.IsCode(CardId.TheOrchestratorOfTheSacredBeasts) && Bot.HasInExtra(CardId.ThunderDragonColossus))
            return 9999;

        if (card.IsCode(CardId.MartyrOfTheSacredBeasts))
            return 1;

        if (card.IsCode(CardId.Linkuriboh))
            return 2;

        if (card.IsCode(CardId.TheOrchestratorOfTheSacredBeasts))
            return 30;

        return 50;
    }

    public int CompareUsableAttack(ClientCard cardA, ClientCard cardB)
    {
        if (cardA == null && cardB == null)
            return 0;
        if (cardA == null)
            return -1;
        if (cardB == null)
            return 1;
        int powerA = (cardA.IsDefense()) ? 0 : cardA.Attack;
        int powerB = (cardB.IsDefense()) ? 0 : cardB.Attack;
        if (powerA < powerB)
            return -1;
        if (powerA == powerB)
            return CardContainer.CompareCardLevel(cardA, cardB);
        return 1;
    }
}
