namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    /// <summary>
    /// go first
    /// </summary>
    public override bool OnSelectHand()
    {
        HashSet<int> tenpaiList = new HashSet<int> { SetcodeTenpaiDragon, SetcodeSangen };
        bool maybeTenpai = enemyDeckTypeRecord.Count > 0 && enemyDeckTypeRecord.Keys.All(c => tenpaiList.Contains(c));
        return !maybeTenpai;
    }

    public override int OnSelectOption(IList<int> options)
    {
        bool tripleCheck = false;
        for (int opt = 0; opt < 3; ++ opt)
        {
            if (options.Contains(Util.GetStringId(CardId.TripleTacticsTalent, opt)))
            {
                tripleCheck = true;
                break;
            }
        }
        if (tripleCheck)
        {
            return TripleTacticsTalentDecision(options);
        }

        bool no60Check = false;
        for (int opt = 0; opt < 3; ++ opt)
        {
            if (options.Contains(Util.GetStringId(CardId.Number60DugaresTheTimeless, opt)))
            {
                no60Check = true;
                break;
            }
        }
        if (no60Check)
        {
            // double attack
            if (options.Contains(Util.GetStringId(CardId.Number60DugaresTheTimeless, 2)))
            {
                if (Number60DugaresTheTimelessDoubleTarget() != null)
                {
                    int res = options.IndexOf(Util.GetStringId(CardId.Number60DugaresTheTimeless, 2));
                    if (res >= 0)
                    {
                        return res;
                    }
                }
            }
            // draw effect
            if (options.Contains(Util.GetStringId(CardId.Number60DugaresTheTimeless, 0)))
            {
                if (Number60DugaresTheTimelessDrawEffect())
                {
                    int res = options.IndexOf(Util.GetStringId(CardId.Number60DugaresTheTimeless, 0));
                    if (res >= 0)
                    {
                        return res;
                    }
                }
            }
            // reborn
            if (options.Contains(Util.GetStringId(CardId.Number60DugaresTheTimeless, 1)))
            {
                if (Number60DugaresTheTimelessRebornEffect())
                {
                    int res = options.IndexOf(Util.GetStringId(CardId.Number60DugaresTheTimeless, 1));
                    if (res >= 0)
                    {
                        return res;
                    }
                }
            }
        }

        ChainInfo currentSolvingChain = Duel.GetCurrentSolvingChainInfo();
        if (currentSolvingChain != null)
        {
            // TODO
        }

        return base.OnSelectOption(options);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            List<int> zoneIdList = Util.ShuffleList(new List<int> { 5, 6 });
            zoneIdList.AddRange(Util.ShuffleList(new List<int> { 0, 2, 4 }));
            zoneIdList.AddRange(Util.ShuffleList(new List<int> { 1, 3 }));
            foreach (int zoneId in zoneIdList)
            {
                int zone = (int)System.Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                {
                    return zone;
                }
            }
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.RyzealPlugIn, 1))
        {
            Logger.DebugWriteLine("** plugin set material");
            return true;
        }

        return base.OnSelectYesNo(desc);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (cardId == _CardId.Number41BagooskatheTerriblyTiredTapir && (Util.IsTurn1OrMain2() || Duel.Player == 1))
        {
            return CardPosition.FaceUpDefence;
        }

        YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(cardId);
        if (cardData != null)
        {
            if (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2)
            {
                bool turnDefense = false;
                if (cardData.Attack <= cardData.Defense)
                {
                    turnDefense = true;
                }
                if (turnDefense)
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            if (Duel.Player == 1)
            {
                if (cardData.Defense >= cardData.Attack || Util.IsOneEnemyBetterThanValue(cardData.Attack, true))
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            int cardAttack = cardData.Attack;
            int bestBotAttack = Math.Max(Util.GetBestAttack(Bot), cardAttack);

            if (Bot.HasInExtra(CardId.Number60DugaresTheTimeless) && GetLevel4FinalCountOnField(true, out _) >= 2)
            {
                bestBotAttack *= 2;
            }

            if (Util.IsAllEnemyBetterThanValue(bestBotAttack, true))
            {
                return CardPosition.FaceUpDefence;
            }
        }
        return base.OnSelectPosition(cardId, positions);
    }

    /// <summary>
    /// Select spell/trap's place randomly to avoid InfiniteImpermanence and so on.
    /// </summary>
    /// <param name="card">Card to set(default current card)</param>
    /// <param name="avoidImpermanence">Whether need to avoid InfiniteImpermanence</param>
    /// <param name="avoidList">Whether need to avoid set in this place</param>
    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null)
        => ChooseSpellTrapZone(card ?? Card, avoidImpermanence, avoidList);
}
