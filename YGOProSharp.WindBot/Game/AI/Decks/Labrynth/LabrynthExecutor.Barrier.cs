namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    private int SelectBarrierType(IList<int> options)
    {
        Dictionary<int, Func<bool>> barrierCheckDict = new Dictionary<int, Func<bool>>
        {
            {HintMsg.RITUAL, DimensionalBarrierForRitual},
            {HintMsg.FUSION, DimensionalBarrierForFusion},
            {HintMsg.SYNCHRO, DimensionalBarrierForSynchro},
            {HintMsg.XYZ, DimensionalBarrierForXyz},
            {HintMsg.PENDULUM, DimensionalBarrierForPendulum},
        };
        dimensionBarrierAnnouncing = true;
        foreach (KeyValuePair<int, Func<bool>> checkPair in barrierCheckDict)
        {
            if (options.Contains(checkPair.Key) && checkPair.Value())
            {
                dimensionBarrierAnnouncing = false;
                dimensionalBarrierAnnouced.Add(checkPair.Key);
                return options.IndexOf(checkPair.Key);
            }
        }
        dimensionBarrierAnnouncing = false;
        List<ClientCard> enemyMonsterList = new List<ClientCard>(Enemy.GetMonsters());
        enemyMonsterList.AddRange(Enemy.GetGraveyardMonsters());
        Dictionary<int, bool> barrierCheckSecondark = new Dictionary<int, bool>
        {
            {HintMsg.RITUAL, enemyMonsterList.Any(card => card.HasType(CardType.Ritual))},
            {HintMsg.FUSION, enemyMonsterList.Any(card => card.HasType(CardType.Fusion))},
            {HintMsg.SYNCHRO, enemyMonsterList.Any(card => card.HasType(CardType.Synchro))},
            {HintMsg.XYZ, enemyMonsterList.Any(card => card.HasType(CardType.Xyz))},
            {HintMsg.PENDULUM, enemyMonsterList.Any(card => card.HasType(CardType.Pendulum))},
        };
        foreach (KeyValuePair<int, bool> checkPair in barrierCheckSecondark)
        {
            if (options.Contains(checkPair.Key) && checkPair.Value)
            {
                dimensionBarrierAnnouncing = false;
                dimensionalBarrierAnnouced.Add(checkPair.Key);
                return options.IndexOf(checkPair.Key);
            }
        }
        List<int> annouceList = new List<int> { HintMsg.XYZ, HintMsg.SYNCHRO, HintMsg.FUSION, HintMsg.PENDULUM, HintMsg.RITUAL };
        foreach (int annouce in annouceList)
        {
            if (options.Contains(annouce))
            {
                return options.IndexOf(annouce);
            }
        }
        return base.OnSelectOption(options);
    }

    public bool DimensionalBarrierActivate()
    {
        if (Duel.Player == 0 && Duel.Turn == 1) return false;
        if (CheckWhetherNegated()) return false;
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>
        {
            {HintMsg.RITUAL, DimensionalBarrierForRitual},
            {HintMsg.FUSION, DimensionalBarrierForFusion},
            {HintMsg.SYNCHRO, DimensionalBarrierForSynchro},
            {HintMsg.XYZ, DimensionalBarrierForXyz},
            {HintMsg.PENDULUM, DimensionalBarrierForPendulum},
        };
        foreach (KeyValuePair<int, Func<bool>> checkType in checkDict)
        {
            if (dimensionalBarrierAnnouced.Contains(checkType.Key)) continue;
            if (checkType.Value()) {
                ResetCooclockEffect(false);
                return true;
            }
        }

        return DefaultOnBecomeTarget();
    }

    public bool DimensionalBarrierForRitual()
    {
        foreach (ClientCard chainCard in Duel.CurrentChain)
        {
            if (chainCard != null && chainCard.Controller == 1 && !chainCard.IsDisabled() && chainCard.HasType(CardType.Ritual)
                && (chainCard.HasType(CardType.Spell) || (chainCard.Location == CardLocation.MonsterZone && !currentNegateMonsterList.Contains(chainCard))))
            {
                if (dimensionBarrierAnnouncing) currentNegateMonsterList.Add(chainCard);
                return true;
            }
        }

        return false;
    }

    public bool DimensionalBarrierForFusion()
    {
        foreach (ClientCard chainCard in Duel.CurrentChain)
        {
            if (chainCard != null && chainCard.Controller == 1 && !chainCard.IsDisabled() && (chainCard.IsFusionSpell()
                || (chainCard.HasType(CardType.Fusion) && chainCard.Location == CardLocation.MonsterZone && !currentNegateMonsterList.Contains(chainCard))))
            {
                if (dimensionBarrierAnnouncing) currentNegateMonsterList.Add(chainCard);
                return true;
            }
        }

        return false;
    }

    public bool DimensionalBarrierForSynchro()
    {
        foreach (ClientCard chainCard in Duel.CurrentChain)
        {
            if (chainCard != null && chainCard.Controller == 1 && !chainCard.IsDisabled()
                && chainCard.HasType(CardType.Synchro) && chainCard.Location == CardLocation.MonsterZone && !currentNegateMonsterList.Contains(chainCard))
            {
                if (dimensionBarrierAnnouncing) currentNegateMonsterList.Add(chainCard);
                return true;
            }
        }
        if (Duel.Player == 1 && !Util.ChainContainsCard(CardId.DestructiveDarumaKarmaCannon) && Enemy.ExtraDeck.Count() > 0)
        {
            bool tunerCheck = false;
            bool nontunerCheck = false;
            foreach (ClientCard monster in Enemy.GetMonsters())
            {
                if (monster.IsFacedown() || monster.HasType(CardType.Xyz | CardType.Link)) continue;
                if (monster.HasType(CardType.Tuner)) tunerCheck = true;
                else nontunerCheck = true;
            }
            if (tunerCheck && nontunerCheck) return true;
        }

        return false;
    }

    public bool DimensionalBarrierForXyz()
    {
        foreach (ClientCard chainCard in Duel.CurrentChain)
        {
            if (chainCard != null && chainCard.Controller == 1 && !chainCard.IsDisabled()
                && chainCard.HasType(CardType.Xyz) && chainCard.Location == CardLocation.MonsterZone && !currentNegateMonsterList.Contains(chainCard))
            {
                if (dimensionBarrierAnnouncing) currentNegateMonsterList.Add(chainCard);
                return true;
            }
        }
        if (Duel.Player == 1 && !Util.ChainContainsCard(CardId.DestructiveDarumaKarmaCannon) && Enemy.ExtraDeck.Count() > 0)
        {
            List<int> existsLevel = new List<int>(6);
            foreach (ClientCard monster in Enemy.GetMonsters())
            {
                if (monster.IsFacedown()) continue;
                if (monster.IsOneForXyz()) return true;
                if (monster.HasType(CardType.Xyz | CardType.Token)) continue;
                int level = monster.Level;
                if (level != 2 && monster.HasType(CardType.Link)) continue;
                if (existsLevel.Contains(level)) return true;
                existsLevel.Add(level);
            }
        }

        return false;
    }

    public bool DimensionalBarrierForPendulum()
    {
        foreach (ClientCard chainCard in Duel.CurrentChain)
        {
            if (chainCard != null && chainCard.Controller == 1 && !chainCard.IsDisabled()
                && chainCard.HasType(CardType.Pendulum) && chainCard.Location == CardLocation.MonsterZone && !currentNegateMonsterList.Contains(chainCard))
            {
                if (dimensionBarrierAnnouncing) currentNegateMonsterList.Add(chainCard);
                return true;
            }
        }

        ClientCard l = Enemy.SpellZone[6];
        ClientCard r = Enemy.SpellZone[7];
        if (l != null && r != null && l.LScale != r.RScale) return true;

        return false;
    }
}
