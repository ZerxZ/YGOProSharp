namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool UnderworldGoddessoftheClosedWorldSummon_2()
    {
        return UnderworldGoddessoftheClosedWorldLinkSummon(false);
    }

    private bool UnderworldGoddessoftheClosedWorldLinkSummon(bool filter = true)
    {
        if (Duel.Turn == 1 || Enemy.GetMonsterCount() <= 0) return false;
        List<ClientCard> e_cards = Enemy.GetMonsters().Where(card => card != null && card.IsFaceup() && card.IsAttack()).ToList();
        List<ClientCard> b_cards = Bot.GetMonsters().Where(card => card != null && card.IsFaceup() && card.IsAttack()).ToList();
        if (e_cards.Count <= 0 || b_cards.Count <= 0 || Enemy.MonsterZone.GetDangerousMonster() == null) return false;
        e_cards.Sort(CardContainer.CompareCardAttack);
        e_cards.Reverse();
        b_cards.Sort(CardContainer.CompareCardAttack);
        b_cards.Reverse();
        if ((e_cards[0].Attack > b_cards[0].Attack && (e_cards[0].IsShouldNotBeTarget() || e_cards[0].Attack >= 2500)) || Enemy.MonsterZone.GetDangerousMonster() != null)
        {
            List<ClientCard> e_materials = [];
            List<ClientCard> m_materials = [];
            foreach (var card in Enemy.GetMonsters())
            {
                if (card != null && card.HasType(CardType.Effect) && card.IsFaceup())
                    e_materials.Add(card);
            }
            if (e_materials.Count() <= 0) return false;
            List<ClientCard> mcards = Bot.GetMonsters();
            mcards.Sort(CardContainer.CompareCardAttack);
            foreach (var card in mcards)
            {
                if (card == null || card.IsFacedown()) continue;
                if (card.Id == CardId.SprightElf && summon_SprightElf) continue;
                if (card.LinkCount < 3 && !(avoidLinking.Contains(card.Id) & filter) && card.IsFaceup() && card.HasType(CardType.Effect))
                {
                    if (card.Id == CardId.ElShaddollWinda) m_materials.Insert(0, card);
                    else m_materials.Add(card);
                }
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
            SetSpSummon();
            return true;
        }
        return false;
    }

    private bool UnderworldGoddessoftheClosedWorldSummon()
    {
        if (Bot.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true))
        {
            return UnderworldGoddessoftheClosedWorldLinkSummon();
        }
        return false;
    }

    private bool UnderworldGoddessoftheClosedWorldSummon_3()
    {
        return UnderworldGoddessoftheClosedWorldLinkSummon();
    }

    private bool KnightmareUnicornEffect()
    {
        List<ClientCard> cards = GetZoneCards(CardLocation.Onfield, Enemy);
        cards = cards.Where(card => card != null && !card.IsShouldNotBeTarget() && (tgcard == null || card != tgcard)).ToList();
        if (cards.Count <= 0) return false;
        List<int> ids = [];
        if (!activate_KelbektheAncientVanguard_2) ids.Add(CardId.KelbektheAncientVanguard);
        if (!activate_AgidotheAncientSentinel_2) ids.Add(CardId.AgidotheAncientSentinel);
        ids.AddRange(new List<int>() { CardId.MudoratheSwordOracle, CardId.KeldotheSacredProtector, CardId.ShaddollBeast, CardId.ShaddollDragon, CardId.TearlamentsSulliek, CardId.Eva, CardId.TearlamentsReinoheart });
        cards.Sort(CardContainer.CompareCardAttack);
        cards.Reverse();
        AI.SelectCard(ids);
        AI.SelectNextCard(cards);
        return true;
    }

    private bool MekkKnightCrusadiaAvramaxSummon()
    {
        if (!IsAvailableLinkZone() || (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2)) return false;
        if (Bot.HasInMonstersZone(CardId.SprightElf, false, false, true) && !summon_SprightElf
            && Bot.HasInMonstersZone(CardId.IP, false, false, true))
        {
            List<ClientCard> m1 = Bot.GetMonsters().Where(card => card != null && card.IsFaceup() && card.Id == CardId.SprightElf).ToList();
            List<ClientCard> m2 = Bot.GetMonsters().Where(card => card != null && card.IsFaceup() && card.Id == CardId.IP).ToList();
            if (m1.Count <= 0 || m2.Count <= 0) return false;
            List<ClientCard> res = [m1[0]];
            res.Add(m2[0]);
            AI.SelectMaterials(res);
            SetSpSummon();
            return true;
        }
        else
        {
            List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && card.LinkCount != 2
                                                            && card.IsFaceup() && (!avoidLinking.Contains(card.Id) || card.IsDisabled())
                                                            && card.IsExtraCard() && card.Id != CardId.KnightmareUnicorn).ToList();
            List<ClientCard> cards2 = Bot.GetMonsters().Where(card => card != null && card.IsFaceup() && card.Id == CardId.KnightmareUnicorn).ToList();
            if (cards.Count <= 0 || cards2.Count <= 0) return false;
            cards.Sort(CardContainer.CompareCardAttack);
            cards2.AddRange(cards);
            ClientCard unicorn = cards2.FirstOrDefault(card => card.Id == CardId.KnightmareUnicorn);
            List<ClientCard> materials = Util.GetLinkMaterials(cards2, 4, 2, 4)
                .FirstOrDefault(list => list.Contains(unicorn));
            if (materials == null) return false;
            AI.SelectMaterials(materials);
            SetSpSummon();
            return true;
        }
    }

    private bool MekkKnightCrusadiaAvramaxEffect()
    {
        if (Card.Location == CardLocation.MonsterZone) return true;
        else return DestroyEnemyCard();
    }

    private bool KnightmareUnicornSummon()
    {
        if (Bot.Hand.Count <= 0) return false;
        if (!IsAvailableLinkZone()) return false;
        List<ClientCard> ecards = GetZoneCards(CardLocation.Onfield, Enemy);
        if (ecards.Count(card => card != null && !card.IsShouldNotBeTarget()) <= 0) return false;
        List<ClientCard> tmepMaterials = [];
        foreach (var card in Bot.GetMonsters())
        {
            if (card == null || card.IsFacedown() || (card.Id == CardId.SprightElf && summon_SprightElf)
                || (avoidLinking.Contains(card.Id)) || card.Id == CardId.TearlamentsKitkallos) continue;
            if (card.LinkCount < 3 && tmepMaterials.Count(_card => _card != null && _card.Id == card.Id) <= 0)
                tmepMaterials.Add(card);
        }
        tmepMaterials.Sort(CardContainer.CompareCardAttack);
        List<ClientCard> materials = [];
        List<ClientCard> link_materials = tmepMaterials.Where(card => card != null && card.LinkCount == 2).ToList();
        List<ClientCard> normal_materials = tmepMaterials.Where(card => card != null && card.LinkCount != 2).ToList();
        if (link_materials.Count() >= 1)
        {
            materials.Add(link_materials.FirstOrDefault());
            materials.AddRange(normal_materials);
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
        SetSpSummon();
        return true;
    }
}
