namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    private IList<ClientCard> SelectForEvenlyMatched(IList<ClientCard> cards, int min, int max)
    {
        Logger.DebugWriteLine("=== Evenly Matched activated.");
        List<ClientCard> banishList = new List<ClientCard>();
        List<ClientCard> botMonsters = Bot.GetMonsters().Where(card => !card.HasType(CardType.Token)).ToList();

        // monster
        List<ClientCard> faceDownMonsters = botMonsters.Where(card => card.IsFacedown()).ToList();
        banishList.AddRange(faceDownMonsters);
        List<ClientCard> dumpMainMonsterList = botMonsters.Where(card => !banishList.Contains(card)
            && Bot.HasInDeck(card.GetNonAltartCode())).ToList();
        dumpMainMonsterList.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(dumpMainMonsterList);

        // spells
        List<ClientCard> faceUpSpells = Bot.GetSpells().Where(c => c.IsFaceup()).ToList();
        banishList.AddRange(Util.ShuffleList(faceUpSpells));
        List<ClientCard> faceDownSpells = Bot.GetSpells().Where(c => c.IsFacedown()).ToList();
        banishList.AddRange(Util.ShuffleList(faceDownSpells));

        List<ClientCard> uniqueMainMonster = botMonsters.Where(card => !banishList.Contains(card)
            && !card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && !Bot.HasInDeck(card.GetNonAltartCode())).ToList();
        uniqueMainMonster.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(uniqueMainMonster);

        List<ClientCard> dumpExtraMonsterList = botMonsters.Where(card => !banishList.Contains(card)
            && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && Bot.HasInExtra(card.Id)).ToList();
        dumpExtraMonsterList.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(dumpExtraMonsterList);

        List<ClientCard> uniqueExtraMonsterList = botMonsters.Where(card => !banishList.Contains(card)
            && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && !Bot.HasInExtra(card.Id)).ToList();
        uniqueExtraMonsterList.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(uniqueExtraMonsterList);

        return Util.CheckSelectCount(banishList, cards, min, max);
    }

    private IList<ClientCard> SelectSearchTarget(ChainInfo currentSolvingChain, IList<ClientCard> cards, int min, int max)
    {
        Dictionary<int, Func<bool>> checkDict = new Dictionary<int, Func<bool>>();

        switch (currentSolvingChain.ActivateId)
        {
            case CardId.AluberTheJesterOfDespia:
            case CardId.AluberTheJesterOfDespia + 1:
            case CardId.SpringansKitt:
                checkDict = GetAluberKittSearchCheckDict(cards);
                break;
            case CardId.NadirServant:
                if (!summoned)
                {
                    ClientCard quem = cards.FirstOrDefault(c => c.IsCode(CardId.GuidingQuemTheVirtuous));
                    if (quem != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { quem }, cards, min, max);
                    }
                }
                List<CardLocation> locList = new List<CardLocation> { CardLocation.Grave, CardLocation.Deck };
                if (Bot.HasInGraveyard(CardId.RindbrummTheStrikingDragon) && cards.Where(c => c.IsOriginalCode(CardId.FallenOfAlbaz) && c.Location == CardLocation.Grave).Count() == 1)
                {
                    locList = new List<CardLocation> { CardLocation.Deck, CardLocation.Grave };
                }
                foreach (int checkId in new[] { CardId.FallenOfAlbaz, CardId.GuidingQuemTheVirtuous })
                {
                    foreach (CardLocation loc in locList)
                    {
                        ClientCard target = cards.FirstOrDefault(c => c.IsOriginalCode(checkId) && c.Location == loc);
                        if (target != null)
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                }
                break;
            case CardId.BrandedLost:
            case CardId.TriBrigadeMercourier:
            case CardId.BrandedInHighSpirits:
                checkDict = new Dictionary<int, Func<bool>>{
                    {CardId.TriBrigadeMercourier, () => Bot.GetMonsters().Any(c => c.IsFaceup() && c.IsCode(albazFusionMonster))
                        || (Bot.HasInMonstersZone(CardId.BlazingCartesiaTheVirtuous) && Bot.HasInHandOrHasInMonstersZone(CardId.FallenOfAlbaz))},
                    {CardId.SpringansKitt, () => CheckWhetherCanSummon() && !activatedCardIdList.Contains(CardId.SpringansKitt + 1) },
                    {CardId.FallenOfAlbaz, () => (CheckWhetherCanSummon() && CheckAlbazFusion()) || Bot.HasInMonstersZone(CardId.BlazingCartesiaTheVirtuous) },
                    {CardId.GuidingQuemTheVirtuous, () => CheckWhetherCanSummon() },
                    {CardId.BlazingCartesiaTheVirtuous, () => CheckWhetherCanSummon() || (!CheckShouldNoMoreSpSummon(CardLocation.Hand) && Bot.HasInMonstersZoneOrInGraveyard(CardId.FallenOfAlbaz))},
                    {CardId.AlbionTheShroudedDragon, () => !DefaultCheckWhetherBotWillBeBanished(CardType.Spell | CardType.Trap, CardLocation.Hand | CardLocation.Deck) && !activatedCardIdList.Contains(CardId.AlbionTheShroudedDragon) },
                };
                break;
            case CardId.AlbaLenatusTheAbyssDragon:
                checkDict = new Dictionary<int, Func<bool>>{
                    {CardId.BrandedFusion, () => BrandedFusionActivateCheck(false)},
                    {CardId.FusionDeployment, () => true}
                };
                break;
            default:
                break;
        }

        foreach (KeyValuePair<int, Func<bool>> pair in checkDict)
        {
            ClientCard target = cards.FirstOrDefault(card => card.IsCode(pair.Key));
            if (target != null && pair.Value())
            {
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return null;
    }
}
