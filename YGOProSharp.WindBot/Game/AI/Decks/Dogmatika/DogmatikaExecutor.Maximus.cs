namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool DogmatikaMaximusActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Card.Location == CardLocation.Hand) return SelectMaximusSummonCost();
        if (Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra))
            return false;

        int[] priority = [CardId.ElderEntityNtss, CardId.HeraldOfTheArcLight, CardId.GaruraWingsOfResonantLife,
            CardId.TitanikladTheAshDragon, CardId.GranguignolTheDuskDragon, CardId.PSYFramelordOmega, CardId.DespianLuluwalilith];
        maximusDiscardExtraIdList.AddRange(priority.Where(CanDiscardForMaximus));
        activatedCardIdList.Add(Card.Id);
        UpdateBanSpSummonFromExTurn(1);
        return true;
    }

    private bool CanDiscardForMaximus(int id)
    {
        if (!Bot.HasInExtra(id) || activatedCardIdList.Contains(id)) return false;
        return id switch
        {
            CardId.ElderEntityNtss => GetNormalEnemyTargetList(true, false).Count > 0,
            CardId.HeraldOfTheArcLight => DefaultCheckWhetherBotCanSearch() && !Bot.HasInMonstersZone(CardId.DogmatikaAlbaZoa)
                && GetNeedSearchRitualCardIdList().Count > 0,
            CardId.GaruraWingsOfResonantLife => DefaultCheckWhetherBotCanDraw(),
            CardId.TitanikladTheAshDragon or CardId.DespianLuluwalilith => !discardExtraThisTurn.Contains(id),
            _ => true
        };
    }

    private bool SelectMaximusSummonCost()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand)) return false;
        // banish dump extra
        List<int> dumpIdCheck = new List<int> { CardId.ElderEntityNtss, CardId.GaruraWingsOfResonantLife, CardId.DespianLuluwalilith };
        foreach (int dumpId in dumpIdCheck)
        {
            IEnumerable<ClientCard> checkList = Bot.GetGraveyardMonsters().Where(card => card.IsCode(dumpId));
            if (checkList.Count() > 1)
            {
                IEnumerable<ClientCard> notSummonList = checkList.Where(card => card.ProcCompleted == 0);
                if (notSummonList.Count() > 0)
                {
                    AI.SelectCard(notSummonList.ToList());
                    return true;
                }
                AI.SelectCard(checkList.ToList());
                return true;
            }
        }

        // find not summoned card
        List<ClientCard> notSummonedList = Util.ShuffleList(Bot.Graveyard.Where(card => card != null && card.IsMonster() && card.ProcCompleted == 0
            && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)).ToList());
        if (notSummonedList.Count() > 0)
        {
            AI.SelectCard(notSummonedList);
            return true;
        }

        // sort by attack
        List<ClientCard> graveTargetList = Bot.Graveyard.Where(card => card != null && card.IsMonster()
            && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link)).OrderBy(card => card.Attack).ToList();
        if (graveTargetList.Count() > 0)
        {
            AI.SelectCard(graveTargetList);
            return true;
        }
        return false;
    }
}
