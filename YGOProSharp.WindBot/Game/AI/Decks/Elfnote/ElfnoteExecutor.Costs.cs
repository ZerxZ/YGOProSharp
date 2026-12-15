namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public ClientCard GetFieldCostMonster(bool forWhite7, bool forWhite10, bool preferThousandSpear, CardAttribute avoidAttribute = 0, bool forNegate = false, bool allowHandTriggers = false)
    {
        if (preferThousandSpear)
        {
            ClientCard spear = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.ThousandSpearDragon));
            if (spear != null && CostAttributeOk(spear, forWhite7, forWhite10, avoidAttribute))
                return spear;
        }

        // Our turn: unused Medius (① and ② still available) before Mulcharmy, so GY ② can continue.
        // Enemy turn Red Field must not dump a Medius that can still GY ②.
        if (Duel.Player == 0)
        {
            ClientCard unusedMediusFirst = Bot.Hand.FirstOrDefault(c => c != null && c.IsCode(CardId.MediusTheInnocent)
                && !activatedCardIdList.Contains(CardId.MediusTheInnocent)
                && !activatedCardIdList.Contains(CardId.MediusTheInnocent + 1)
                && CostAttributeOk(c, forWhite7, forWhite10, avoidAttribute));
            if (unusedMediusFirst != null) return unusedMediusFirst;
        }

        ClientCard mulcharmy = Bot.Hand.FirstOrDefault(c => c != null && c.IsCode(_CardId.MulcharmyFuwalos, _CardId.MulcharmyPurulia, _CardId.MulcharmyNyalus));
        if (mulcharmy != null && CostAttributeOk(mulcharmy, forWhite7, forWhite10, avoidAttribute)) return mulcharmy;

        if (Bot.GetMonsterCount() > 0)
        {
            ClientCard thief = Bot.Hand.FirstOrDefault(c => c != null && c.IsCode(CardId.GreatRighteousThief));
            if (thief != null && CostAttributeOk(thief, forWhite7, forWhite10, avoidAttribute)) return thief;
        }

        ClientCard usedBlue = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.ElvenotesBlue) && activatedCardIdList.Contains(CardId.ElvenotesBlue));
        if (usedBlue != null && CostAttributeOk(usedBlue, forWhite7, forWhite10, avoidAttribute)) return usedBlue;

        ClientCard usedRed = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.ElvenotesRed) && IsUsedElvenotesBody(c));
        if (usedRed != null && CostAttributeOk(usedRed, forWhite7, forWhite10, avoidAttribute)) return usedRed;

        ClientCard usedYellow = Bot.GetMonsters().FirstOrDefault(c => c != null && c.IsCode(CardId.ElvenotesYellow) && activatedCardIdList.Contains(CardId.ElvenotesYellow));
        if (usedYellow != null && CostAttributeOk(usedYellow, forWhite7, forWhite10, avoidAttribute)
            && !ShouldKeepSixStarForChickenPlus3())
            return usedYellow;

        ClientCard unusedMedius = Bot.Hand.FirstOrDefault(c => c != null && c.IsCode(CardId.MediusTheInnocent)
            && !activatedCardIdList.Contains(CardId.MediusTheInnocent + 1)
            && CostAttributeOk(c, forWhite7, forWhite10, avoidAttribute));
        if (unusedMedius != null) return unusedMedius;

        // Wind ② already used: field Wind is fodder. WIND attr still allows FIRE chicken from Green Field.
        if (activatedCardIdList.Contains(CardId.ElvenotesWind + 1))
        {
            ClientCard usedWind = Bot.GetMonsters().FirstOrDefault(c => c != null
                && c.IsCode(CardId.ElvenotesWind)
                && CostAttributeOk(c, forWhite7, forWhite10, avoidAttribute));
            if (usedWind != null) return usedWind;
        }

        if (forNegate)
        {
            ClientCard wind = Bot.Hand.Concat(Bot.GetMonsters()).FirstOrDefault(c => c != null
                && c.IsCode(CardId.ElvenotesWind) && CostAttributeOk(c, forWhite7, forWhite10, avoidAttribute));
            if (wind != null) return wind;
            ClientCard unusedSix = Bot.Hand.Concat(Bot.GetMonsters()).FirstOrDefault(c => c != null
                && c.IsCode(CardId.ElvenotesBlue, CardId.ElvenotesYellow, CardId.ElvenotesRed)
                && CostAttributeOk(c, forWhite7, forWhite10, avoidAttribute));
            if (unusedSix != null) return unusedSix;
        }

        foreach (ClientCard monster in Bot.Hand.Concat(Bot.GetMonsters()))
        {
            if (monster == null || !monster.IsMonster()) continue;
            if (monster.IsCode(CardId.ElvenotesWind, CardId.JailChicken, CardId.ElvenotesRed) && !IsUsedElvenotesBody(monster)
                && !forNegate)
                continue;
            if (monster.IsCode(CardId.MediusTheInnocent) && monster.Location == CardLocation.MonsterZone
                && !activatedCardIdList.Contains(CardId.MediusTheInnocent + 1))
                continue;
            if (monster.IsCode(_CardId.MaxxC, _CardId.AshBlossom, _CardId.LockBird, _CardId.EffectVeiler)
                && !allowHandTriggers)
                continue;
            if (monster.IsCode(CardId.White7, CardId.White10) || monster.HasType(CardType.Synchro))
                continue;
            if (ShouldKeepSixStarForChickenPlus3() && monster.Location == CardLocation.MonsterZone
                && IsElvenotesSixStar(monster))
                continue;
            if (CostAttributeOk(monster, forWhite7, forWhite10, avoidAttribute))
                return monster;
        }
        return null;
    }

    public bool CostAttributeOk(ClientCard cost, bool forWhite7, bool forWhite10, CardAttribute avoidAttribute = 0)
    {
        if (cost == null) return false;
        if (CheckWhetherBotWillBeBanished(cost)) return false;
        if (avoidAttribute != 0 && cost.HasAttribute(avoidAttribute)) return false;
        if (forWhite7 && cost.HasAttribute(CardAttribute.Fire)) return false;
        if (forWhite10 && cost.HasAttribute(CardAttribute.Light)) return false;
        return true;
    }

    /// <summary>
    /// Red Field cost original attribute must differ from the chosen GY Elvenotes
    /// (script c24092792: GetOriginalAttribute). Do not lock Fire and Light together:
    /// White 7 is FIRE, White 10 is LIGHT, Wind / Great Righteous Thief are WIND and can revive either.
    /// </summary>
    public ClientCard GetRedFieldCostMonster(bool canWhite7, bool canWhite10, bool preferSpear, bool forNegate, CardAttribute avoidAttribute = 0)
    {
        if (forNegate)
        {
            if (canWhite10)
            {
                ClientCard cost10 = GetFieldCostMonster(false, true, preferSpear, avoidAttribute, forNegate);
                if (cost10 != null) return cost10;
            }
            if (canWhite7)
            {
                ClientCard cost7 = GetFieldCostMonster(true, false, preferSpear, avoidAttribute, forNegate);
                if (cost7 != null) return cost7;
            }
            return GetFieldCostMonster(false, false, preferSpear, avoidAttribute, forNegate);
        }

        if (canWhite7)
        {
            ClientCard cost7 = GetFieldCostMonster(true, false, preferSpear, avoidAttribute, forNegate);
            if (cost7 != null) return cost7;
        }
        if (canWhite10)
        {
            ClientCard cost10 = GetFieldCostMonster(false, true, preferSpear, avoidAttribute, forNegate);
            if (cost10 != null) return cost10;
        }
        return GetFieldCostMonster(false, false, preferSpear, avoidAttribute, forNegate);
    }

    public bool IsGreenFieldEndBoardCost(ClientCard cost)
    {
        if (cost == null) return true;
        if (cost.HasType(CardType.Synchro)) return true;
        return cost.IsCode(CardId.White7, CardId.White10, CardId.ThousandSpearDragon, CardId.CrystalWing,
            CardId.PSYFramelordOmega, CardId.StardustDragon, CardId.SuperLibrarian, CardId.AccelSynchroStardust,
            CardId.FormulaAthleteLightning, CardId.BaronneDeFleur);
    }

    public bool GreenFieldDeckHasSsForCost(ClientCard cost)
    {
        if (cost == null || cost.Data == null) return false;
        int costAttr = cost.Data.Attribute;
        int[] ids = new int[]
        {
            CardId.ElvenotesWind, CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.ElvenotesRed
        };
        foreach (int id in ids)
        {
            if (!Bot.HasInDeck(id)) continue;
            NamedCard data = CardDatabase.Get(id);
            if (data == null) continue;
            if ((data.Attribute & costAttr) == 0)
                return true;
        }
        return false;
    }

    public bool IsGreenFieldAcceptableCost(ClientCard cost, CardAttribute avoidAttribute)
    {
        if (cost == null || !cost.IsMonster()) return false;
        if (IsGreenFieldEndBoardCost(cost)) return false;
        if (!CostAttributeOk(cost, false, false, avoidAttribute)) return false;
        if (!GreenFieldDeckHasSsForCost(cost)) return false;
        // Script GetMZoneCount(tp,c)>0: a hand cost does not free a zone.
        if (cost.Location == CardLocation.Hand && CountFreeMainMonsterZones() < 1)
            return false;
        return true;
    }

    public ClientCard GetGreenFieldCostMonster(CardAttribute avoidAttribute = 0)
    {
        ClientCard preferred = GetFieldCostMonster(false, false, false, avoidAttribute, false, true);
        if (IsGreenFieldAcceptableCost(preferred, avoidAttribute))
            return preferred;

        // Wind ② already used: leftover Wind cannot ② again, so it is legal Green Field fodder
        // (e.g. WIND cost to SS FIRE Red / chicken when that is all the deck has left).
        if (activatedCardIdList.Contains(CardId.ElvenotesWind + 1))
        {
            foreach (ClientCard card in Bot.Hand.Concat(Bot.GetMonsters()))
            {
                if (card != null && card.IsCode(CardId.ElvenotesWind)
                    && IsGreenFieldAcceptableCost(card, avoidAttribute))
                    return card;
            }
        }

        foreach (ClientCard monster in Bot.Hand.Concat(Bot.GetMonsters()))
        {
            if (!IsGreenFieldAcceptableCost(monster, avoidAttribute)) continue;
            if (monster.IsCode(_CardId.MaxxC, _CardId.AshBlossom, _CardId.LockBird, _CardId.EffectVeiler)
                && Bot.Hand.Count(c => c != null && c.IsCode(monster.Id)) <= 1)
                continue;
            return monster;
        }
        return null;
    }

    public bool ShouldKeepInHand(ClientCard card)
    {
        if (card == null) return false;
        if (card.IsCode(_CardId.MaxxC, _CardId.AshBlossom, _CardId.LockBird)) return true;
        if (card.IsCode(CardId.ElvenotesWind)) return true;
        if (card.IsCode(_CardId.EffectVeiler) && Bot.Hand.Count(c => c != null && c.IsCode(_CardId.EffectVeiler)) <= 1)
            return true;
        if (card.IsCode(CardId.ElvenotesRed) && CanElvenotesRedSearch()
            && Bot.Hand.Count(c => c != null && c.IsCode(CardId.ElvenotesRed)) <= 1 && !Bot.HasInMonstersZone(CardId.ElvenotesRed))
            return true;
        if (card.IsCode(CardId.MediusTheInnocent) && !activatedCardIdList.Contains(CardId.MediusTheInnocent + 1)
            && Bot.Hand.Count(c => c != null && c.IsCode(CardId.MediusTheInnocent)) <= 1)
            return true;
        if (card.IsCode(CardId.GreenField) && !Bot.HasInSpellZone(CardId.GreenField) && !activatedCardIdList.Contains(CardId.GreenField))
            return true;
        if (card.IsCode(CardId.RedField) && !Bot.HasInSpellZone(CardId.RedField)) return true;
        if (card.IsCode(CardId.JailChicken) && !Bot.HasInMonstersZone(CardId.JailChicken) && !Bot.HasInGraveyard(CardId.JailChicken)
            && Bot.Hand.Count(c => c != null && c.IsCode(CardId.JailChicken)) <= 1)
            return true;
        return false;
    }

    public IList<ClientCard> SelectElfnoteTributes(IList<ClientCard> cards, int min, int max)
    {
        if (cards == null || cards.Count == 0)
            return null;

        List<ClientCard> ranked = new List<ClientCard>();
        List<ClientCard> problems = GetProblematicEnemyCardList(false, true, CardType.Monster);
        foreach (ClientCard card in problems)
        {
            if (card != null && cards.Contains(card) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Controller == 1 && !ranked.Contains(card))
                ranked.Add(card);
        }

        ClientCard unusedMedius = null;
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Controller == 0 && card.IsCode(CardId.MediusTheInnocent)
                && !activatedCardIdList.Contains(CardId.MediusTheInnocent) && !ranked.Contains(card))
            {
                unusedMedius = card;
                break;
            }
        }
        if (unusedMedius != null)
            ranked.Add(unusedMedius);

        foreach (ClientCard card in cards)
        {
            if (card != null && card.Controller == 0
                && card.IsCode(_CardId.MulcharmyFuwalos, _CardId.MulcharmyPurulia, _CardId.MulcharmyNyalus)
                && !ranked.Contains(card))
                ranked.Add(card);
        }

        foreach (ClientCard card in cards)
        {
            if (card != null && card.Controller == 0 && card.IsCode(CardId.MediusTheInnocent) && !ranked.Contains(card))
                ranked.Add(card);
        }

        foreach (ClientCard card in cards)
        {
            if (card == null || ranked.Contains(card)) continue;
            if (card.Location == CardLocation.Hand && ShouldKeepInHand(card)) continue;
            ranked.Add(card);
        }

        foreach (ClientCard card in cards)
        {
            if (card != null && !ranked.Contains(card))
                ranked.Add(card);
        }

        IList<ClientCard> picked = Util.CheckSelectCount(ranked, cards, min, max);
        if (picked != null && picked.Count > 0)
        {
            List<string> names = new List<string>();
            foreach (ClientCard card in picked)
                names.Add(CardStr(card));
            ElfnoteLog("tribute " + string.Join(",", names.ToArray()));
        }
        return picked;
    }

    public bool CanMediusGySsAfterThiefTribute()
    {
        if (activatedCardIdList.Contains(CardId.MediusTheInnocent + 1))
            return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Grave))
            return false;

        List<ClientCard> medius = new List<ClientCard>();
        List<ClientCard> otherMonsters = new List<ClientCard>();
        foreach (ClientCard card in Bot.Hand)
        {
            if (card == null || !card.IsMonster()) continue;
            if (card.IsCode(CardId.GreatRighteousThief)) continue;
            if (card.IsCode(CardId.MediusTheInnocent))
                medius.Add(card);
            else
                otherMonsters.Add(card);
        }
        if (medius.Count == 0)
            return false;
        if (!medius.Any(c => c != null && !CheckWhetherBotWillBeBanished(c)))
            return false;

        int need = 2;
        int enemy = Enemy.GetMonsterCount();
        if (enemy > need)
            enemy = need;
        need -= enemy;
        if (need <= 0)
            return false;

        need -= 1;
        int extraMedius = medius.Count - 1;
        int dumps = otherMonsters.Count;
        if (need > dumps + extraMedius)
            return false;

        int dumpsLeft = dumps;
        int extraLeft = extraMedius;
        if (need > 0)
        {
            int useDump = need < dumpsLeft ? need : dumpsLeft;
            dumpsLeft -= useDump;
            need -= useDump;
        }
        if (need > 0)
            extraLeft -= need;
        return dumpsLeft + extraLeft > 0;
    }

    public IList<ClientCard> SelectMediusToDeck(IList<ClientCard> cards, int min, int max)
    {
        bool keepWhite10Mat = CanChickenLevelForWhite10() || ShouldPreferWhite10Synchro()
            || (ShouldRerouteChickenSixUnderBanish() && CanChickenPlus3Baronne());
        ClientCard center = GetCenterMonster();
        List<ClientCard> ranked = new List<ClientCard>();
        // NS already spent: bounce the hand chicken so ① / White 10 / Wind ② can SS it from deck.
        // Never bounce a chicken that is already on the field.
        ClientCard handChicken = null;
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Location == CardLocation.Hand && card.IsCode(CardId.JailChicken))
            {
                handChicken = card;
                break;
            }
        }
        if (!CheckWhetherCanSummon() && handChicken != null)
        {
            ranked.Add(handChicken);
            ElfnoteLog("Medius GY bounce hand chicken, NS already used " + CardStr(handChicken));
            return Util.CheckSelectCount(ranked, cards, min, max);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Location == CardLocation.MonsterZone && IsUsedElvenotesBody(card) && !ranked.Contains(card))
            {
                if (keepWhite10Mat && center != null && card.Equals(center)) continue;
                ranked.Add(card);
            }
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Location == CardLocation.Hand && card.IsCode(CardId.MediusTheInnocent) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(_CardId.MulcharmyFuwalos, _CardId.MulcharmyPurulia, _CardId.MulcharmyNyalus) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card == null || ranked.Contains(card)) continue;
            if (card.IsCode(CardId.JailChicken, CardId.ElvenotesWind, CardId.GreatRighteousThief)) continue;
            if (keepWhite10Mat && center != null && card.Equals(center)) continue;
            ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && !ranked.Contains(card))
                ranked.Add(card);
        }
        if (ranked.Count > 0)
            ElfnoteLog("Medius GY bounce " + CardStr(ranked[0]));
        return Util.CheckSelectCount(ranked, cards, min, max);
    }

    public IList<ClientCard> SelectHandDiscard(IList<ClientCard> cards, int min, int max)
    {
        List<int> dumpFirst = new List<int>
        {
            _CardId.MulcharmyFuwalos, _CardId.MulcharmyPurulia, _CardId.MulcharmyNyalus,
            CardId.ElvenotesBlue, CardId.ElvenotesYellow, CardId.GreatRighteousThief, CardId.InnocentArt, CardId.GreenField
        };
        List<ClientCard> ranked = new List<ClientCard>();
        foreach (int id in dumpFirst)
        {
            foreach (ClientCard card in cards)
            {
                if (card != null && card.IsCode(id) && !ShouldKeepInHand(card) && !ranked.Contains(card))
                    ranked.Add(card);
            }
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && !ShouldKeepInHand(card) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && !ranked.Contains(card))
                ranked.Add(card);
        }
        return Util.CheckSelectCount(ranked, cards, min, max);
    }
}
