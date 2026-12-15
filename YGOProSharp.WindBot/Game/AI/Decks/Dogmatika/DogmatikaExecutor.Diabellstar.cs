namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool DiabellstarTheBlackWitchSpSummon()
    {
        bool free = Bot.MonsterZone.Take(5).Any(c => c == null);
        if (free && TryDiabellstarSpellCost()) return true;

        if (!Bot.HasInHand(CardId.DogmatikaFleurdelis) || Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasSetcode(SetcodeDogmatika)).Count() > 1)
        {
            List<int> checkIdList = new List<int> { CardId.DogmatikaEcclesia, CardId.DogmatikaMaximus };
            foreach (int checkId in checkIdList)
            {
                ClientCard costMonster = null;
                if (activatedCardIdList.Contains(checkId)) costMonster = Bot.GetMonsters().FirstOrDefault(card => card.IsCode(checkId));
                if (costMonster == null) costMonster = Bot.GetMonsters().FirstOrDefault(card => card.IsCode(checkId) && card.IsDisabled());
                if (costMonster != null)
                {
                    AI.SelectCard(costMonster);
                    return true;
                }
            }
        }

        if (free)
        {
            List<int> checkIdList = new List<int> { CardId.KnightmareCorruptorIblee, CardId.ThesIrisSwordsoul };
            foreach (int checkId in checkIdList)
            {
                if (Bot.HasInHand(checkId))
                {
                    AI.SelectCard(checkId);
                    return true;
                }
            }
        }

        var setMonsters = Bot.GetMonsters().Where(c => c.IsFacedown()).OrderBy(c => CardDatabase.Get(c.Id)?.Attack ?? c.Attack).ToList();
        if (setMonsters.Count > 0)
        {
            AI.SelectCard(setMonsters);
            return true;
        }
        if (free && TryDiabellstarSpareCost()) return true;

        if (Bot.GetMonsterCount() == 0 || Bot.HasInDeck(CardId.SinfulSpoilsOfDoom_Rciela))
        {
            List<int> spellIdList = new List<int>{ _CardId.CrossoutDesignator, _CardId.InfiniteImpermanence, _CardId.CalledByTheGrave,
                CardId.DogmatikaPunishment, CardId.DogmatikaMacabre, CardId.DogmatikaLamity };
            foreach (int spellId in spellIdList)
            {
                if (Bot.HasInHandOrInSpellZone(spellId))
                {
                    AI.SelectCard(spellId);
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryDiabellstarSpellCost()
    {
        if (Bot.HasInHandOrInSpellZone(CardId.WANTED_SeekerOfSinfulSpoils))
        {
            AI.SelectCard(CardId.WANTED_SeekerOfSinfulSpoils);
            return true;
        }
        if (activatedMatrixList.Count() > 0)
        {
            AI.SelectCard(activatedMatrixList);
            return true;
        }
        if (Bot.GetSpells().Where(card => card.IsCode(CardId.DogmatikaMatrix)).Count() > 1)
        {
            AI.SelectCard(CardId.DogmatikaMatrix);
            return true;
        }
        return false;
    }

    private bool TryDiabellstarSpareCost()
    {
        if (Bot.HasInHand(CardId.DogmatikaFleurdelis) && Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasSetcode(SetcodeDogmatika)).Count() == 0)
        {
            AI.SelectCard(CardId.DogmatikaFleurdelis);
            return true;
        }
        if (Bot.HasInDeck(CardId.DogmatikaMacabre))
        {
            ClientCard albaZoaInHand = Bot.Hand.FirstOrDefault(card => card.IsCode(CardId.DogmatikaAlbaZoa));
            if (albaZoaInHand != null)
            {
                AI.SelectCard(albaZoaInHand);
                return true;
            }
        }
        List<int> dumpIdList = new List<int> { CardId.DogmatikaPunishment, _CardId.InfiniteImpermanence, _CardId.CalledByTheGrave, _CardId.AshBlossom, _CardId.MaxxC };
        foreach (int dumpId in dumpIdList)
        {
            int checkCount = Bot.Hand.Where(card => card.IsCode(dumpId)).Count();
            checkCount += Bot.SpellZone.Where(card => card != null && card.IsCode(dumpId)).Count();
            if (checkCount > 1)
            {
                AI.SelectCard(dumpId);
                return true;
            }
        }
        List<ClientCard> extraCheckList = Bot.GetMonsters().Where(card => card.HasType(CardType.Fusion | CardType.Synchro | CardType.Link))
            .OrderBy(card => card.Attack).ToList();
        foreach (ClientCard checkCard in extraCheckList)
        {
            if (!Bot.HasInHand(CardId.DogmatikaFleurdelis) || CheckHasExtraOnField(checkCard))
            {
                AI.SelectCard(checkCard);
                return true;
            }
        }
        return false;
    }

    public bool DiabellstarTheBlackWitchActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Card.Location == CardLocation.MonsterZone)
        {
            AI.SelectCard(CardId.SinfulSpoilsOfDoom_Rciela, CardId.WANTED_SeekerOfSinfulSpoils);
            SelectSTPlace();
            activatedCardIdList.Add(Card.Id);
            return true;
        }

        return false;
    }
}
