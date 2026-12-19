namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool IPEffect()
    {
        if (Duel.LastChainPlayer == 0) return false;
        if (!Bot.HasInExtra(CardId.KnightmareUnicorn) && !Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax) && !Bot.HasInExtra(CardId.UnderworldGoddessoftheClosedWorld)) return false;
        List<ClientCard> pre_m = [];
        if (Bot.HasInExtra(CardId.UnderworldGoddessoftheClosedWorld))
        {
            List<ClientCard> e_cards = Enemy.GetMonsters().Where(card => card != null && card.IsFaceup()
                && card.IsAttack() && card.HasType(CardType.Effect)).ToList();
            List<ClientCard> b_cards = Bot.GetMonsters().Where(card => card != null && card.IsFaceup() && card.IsAttack()).ToList();
            if (e_cards.Count > 0 && b_cards.Count > 0)
            {
                e_cards.Sort(CardContainer.CompareCardAttack);
                e_cards.Reverse();
                b_cards.Sort(CardContainer.CompareCardAttack);
                b_cards.Reverse();
                if ((e_cards[0].Attack > b_cards[0].Attack && (e_cards[0].IsShouldNotBeTarget() || e_cards[0].Attack >= 2500)) || Enemy.MonsterZone.GetDangerousMonster() != null)
                {
                    pre_m = Bot.GetMonsters().Where(card => card != null && card != Card && card.IsFaceup()
                        && ((card.HasType(CardType.Link) && card.LinkCount < 3)
                            || card.HasType(CardType.Fusion | CardType.Xyz | CardType.Synchro))
                        && (!avoidLinking.Contains(card.Id) || card.IsDisabled())).ToList();
                    List<ClientCard> pre_m2 = [];
                    pre_m2.Add(Enemy.MonsterZone.GetDangerousMonster() == null ? e_cards[0] : Enemy.MonsterZone.GetDangerousMonster());
                    pre_m2.AddRange(e_cards);
                    ClientCard enemyMaterial = pre_m2.FirstOrDefault();
                    if (enemyMaterial != null)
                    {
                        List<ClientCard> candidates = new List<ClientCard> { Card, enemyMaterial };
                        candidates.AddRange(pre_m.Where(card => card.Id != CardId.SprightElf || !summon_SprightElf));
                        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(candidates, 5, 4, 5)
                            .FirstOrDefault(list => list.Contains(Card) && list.Contains(enemyMaterial));
                        if (selectedMaterials != null)
                        {
                            AI.SelectCard(CardId.UnderworldGoddessoftheClosedWorld);
                            AI.SelectMaterials(selectedMaterials);
                            return true;
                        }
                    }
                }
            }
        }
        if (Bot.HasInExtra(CardId.MekkKnightCrusadiaAvramax))
        {
            pre_m = Bot.GetMonsters().Where(card => card != null && card != Card && card.IsFaceup()
                && ((card.HasType(CardType.Link) && card.LinkCount < 3)
                    || card.HasType(CardType.Fusion | CardType.Xyz | CardType.Synchro))
                && (!avoidLinking.Contains(card.Id) || card.IsDisabled())).ToList();
            if (pre_m.Count > 0)
            {
                pre_m.Sort(CardContainer.CompareCardAttack);
                pre_m = pre_m.Where(card => card.Id != CardId.SprightElf || !summon_SprightElf).ToList();
                pre_m.Insert(0, Card);
                List<ClientCard> selectedMaterials = Util.GetLinkMaterials(pre_m, 4, 2, 4)
                    .FirstOrDefault(list => list.Contains(Card));
                if (selectedMaterials != null)
                {
                    AI.SelectCard(CardId.MekkKnightCrusadiaAvramax);
                    AI.SelectMaterials(selectedMaterials);
                    return true;
                }
            }
        }
        if (Bot.HasInExtra(CardId.KnightmareUnicorn))
        {
            List<ClientCard> pre_cards = GetZoneCards(CardLocation.Onfield, Enemy);
            if (Bot.Hand.Count > 0 && pre_cards.Count(card => card != null && !card.IsShouldNotBeTarget()) > 0)
            {
                pre_m = Bot.GetMonsters().Where(card => card != null && card != Card && card.IsFaceup() && !avoidLinking.Contains(card.Id) && card.Id != Card.Id).ToList();
                if (pre_m.Count > 0)
                {
                    pre_m.Sort(CardContainer.CompareCardAttack);
                    pre_m = pre_m.Where(card => card.Id != CardId.SprightElf || !summon_SprightElf).ToList();
                    pre_m.Insert(0, Card);
                    List<ClientCard> selectedMaterials = Util.GetLinkMaterials(pre_m, 3, 2, 3)
                        .FirstOrDefault(list => list.Contains(Card)
                            && list.Select(card => card.Id).Distinct().Count() == list.Count);
                    if (selectedMaterials != null)
                    {
                        AI.SelectCard(CardId.KnightmareUnicorn);
                        AI.SelectMaterials(selectedMaterials);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private bool IPSummon()
    {
        if (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2) return false;
        if (!Bot.HasInMonstersZone(CardId.SprightElf) || Bot.GetMonsterCount() <= 2) return false;
        if (Bot.ExtraDeck.Count(card => card != null && card.LinkCount > 2) <= 0 || !IsAvailableLinkZone()) return false;
        List<ClientCard> cards = GetZoneCards(CardLocation.MonsterZone, Bot).Where(card => card != null && card.IsFaceup() && !card.HasType(CardType.Link)).ToList();
        List<ClientCard> materials = [];
        foreach (var card in cards)
        {
            if (card == null || (!card.IsDisabled() && avoidLinking.Contains(card.Id))
                || card.LinkCount >= 2) continue;
            if (link_card != null && card == link_card) materials.Insert(0, link_card);
            else materials.Add(card);
        }
        if (materials.Count <= 1) return false;
        materials.Sort(CardContainer.CompareCardAttack);
        AI.SelectMaterials(materials);
        SetSpSummon();
        return true;
    }
}
