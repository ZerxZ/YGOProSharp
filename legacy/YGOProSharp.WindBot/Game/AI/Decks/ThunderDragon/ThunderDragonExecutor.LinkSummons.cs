namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool MekkKnightCrusadiaAvramaxSummon()
    {
        List<int> materials_1 = new List<int>{
            CardId.PredaplantVerteAnaconda,CardId.CrossSheep,
            CardId.IP
        };
        List<int> materials_2 = new List<int>{
            CardId.KnightmareUnicorn
        };
        List<int> materials_3 = new List<int>{
            CardId.StrikerDragon,CardId.Linkuriboh,CardId.AbyssDweller
        };
        if (Bot.GetMonsters().Count(card => card != null && card.IsFaceup() && card.Id == CardId.BowoftheGoddess && card.Attack <= 800) > 0)
            materials_3.Add(CardId.BowoftheGoddess);
        if (!summon_UnionCarrier) materials_1.Add(CardId.UnionCarrier);
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(materials_1) && card.IsFaceup()) >= 2)
        {
            AI.SelectMaterials(materials_1);
            place_Link_4 = true;
            return true;
        }
        else if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(materials_2) && card.IsFaceup()) > 0
            && Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(materials_3) && card.IsFaceup()) > 0)
        {
            materials_2.AddRange(materials_3);
            AI.SelectMaterials(materials_2);
            place_Link_4 = true;
            return true;
        }
        return false;
    }

    private bool PredaplantVerteAnacondaSummon()
    {
        if (!Bot.HasInDeck(CardId.ThunderDragonFusion)) return false;
        if (Bot.LifePoints <= 2000) return false;
        List<ClientCard> g_card = Bot.Graveyard.ToList();
        List<ClientCard> b_card = Bot.Banished.ToList();
        g_card.AddRange(b_card);
        int count = 0;
        int Lcount = 0;
        foreach (var card in g_card)
        {
            if (card == null) continue;
            if (card.HasType(CardType.Monster) && card.HasSetcode(0x11c))
                ++count;
            if (card.IsCode(CardId.NormalThunderDragon))
                ++Lcount;
        }
        if (!IsAvailableLinkZone()) return false;
        if ((count >= 3 && Bot.HasInExtra(CardId.ThunderDragonTitan)) ||
            (Bot.HasInExtra(CardId.ThunderDragonColossus) && Lcount > 0 && g_card.Count(card => card != null && card.HasRace(CardRace.Thunder)) > 1))
        {
            List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && card.IsFaceup()
                && GetLinkMark(card.Id) < 3 && card.HasType(CardType.Effect)
                && !card.IsCode(CardId.ThunderDragonColossus) && !card.IsCode(CardId.ThunderDragonTitan)
                && !card.IsCode(CardId.ThunderDragonlord) && !(card.IsCode(CardId.UnionCarrier) && summon_UnionCarrier)).ToList();
            if (cards.Count < 2) return false;
            cards.Sort(CardContainer.CompareCardAttack);
            if (cards.Count(card => card != null && card.Id == CardId.IP) > 0 && cards.Count <= 2) return false;
            List<ClientCard> materials = Util.GetLinkMaterials(cards, 2, 2, 2,
                card => card.HasType(CardType.Effect)).FirstOrDefault();
            if (materials == null) return false;
            AI.SelectMaterials(materials);
            return true;
        }
        return false;
    }

    private bool KnightmareUnicornSummon()
    {
        if (Bot.Hand.Count <= 0) return false;
        if (!IsAvailableLinkZone()) return false;
        List<ClientCard> pre_cards = Enemy.GetMonsters();
        pre_cards.AddRange(Enemy.GetSpells());
        if (pre_cards.Count(card => card != null && !card.IsShouldNotBeTarget()) <= 0) return false;
        List<ClientCard> tmepMaterials = new List<ClientCard>();
        foreach (var card in Bot.GetMonsters())
        {
            if (card == null) continue;
            if (card.Id == CardId.UnionCarrier && summon_UnionCarrier) continue;
            if ((GetLinkMark(card.Id) < 3 || (card.Id == CardId.BowoftheGoddess && card.Attack <= 800))
                && card.Id != CardId.ThunderDragonTitan
                && card.Id != CardId.ThunderDragonColossus && card.IsFaceup() && tmepMaterials.Count(_card => _card != null && _card.Id == card.Id) <= 0)
                tmepMaterials.Add(card);
        }
        tmepMaterials.Sort(CardContainer.CompareCardAttack);
        List<ClientCard> materials = new List<ClientCard>();
        List<ClientCard> link_materials = tmepMaterials.Where(card => card != null && card.LinkCount == 2).ToList();
        List<ClientCard> normal_materials = tmepMaterials.Where(card => card != null && card.LinkCount != 2).ToList();
        if (link_materials.Count() >= 1)
        {
            link_materials.InsertRange(1, normal_materials);
            materials.AddRange(link_materials);
        }
        else
        {
            materials.AddRange(normal_materials);
            materials.AddRange(link_materials);
        }
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(materials, 3, 2, 3)
            .FirstOrDefault(list => list.Count(card => card.LinkCount >= 2) <= 1
                || list.Any(card => card.LinkCount < 2));
        if (selectedMaterials == null) return false;
        AI.SelectMaterials(selectedMaterials);
        return true;
    }

    private bool UnderworldGoddessoftheClosedWorldSummon()
    {
        if (Duel.Turn == 0 || Enemy.GetMonsterCount() <= 0) return false;
        if (Util.GetBestAttack(Bot) >= Util.GetBestAttack(Enemy) && Enemy.MonsterZone.GetDangerousMonster() == null) return false;
        List<ClientCard> e_materials = new List<ClientCard>();
        List<ClientCard> m_materials = new List<ClientCard>();
        foreach (var card in Enemy.GetMonsters())
        {
            if (card != null && card.HasType(CardType.Effect) && card.IsFaceup())
                e_materials.Add(card);
        }
        if (e_materials.Count() <= 0) return false;
        foreach (var card in Bot.GetMonsters())
        {
            if (card == null) continue;
            if (card.Id == CardId.UnionCarrier && summon_UnionCarrier) continue;
            if (GetLinkMark(card.Id) < 3 && card.Id != CardId.ThunderDragonTitan
                && card.Id != CardId.ThunderDragonColossus && card.IsFaceup() && card.HasType(CardType.Effect))
                m_materials.Add(card);
        }
        if (m_materials.Count() < 3) return false;
        e_materials.Sort(CardContainer.CompareCardAttack);
        e_materials.Reverse();
        ClientCard enemyMaterial = e_materials[0];
        List<ClientCard> candidates = new List<ClientCard> { enemyMaterial };
        candidates.AddRange(m_materials);
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(candidates, 5, 4, 5)
            .FirstOrDefault(list => list.Contains(enemyMaterial));
        if (selectedMaterials == null) return false;
        AI.SelectMaterials(selectedMaterials);
        place_Link_4 = true;
        return true;
    }

    private bool BowoftheGoddessSummon()
    {
        if (!IsAvailableLinkZone()) return false;
        if (Card.Id == CardId.AccesscodeTalker)
        {
            if (Duel.Turn == 0 || Enemy.GetMonsterCount() + Enemy.GetSpellCount() <= 0) return false;
        }
        else
        {
            if (Duel.Turn > 0 && Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0
                && (Bot.HasInExtra(CardId.UnderworldGoddessoftheClosedWorld) || Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax)
                || Bot.HasInExtra(CardId.AccesscodeTalker))) return false;
        }
        List<ClientCard> tempmaterials = new List<ClientCard>();
        foreach (var card in Bot.GetMonsters())
        {
            if (card == null) continue;
            if (card.Id == CardId.UnionCarrier && summon_UnionCarrier) continue;
            if (GetLinkMark(card.Id) < 4 && card.Id != CardId.ThunderDragonTitan
                && card.Id != CardId.ThunderDragonColossus && card.IsFaceup() && !card.HasType(CardType.Token))
                tempmaterials.Add(card);
        }
        List<ClientCard> materials = new List<ClientCard>();
        List<ClientCard> link_materials = tempmaterials.Where(card => card != null && (card.LinkCount == 3 || card.LinkCount == 2)).ToList();
        List<ClientCard> normal_materials = tempmaterials.Where(card => card != null && card.LinkCount != 3 && card.LinkCount != 2).ToList();
        normal_materials.Sort(CardContainer.CompareCardAttack);
        if (link_materials.Count <= 0 && Card.Id == CardId.AccesscodeTalker) return false;
        if (link_materials.Count(card => card != null && card.LinkCount == 3) > 0 && normal_materials.Count() > 0)
        {
            int index = -1;
            for (int i = 0; i < link_materials.Count(); i++)
            {
                if (link_materials[i] != null && link_materials[i].LinkCount == 3)
                {
                    if (i > 0)
                    {
                        (link_materials[i], link_materials[0]) = (link_materials[0], link_materials[i]);
                    }
                    index = i;
                    break;
                }
            }
            if (index >= 0) link_materials.InsertRange(index + 1, normal_materials);
            materials.AddRange(link_materials);
        }
        else
        {
            link_materials.Sort(CompareCardLink);
            materials.AddRange(link_materials);
            materials.AddRange(normal_materials);
        }
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(materials, 4, 2, 4,
            card => Card.Id != CardId.AccesscodeTalker || card.HasType(CardType.Effect)).FirstOrDefault(list =>
                (Card.Id != CardId.BowoftheGoddess || list.Select(card => card.Id).Distinct().Count() == list.Count)
                && (Card.Id != CardId.AccesscodeTalker || list.Any(card => card.HasType(CardType.Link))));
        if (selectedMaterials == null) return false;
        selectedMaterials.Sort(CardContainer.CompareCardAttack);
        AI.SelectMaterials(selectedMaterials);
        place_Link_4 = true;
        return true;
    }

    private bool IPSummon()
    {
        if (Duel.Turn > 0 && Duel.Phase < DuelPhase.Main2) return false;
        if (Bot.GetMonsterCount() <= 2) return false;
        if (Bot.HasInMonstersZone(CardId.ThunderDragonColossus) && Bot.GetMonsterCount() <= 3) return false;
        if (!Bot.HasInExtra(CardId.KnightmareUnicorn) && !Bot.HasInExtra(CardId.BowoftheGoddess)
            && !Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax) && !Bot.HasInExtra(CardId.AccesscodeTalker) && !Bot.HasInExtra(CardId.UnderworldGoddessoftheClosedWorld)) return false;
        List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && GetLinkMark(card.Id) < 3 && card.Id != CardId.ThunderDragonTitan && card.Id != CardId.ThunderDragonColossus && !card.HasType(CardType.Link) && card.Attack <= 2500 && card.EquipCards.Count(ecard => ecard != null && ecard.Id == CardId.DragonBusterDestructionSword && !ecard.IsDisabled()) <= 0).ToList();
        if (cards.Count < 2) return false;
        if (!IsAvailableLinkZone()) return false;
        cards.Sort(CardContainer.CompareCardAttack);
        List<int> cardsId = new List<int>();
        if (HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.MonsterZone))
            cardsId.Add(CardId.ThunderDragonroar);
        if (HasInZoneNoActivate(CardId.ThunderDragondark, CardLocation.MonsterZone))
            cardsId.Add(CardId.ThunderDragondark);
        if (HasInZoneNoActivate(CardId.ThunderDragonmatrix, CardLocation.MonsterZone))
            cardsId.Add(CardId.ThunderDragonmatrix);
        foreach (var card in cards)
            if (card != null) cardsId.Add(card.Id);
        AI.SelectMaterials(cardsId);
        return true;
    }

    private bool CrossSheepSummon()
    {
        if (Bot.MonsterZone[5] != null && Bot.MonsterZone[5].Controller == 0 && GetLinkMark(Bot.MonsterZone[5].Id) > 1) return false;
        if (Bot.MonsterZone[6] != null && Bot.MonsterZone[6].Controller == 0 && GetLinkMark(Bot.MonsterZone[6].Id) > 1) return false;
        if (!handActivated && Bot.Hand.Count(card => card != null && card.HasSetcode(0x11c) && card.HasType(CardType.Monster))
            + Bot.MonsterZone.Count(card => card != null && card.HasSetcode(0x11c) && card.IsFaceup() && card.HasType(CardType.Monster))
            + Bot.Graveyard.Count(card => card != null && card.HasSetcode(0x11c) && card.HasType(CardType.Monster))
            + Bot.Banished.Count(card => card != null && card.HasSetcode(0x11c) && card.IsFaceup() && card.HasType(CardType.Monster)) < 2) return false;
        if ((Bot.HasInMonstersZone(CardId.ThunderDragonColossus, false, false, true) || Bot.HasInMonstersZone(CardId.ThunderDragonTitan, false, false, true)))
        {
            bool isShoudlSummon_1 = false;
            int light_count = Bot.Graveyard.Count(card => card != null && card.HasAttribute(CardAttribute.Light));
            int dark_count = Bot.Graveyard.Count(card => card != null && card.HasAttribute(CardAttribute.Dark));
            if (HasInZoneNoActivate(CardId.WhiteDragonWyverburster, CardLocation.Hand) && dark_count > 0) isShoudlSummon_1 = true;
            else if (HasInZoneNoActivate(CardId.BlackDragonCollapserpent, CardLocation.Hand) && light_count > 0) isShoudlSummon_1 = true;
            else if ((HasInZoneNoActivate(CardId.BystialMagnamhut, CardLocation.Hand) || HasInZoneNoActivate(CardId.BystialDruiswurm, CardLocation.Hand))
                    && (dark_count > 0 || light_count > 0)) isShoudlSummon_1 = true;
            else if (HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Hand))
            {
                List<ClientCard> mcards = Bot.GetMonsters().ToList();
                List<ClientCard> grave = Bot.Graveyard.ToList();
                List<ClientCard> banish = Bot.Banished.ToList();
                mcards.AddRange(grave);
                mcards.AddRange(banish);
                int mcount = mcards.Count(card => card != null && card.HasType(CardType.Monster) && card.HasSetcode(0x11c) && !card.IsCode(CardId.ThunderDragonColossus) && !card.IsCode(CardId.ThunderDragonTitan));
                isShoudlSummon_1 = mcount > 0;
            }
            else if (Bot.HasInHand(CardId.TheChaosCreator) && light_count > 0 && dark_count > 0) isShoudlSummon_1 = true;
            else if (Bot.HasInHand(CardId.ThunderDragonlord) && Bot.Hand.Count(card => card != null && card.HasType(CardType.Monster) && card.HasSetcode(0x11c)) > 1) isShoudlSummon_1 = true;
            if (!isShoudlSummon_1) return false;

        }
        bool isShoudlSummon_2 = false;
        foreach (var card in Bot.GetMonsters())
            if (card != null && card.IsFaceup() && SpSummonCardsId.Contains(card.Id)) { isShoudlSummon_2 = true; break; }
        if (Bot.Graveyard.Count(card => card != null && card.HasType(CardType.Monster) && card.Level <= 4 && !card.IsCode(CardId.BlackDragonCollapserpent) && !card.IsCode(CardId.WhiteDragonWyverburster)) > 0) isShoudlSummon_2 = true;
        if (!isShoudlSummon_2) return false;
        List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && card.IsFaceup()
            && card.Id != CardId.ThunderDragonColossus && card.Id != CardId.ThunderDragonTitan
            && GetLinkMark(card.Id) <= 1
            && !(card.Id == CardId.UnionCarrier && summon_UnionCarrier)
            && (card.EquipCards == null || card.EquipCards.Count(ecard => ecard != null
                && ecard.Id == CardId.DragonBusterDestructionSword) <= 0))
            .OrderBy(card => card.IsCode(CardId.ThunderDragonroar, CardId.ThunderDragondark, CardId.ThunderDragonmatrix) ? 0 : 1)
            .ThenBy(card => card.Attack)
            .ToList();
        List<ClientCard> materials = Util.GetLinkMaterials(cards, 2, 2, 2).FirstOrDefault(list =>
            list.Select(card => card.Id).Distinct().Count() == list.Count
            && Util.GetBotAvailZonesFromExtraDeck(list) > 0);
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        place_CrossSheep = true;
        return true;
    }
}
