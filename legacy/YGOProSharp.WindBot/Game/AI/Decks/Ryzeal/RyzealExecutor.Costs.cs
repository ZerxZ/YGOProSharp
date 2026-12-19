namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    private IList<ClientCard> SelectHandCost(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> resultList = new List<ClientCard>();
        List<int> returnList = new List<int> { _CardId.MulcharmyNyalus, _CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos,
                CardId.SeventhTachyon
            };
        foreach (int code in returnList)
        {
            List<ClientCard> targetList = cards.Where(c => c.IsCode(code) && !resultList.Contains(c)).ToList();
            if (targetList.Count() > 0)
            {
                resultList.AddRange(targetList);
            }
        }
        // return dump card
        foreach (ClientCard card in cards)
        {
            if (!resultList.Contains(card) && cards.Where(c => c.IsCode(card.Id) && !resultList.Contains(c)).Count() > 1)
            {
                resultList.Add(card);
            }
        }
        List<int> unproperCardList = new List<int> { _CardId.EffectVeiler, _CardId.InfiniteImpermanence, _CardId.GhostOgreAndSnowRabbit, CardId.TripleTacticsTalent,
                CardId.NodeRyzeal, _CardId.LockBird, CardId.RyzealPlugIn, _CardId.CrossoutDesignator, _CardId.CalledByTheGrave, CardId.RyzealCross,
                CardId.ThodeRyzeal, CardId.ExRyzeal, CardId.IceRyzeal
            };
        foreach (int code in unproperCardList)
        {
            ClientCard target = cards.FirstOrDefault(c => c.IsCode(code) && !resultList.Contains(c));
            if (target != null)
            {
                resultList.Add(target);
            }
        }
        return Util.CheckSelectCount(resultList, cards, min, max);
    }

    public List<ClientCard> GetCostFromHandAndFieldFirst(ClientCard exceptCard)
    {
        return Bot.MonsterZone.Where(c => c != null && !c.IsDisabled() && c.IsCode(NeedIceToSolveIdList) && c != exceptCard && !c.HasType(CardType.Token)).ToList();
    }

    public List<ClientCard> GetCostFromHandAndField(ClientCard exceptCard, bool sendNotNecessary)
    {
        List<ClientCard> resultList = GetCostFromHandAndFieldFirst(exceptCard);
        if (!activatedCardIdList.Contains(CardId.TwinsOfTheEclipse + 1))
        {
            List<ClientCard> xyzList = Bot.Graveyard.Where(c => c.HasType(CardType.Xyz)).ToList();
            // sending twins
            ClientCard twins = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsCode(CardId.TwinsOfTheEclipse) && !resultList.Contains(c));
            if (twins == null)
            {
                twins = Bot.SpellZone.FirstOrDefault(c => c != null && c.IsCode(CardId.TwinsOfTheEclipse) && !resultList.Contains(c));
            }
            if (twins != null)
            {
                int twinsXyzCount = 0;
                foreach (int cardId in twins.Overlays)
                {
                    YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(cardId);
                    if (cardData != null && cardData.HasType(CardType.Xyz)) twinsXyzCount++;
                }
                bool flag = twinsXyzCount >= 2;
                flag |= twinsXyzCount > 0 && xyzList.Count() > 0;
                flag |= xyzList.Count() > 1 && xyzList.Count(c => c.IsCanRevive()) > 0;
                if (flag)
                {
                    resultList.Add(twins);
                }
            }
        }

        if (Bot.HasInSpellZone(CardId.RyzealCross, true, true))
        {
            // sending duodrive because not enough material on field
            if (Bot.HasInExtra(CardId.RyzealDuodrive) && !activatedCardIdList.Contains(CardId.RyzealDuodrive + 1) && DefaultCheckWhetherBotCanSearch())
            {
                bool checkOverlay = true;
                ClientCard duoDrive = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsCode(CardId.RyzealDuodrive) && !resultList.Contains(c));
                if (duoDrive == null)
                {
                    checkOverlay = false;
                    duoDrive = Bot.SpellZone.FirstOrDefault(c => c != null && c.IsCode(CardId.RyzealDuodrive) && !resultList.Contains(c));
                }
                if (duoDrive != null)
                {
                    int overlayCount = Bot.MonsterZone.Sum(c => c != null ? c.Overlays.Count() : 0);
                    if (!checkOverlay || overlayCount < 2)
                    {
                        resultList.Add(duoDrive);
                    }
                }
            }
            // send deadnader with no overlay
            if (Bot.HasInExtra(CardId.RyzealDeadnader))
            {
                ClientCard deadnader = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsCode(CardId.RyzealDeadnader) && c.Overlays.Count() == 0 && !resultList.Contains(c));
                if (deadnader != null)
                {
                    resultList.Add(deadnader);
                }
            }
        }

        // sending monsters in spell zone
        List<ClientCard> monstersInSpellZone = Bot.SpellZone.Where(c => c != null && c.Data != null
            && c.Data.HasType(CardType.Monster) && !c.Data.HasType(CardType.Pendulum | CardType.Token) && !resultList.Contains(c)).ToList();
        resultList.AddRange(monstersInSpellZone);

        // send enemy monsters
        List<ClientCard> enemyMonsters = Bot.MonsterZone.Where(c => c != null && !resultList.Contains(c) && c.Owner == 1).ToList();
        resultList.AddRange(enemyMonsters);

        if (sendNotNecessary)
        {
            // send xyz monster with no material
            List<ClientCard> xyzMonsterWithNoMaterial = Bot.MonsterZone.Where(
                c => c != null && c.HasType(CardType.Xyz) && c.GetDefensePower() < 2500 && c.Overlays.Count() == 0 && !resultList.Contains(c))
                .OrderBy(c => c.GetDefensePower()).ToList();
            resultList.AddRange(xyzMonsterWithNoMaterial);

            // sending unimportant card in hand
            List<int> unimportantList = new List<int> { _CardId.MulcharmyNyalus, _CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, CardId.SeventhTachyon };
            resultList.AddRange(Bot.Hand.Where(c => c != null && c.IsCode(unimportantList) && !resultList.Contains(c)));

            // sending activated ryzeal monster
            List<int> checkRyzealIdList = new List<int> { CardId.IceRyzeal, CardId.ThodeRyzeal, CardId.ExRyzeal };
            foreach (int checkId in checkRyzealIdList)
            {
                if (summonCount == 0 && spSummonedCardIdList.Contains(checkId))
                {
                    List<ClientCard> ryzealList = Bot.Hand.Where(c => c != null && c != exceptCard && !resultList.Contains(c) && c.IsCode(checkId)).ToList();
                    resultList.AddRange(ryzealList);
                }
            }

            // sending dump cards
            foreach (ClientCard card in Bot.Hand)
            {
                if (Bot.Hand.Count(c => c != null && !resultList.Contains(c) && c.IsCode(card.Id)) > 1)
                {
                    resultList.Add(card);
                }
            }

            if (resultList.Count() == 0)
            {
                // sending other cards
                List<int> checkIdList = new List<int> { _CardId.CrossoutDesignator, _CardId.CalledByTheGrave, _CardId.InfiniteImpermanence,
                    _CardId.GhostOgreAndSnowRabbit, _CardId.LockBird, _CardId.AshBlossom, _CardId.MaxxC };
                foreach (int checkId in checkIdList)
                {
                    List<ClientCard> costList = Bot.Hand.Where(c => c != null && c != exceptCard && !resultList.Contains(c) && c.IsCode(checkId)).ToList();
                    resultList.AddRange(costList);
                }
            }
        }

        return resultList;
    }
}
