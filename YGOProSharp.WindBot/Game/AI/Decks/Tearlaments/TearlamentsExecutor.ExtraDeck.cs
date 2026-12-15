namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool BaronnedeFleurSummon_2()
    {
        if (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2) return false;
        List<ClientCard> scards = Bot.GetMonsters().Where(card => card != null && card.Id == CardId.DivineroftheHerald && card.IsFaceup()).ToList();
        List<ClientCard> mcards = Bot.GetMonsters().Where(card => card != null && !card.HasType(CardType.Tuner) && card.IsFaceup()).ToList();
        if (scards.Any(card => card != null && card.Level == 2) && mcards.Count(card => card != null && card.Level == 4) > 1)
        {
            List<ClientCard> s = scards.Where(card => card != null && card.Level == 2 && card.Id == CardId.DivineroftheHerald && card.IsFaceup()).ToList();
            List<ClientCard> res = [s.FirstOrDefault()];
            res.AddRange(mcards.Where(card => card != null && card.Level == 4 && card.IsFaceup()));
            AI.SelectMaterials(res);
            SetSpSummon();
            return true;
        }
        return false;
    }

    private bool BaronnedeFleurSummon()
    {
        List<ClientCard> scards = Bot.GetMonsters().Where(card => card != null && card.Id == CardId.DivineroftheHerald && card.IsFaceup()).ToList();
        List<ClientCard> mcards = Bot.GetMonsters().Where(card => card != null && !card.HasType(CardType.Synchro) && card.IsFaceup()).ToList();
        if (scards.Any(card => card != null && card.Level == 2) && mcards.Any(card => card != null && card.Level == 8 && card.Id != CardId.TearlamentsRulkallos && card.Id != CardId.PredaplantDragostapelia)) { SetSpSummon(); return true; }
        else if (scards.Any(card => card != null && card.Level == 5) && mcards.Any(card => card != null && card.Level == 5))
        {
            List<ClientCard> s = Bot.GetMonsters().Where(card => card != null && card.Level == 5 && card.Id == CardId.DivineroftheHerald && card.IsFaceup()).ToList();
            if (s.Count > 0)
            {
                List<ClientCard> res = [s.FirstOrDefault()];
                res.AddRange(Bot.GetMonsters().Where(card => card != null && card.Level == 5 && card.Id == CardId.ElShaddollWinda && card.IsFaceup()));
                res.AddRange(Bot.GetMonsters().Where(card => card != null && card.Level == 5 && card.IsFaceup()));
                AI.SelectMaterials(res);
                SetSpSummon();
                return true;
            }
        }
        else if (scards.Any(card => card != null && card.Level == 6) && mcards.Any(card => card != null && card.Level == 4)) { SetSpSummon(); return true; }
        return false;
    }

    private bool SprightElfEffect()
    {
        ClientCard card = Util.GetLastChainCard();
        if (card != null && card.Controller == 0) return false;
        SetSpSummon();
        return true;
    }

    private bool SprightElfSummon_2()
    {
        List<ClientCard> key_cards = Bot.GetMonsters().Where(card => card != null && card.Id == CardId.ElShaddollWinda && !card.IsDisabled() && card.IsFaceup()).ToList();
        if (key_cards.Count <= 0 || key_cards.Count > 1 || !IsAvailableLinkZone()) return false;
        List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && card.Level == 2 && card.Id != CardId.ElShaddollWinda && card.IsFaceup()).ToList();
        if (cards.Count <= 0) return false;
        cards.Sort(CardContainer.CompareCardAttack);
        cards.Insert(0, key_cards[0]);
        AI.SelectMaterials(cards);
        SetSpSummon();
        return true;
    }

    private bool FADawnDragsterSummon()
    {
        List<ClientCard> key_cards = Bot.GetMonsters().Where(card => card != null && card.Id == CardId.ElShaddollWinda && !card.IsDisabled() && card.IsFaceup()).ToList();
        if (key_cards.Count <= 0 || key_cards.Count > 1) return false;
        SetSpSummon();
        IList<ClientCard> cards = CardsIdToClientCards(new List<int>() { CardId.DivineroftheHerald }, Bot.GetMonsters().Where(card => card != null && card.IsFaceup()).ToList());
        if (cards.Count > 0) key_cards.Insert(0, cards[0]);
        AI.SelectMaterials(key_cards);
        return true;
    }

    private bool IPSummon_2()
    {
        if ((Bot.GetMonsterCount() <= 2 && Bot.Hand.Count <= 2 && !Bot.HasInHand(CardId.TearlamentsScheiren) && !activate_TearlamentsScheiren_1 && !Bot.HasInHand(CardId.TearlamentsMerrli) && !activate_TearlamentsMerrli_1) || AllActivated()) return false;
        List<ClientCard> key_cards = Bot.GetMonsters().Where(card => card != null && card.Id == CardId.ElShaddollWinda && !card.IsDisabled() && card.IsFaceup()).ToList();
        if (key_cards.Count <= 0 || key_cards.Count > 1 || !IsAvailableLinkZone()) return false;
        List<ClientCard> cards = Bot.GetMonsters().Where(card => card != null && !card.HasType(CardType.Link) && !avoidLinking.Contains(card.Id) && card.IsFaceup()).ToList();
        cards.Sort(CardContainer.CompareCardAttack);
        cards.Insert(0, key_cards[0]);
        AI.SelectMaterials(cards);
        SetSpSummon();
        return true;
    }

    private bool SprightElfSummon()
    {
        if (!IsAvailableLinkZone()) return false;
        List<ClientCard> cards = GetZoneCards(CardLocation.MonsterZone, Bot).Where(card => card != null && card.IsFaceup()).ToList();
        cards.Sort(CardContainer.CompareCardAttack);
        List<ClientCard> materials1 = [];
        List<ClientCard> materials2 = [];
        List<ClientCard> materials3 = [];
        List<ClientCard> materials4 = [];
        foreach (var card in cards)
        {
            if (card == null) continue;
            if (card.Level == 2 && materials1.Count <= 0) materials1.Add(card);
            else if (link_card != null && card == link_card) materials2.Insert(0, link_card);
            else if (!card.IsDisabled() && avoidLinking.Contains(card.Id)) materials4.Add(card);
            else
            {
                if (card.Level <= 2) materials2.Add(card);
                else materials3.Add(card);
            }
        }
        if (materials1.Count <= 0 || materials2.Count + materials3.Count <= 0) return false;
        materials3.Sort(CardContainer.CompareCardLevel);
        materials3.Reverse();
        materials1.AddRange(materials2);
        materials1.AddRange(materials3);
        summon_SprightElf = true;
        AI.SelectMaterials(materials1);
        SetSpSummon();
        return true;
    }

    private bool AbyssDwellerSummon()
    {
        if (Duel.Turn > 1 && Duel.Phase < DuelPhase.Main2) return false;
        SetSpSummon();
        return true;
    }

    private bool AbyssDwellerSummon_2()
    {
        if (Bot.GetMonsters().Any(card => card != null && card.IsFaceup() && (card.Id == CardId.TearlamentsRulkallos || card.Id == CardId.TearlamentsKaleidoHeart))) return true;
        return false;
    }

    private bool BaronnedeFleurEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.BaronnedeFleur, 0))
        {
            return DestroyEnemyCard();
        }
        if (ActivateDescription == Util.GetStringId(CardId.BaronnedeFleur, 1))
        {
            return Duel.LastChainPlayer != 0;
        }
        return false;
    }
}
