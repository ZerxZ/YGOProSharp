namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool UnionCarrierEffect()
    {
        if (!Bot.HasInMonstersZone(CardId.ThunderDragonColossus)) return false;
        return UnionCarrierEffect_2();
    }

    private bool UnionCarrierEffect_2()
    {
        IList<int> cardsId = new List<int>() { CardId.ThunderDragonColossus, CardId.TheChaosCreator };
        List<ClientCard> cards_1 = Bot.GetMonsters().Where(card => card != null && card.IsFaceup() && (card.HasAttribute(CardAttribute.Dark) || card.HasRace(CardRace.Dragon))).ToList();
        if (cards_1.Count <= 0)
        {
            List<ClientCard> cards_2 = Bot.GetMonsters();
            cards_2.Sort(CardContainer.CompareCardAttack);
            cards_2.Reverse();
            foreach (var card in cards_2)
                if (card != null && !cardsId.Contains(card.Id))
                    cardsId.Add(card.Id);
        }
        else
        {
            cards_1.Sort(CardContainer.CompareCardAttack);
            cards_1.Reverse();
            foreach (var card in cards_1)
                if (card != null && !cardsId.Contains(card.Id))
                    cardsId.Add(card.Id);
        }
        AI.SelectCard(cardsId);
        AI.SelectNextCard(CardId.DragonBusterDestructionSword, CardId.ThunderDragonroar, CardId.ThunderDragondark, CardId.ThunderDragonmatrix, CardId.NormalThunderDragon);
        return true;
    }

    private bool UnionCarrierSummon()
    {
        if (!Bot.HasInMonstersZone(CardId.ThunderDragonColossus, false, false, true)) return false;
        return UnionCarrierSummon_2();
    }

    private bool CanEquipDragonBuster(ClientCard card)
    {
        // Check original data
        return card.IsFaceup() && card.Data != null
            && (((CardAttribute)card.Data.Attribute & CardAttribute.Dark) != 0
                || ((CardRace)card.Data.Race & CardRace.Dragon) != 0);
    }

    private bool UnionCarrierSummon_2()
    {
        if (!Bot.HasInHand(CardId.DragonBusterDestructionSword) && !Bot.HasInDeck(CardId.DragonBusterDestructionSword)) return false;
        if (!LinkCheck(false) || !LinkCheck(true)) return false;
        if (!IsAvailableLinkZone()) return false;
        if (Bot.MonsterZone[5] != null && Bot.MonsterZone[5].Controller == 0 && GetLinkMark(Bot.MonsterZone[5].Id) > 1) return false;
        if (Bot.MonsterZone[6] != null && Bot.MonsterZone[6].Controller == 0 && GetLinkMark(Bot.MonsterZone[6].Id) > 1) return false;
        int[] materials = new[] {
            CardId.StrikerDragon,CardId.BatterymanToken,CardId.BatterymanSolar,
            CardId.ThunderDragonmatrix,CardId.NormalThunderDragon, CardId.WhiteDragonWyverburster,
            CardId.ThunderDragonhawk,CardId.G, CardId.AloofLupine, CardId.CrossSheep,
            CardId.ThunderDragonroar,CardId.ThunderDragondark,CardId.BlackDragonCollapserpent,
            CardId.DragonBusterDestructionSword,CardId.BystialMagnamhut,CardId.BystialDruiswurm,
            CardId.TheChaosCreator,CardId.Linkuriboh,CardId.TheBystialLubellion,
            CardId.ThunderDragonlord,CardId.PredaplantVerteAnaconda,CardId.IP
        };
        List<ClientCard> materialCandidates = new List<ClientCard>();
        foreach (int materialId in materials)
        {
            foreach (ClientCard monster in Bot.GetMonsters())
            {
                if (monster.IsFaceup() && monster.IsCode(materialId))
                    materialCandidates.Add(monster);
            }
        }
        for (int i = 0; i < materialCandidates.Count; ++i)
        {
            ClientCard first = materialCandidates[i];
            for (int j = i + 1; j < materialCandidates.Count; ++j)
            {
                ClientCard second = materialCandidates[j];
                bool sameAttribute = (first.Attribute & second.Attribute) != 0;
                bool sameRace = (first.Race & second.Race) != 0;
                if (!sameAttribute && !sameRace) continue;
                if (!Bot.GetMonsters().Any(monster => monster != first && monster != second
                    && CanEquipDragonBuster(monster))) continue;

                AI.SelectMaterials(new List<ClientCard> { first, second });
                summon_UnionCarrier = true;
                return true;
            }
        }
        return false;
    }
}
