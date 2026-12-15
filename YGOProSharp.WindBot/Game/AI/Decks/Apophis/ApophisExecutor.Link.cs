namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool SPLittleKnightActivate()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 0))
        {
            // banish card
            List<ClientCard> problemCardList = GetProblematicEnemyCardList(true, selfType: CardType.Monster);
            problemCardList.AddRange(GetNormalEnemyTargetList(true, true, CardType.Monster));
            problemCardList.AddRange(Enemy.Graveyard.Where(card => card.HasType(CardType.Monster)).OrderByDescending(card => card.Attack));
            problemCardList.AddRange(Enemy.Graveyard.Where(card => !card.HasType(CardType.Monster)));
            if (problemCardList.Count() > 0)
            {
                activatedCardIdList.Add(Card.Id);
                return true;
            }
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
                }
                if (Enemy.GetMonsterCount() > 0)
                {
                    nextMonster = GetProblematicEnemyMonster(0, true, false, CardType.Monster);
                }
                if (nextMonster != null)
                {
                    SPLittleKnightRemoveStep = 1;
                    activatedCardIdList.Add(Card.Id + 1);
                    return true;
                }
            }
        }

        return false;
    }

    public bool SPLittleKnightSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster, true) || !CheckWhetherCanActivateMonsterEffect(CardAttribute.Dark)) return false;

        List<ClientCard> effectMonsters = Bot.GetMonsters().Where(c => c.IsFaceup() && c.HasType(CardType.Effect)
            && (!c.IsCode(CardId.SilhouhatteRabbit) || !summonThisTurn.Contains(c))
            ).OrderBy(c => c.GetDefensePower()).ToList();

        // summon to remove problem cards
        if (SPLittleKnightSummonCheck() || Util.IsTurn1OrMain2() && (Enemy.GetMonsterCount() + Enemy.GetSpellCount() + Enemy.Graveyard.Count > 0))
        {
            ClientCard extraMonster = null;
            ClientCard otherMonster = null;
            foreach (ClientCard monster in effectMonsters)
            {
                // skip important monster if needed
                if (Util.IsTurn1OrMain2() && monster.IsCode(new List<int> { CardId.BaronneDeFleur, CardId.SwordsoulSupremeSovereignChengying, CardId.DivineSerpentApophis }))
                {
                    continue;
                }

                if (monster.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
                {
                    if (extraMonster != null)
                    {
                        otherMonster = monster;
                    }
                    else
                    {
                        extraMonster = monster;
                    }
                }
                else
                {
                    otherMonster = monster;
                }

                if (extraMonster != null && otherMonster != null)
                {
                    break;
                }
            }

            if (extraMonster != null && otherMonster != null)
            {
                AI.SelectMaterials(new List<ClientCard> { extraMonster, otherMonster });
                return true;
            }
        }

        return false;
    }

    public bool SPLittleKnightSummonCheck(bool ignoreMaterialCheck = false)
    {
        if (CheckWhetherNegated(true, true, CardType.Monster, true)
            || !CheckWhetherCanActivateMonsterEffect(CardAttribute.Dark)
            || lodeSpSummonEffectResolved) return false;
        // banish card
        List<ClientCard> problemCardList = GetProblematicEnemyCardList(true, selfType: CardType.Monster, ignoreSpells: !Util.IsTurn1OrMain2());
        bool summonFlag = problemCardList.Count() > 0;
        ClientCard problematicEnemyMonster = GetProblematicEnemyMonster(0, true, false, CardType.Monster);
        if (problematicEnemyMonster != null)
        {
            summonFlag = true;
        }
        if (summonFlag)
        {
            if (ignoreMaterialCheck)
            {
                return true;
            }
            // check material
            return Bot.GetMonsters().Any(c => c.IsFaceup() && c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)
                && (!c.IsCode(CardId.SilhouhatteRabbit) || !summonThisTurn.Contains(c)))
                && Bot.GetMonsters().Count(c => c.IsFaceup() && c.HasType(CardType.Effect)) >= 2;
        }

        return false;
    }

    public bool SilhouhatteRabbitActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (ActivateDescription == Util.GetStringId(CardId.SilhouhatteRabbit, 0) || ActivateDescription == -1)
        {
            // set
            // default to true
            activatedCardIdList.Add(Card.Id);
            return true;
        }
        else
        {
            // destroy
            List<ClientCard> targetList = GetNormalEnemySpellTargetList(true, false, CardType.Monster, false);
            if (targetList.Count() > 0)
            {
                activatedCardIdList.Add(Card.Id + 1);
                return true;
            }
        }
        return false;
    }

    public bool SilhouhatteRabbitSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster, true) || !CheckWhetherCanActivateMonsterEffect(CardAttribute.Light)) return false;
        if (!SilhouhatteRabbitSummonCheck()) return false;
        // select material
        ClientCard anubis = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && c.IsCode(CardId.AnubisTheLastJudge));
        List<ClientCard> materialList = new List<ClientCard> { };
        if (anubis != null)
        {
            materialList.Add(anubis);
        }
        // select remain material
        List<ClientCard> effectMonsters = Bot.GetMonsters().Where(c => c.IsFaceup() && c.HasType(CardType.Effect)
            && (!c.IsCode(CardId.SilhouhatteRabbit) || !summonThisTurn.Contains(c))
            ).OrderBy(c => c.GetDefensePower()).ToList();
        if (effectMonsters.Count() > 0)
        {
            foreach (ClientCard monster in effectMonsters)
            {
                // skip important monster if needed
                if (monster.IsCode(new List<int> { CardId.BaronneDeFleur, CardId.SwordsoulSupremeSovereignChengying, CardId.DivineSerpentApophis, CardId.SPLittleKnight }))
                {
                    continue;
                }
                materialList.Add(monster);
                if (materialList.Count() >= 2)
                {
                    break;
                }
            }
        }

        if (materialList.Count() >= 2)
        {
            AI.SelectMaterials(materialList);
            return true;
        }
        return false;
    }

    public bool SilhouhatteRabbitSummonCheck(bool ignoreMaterialCheck = false)
    {
        if (CheckWhetherNegated(true, true, CardType.Monster, true)
            || !CheckWhetherCanActivateMonsterEffect(CardAttribute.Light)
            || lodeSpSummonEffectResolved) return false;

        List<ClientCard> problemCardList = GetProblematicEnemyCardList(true, selfType: CardType.Monster);
        if (problemCardList.Count() > 0)
        {
            return false;
        }
        int remainApophisCount = Bot.GetCardCountInDeck(CardId.ApophisTheSwampDeity);
        if (remainApophisCount == 0)
        {
            return false;
        }
        if (Bot.Hand.Any(c => c.IsCode(CardId.ApophisTheSwampDeity)) || Bot.GetSpells().Any(c => c.IsCode(CardId.ApophisTheSwampDeity) && c.IsFacedown()))
        {
            return false;
        }
        if (activatedCardIdList.Contains(CardId.SilhouhatteRabbit))
        {
            return false;
        }
        if (ignoreMaterialCheck)
        {
            return true;
        }
        return Bot.GetMonsters().Count(c => c.IsFaceup() && c.HasType(CardType.Effect)
            && (!c.IsCode(CardId.SilhouhatteRabbit) || !summonThisTurn.Contains(c))) >= 2;
    }

    public bool LinkSpiderSummon()
    {
        // check whether monster is enough
        int monsterCount = Bot.GetMonsterCount() + Duel.MainPhase.ActivableCards.Count(c => c.IsOnField() && c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity));
        if (monsterCount < 2)
        {
            return false;
        }

        // summon little knight check
        if (Bot.ExtraDeck.Any(c => c.IsCode(CardId.SPLittleKnight)))
        {
            if (SPLittleKnightSummonCheck())
            {
                return false;
            }
            if (SPLittleKnightSummonCheck(true))
            {
                return true;
            }
        }
        // summon silhouhatte rabbit check
        if (Bot.ExtraDeck.Any(c => c.IsCode(CardId.SilhouhatteRabbit)))
        {
            if (SilhouhatteRabbitSummonCheck())
            {
                return false;
            }
            if (SilhouhatteRabbitSummonCheck(true))
            {
                return true;
            }
        }
        return false;
    }
}
