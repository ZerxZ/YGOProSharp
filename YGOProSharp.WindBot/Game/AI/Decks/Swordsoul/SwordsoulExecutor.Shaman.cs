namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool ShamanOfTheTenyiActivate()
    {
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            // destroy
            AI.SelectCard(GetNormalEnemyTargetList());
            return true;
        }

        if (CheckShouldNoMoreSpSummon(CardLocation.Grave))
        {
            return false;
        }

        bool canUseMoye = Bot.HasInGraveyard(CardId.SwordsoulOfMoYe) && CheckCalledbytheGrave(CardId.SwordsoulOfMoYe) == 0
            && !activatedCardIdList.Contains(CardId.SwordsoulOfMoYe);
        bool canUseTaia = Bot.HasInHandOrInGraveyard(CardId.SwordsoulOfTaia) && CheckCalledbytheGrave(CardId.SwordsoulOfTaia) == 0
            && !activatedCardIdList.Contains(CardId.SwordsoulOfTaia);
        bool shouldDiscardTaia = !Bot.HasInGraveyard(CardId.SwordsoulOfTaia) && Bot.HasInHand(CardId.SwordsoulOfTaia);
        List<ClientCard> sortedReviveTargetList = Bot.GetGraveyardMonsters().Where(card =>
            card.IsCanRevive() && card.HasRace(CardRace.Wyrm)).ToList();
        sortedReviveTargetList.Sort(CardContainer.CompareCardAttack);
        sortedReviveTargetList.Reverse();

        bool advantage = CheckAtAdvantage();
        if (advantage && Duel.Turn > 1 && Enemy.GetMonsterCount() == 0)
        {
            int attack = Util.GetTotalAttackingMonsterAttack(0);
            var lethal = sortedReviveTargetList.Where(c => c.Attack + attack >= Enemy.LifePoints).ToList();
            if (attack < Enemy.LifePoints && lethal.Count > 0)
            {
                SelectDiscardForShamanOfTheTenyi(shouldDiscardTaia);
                AI.SelectNextCard(lethal);
                return true;
            }
        }
        if (!advantage)
        {
            var synchros = sortedReviveTargetList.Where(c => c.HasType(CardType.Synchro)).ToList();
            if (synchros.Count > 0)
            {
                SelectDiscardForShamanOfTheTenyi();
                AI.SelectNextCard(synchros);
                return true;
            }
        }

        // 两条路线都优先复活莫邪，再考虑丢弃泰阿并将其复活。
        if (!canUseMoye && !canUseTaia && !advantage) return false;
        SelectDiscardForShamanOfTheTenyi(!canUseMoye && canUseTaia && shouldDiscardTaia);
        if (canUseMoye) AI.SelectNextCard(CardId.SwordsoulOfMoYe);
        else if (canUseTaia) AI.SelectNextCard(CardId.SwordsoulOfTaia);
        else AI.SelectNextCard(sortedReviveTargetList);
        return true;
    }

    public void SelectDiscardForShamanOfTheTenyi(bool useTaia = false)
    {
        if (useTaia)
        {
            AI.SelectCard(CardId.SwordsoulOfTaia);
        }
        else
        {
            // drop tenyi
            List<int> tenyiList = new List<int> { CardId.TenyiSpirit_Vishuda, CardId.TenyiSpirit_Ashuna, CardId.TenyiSpirit_Adhara };
            foreach (int tenyiId in tenyiList)
            {
                if (Bot.HasInHand(tenyiId))
                {
                    AI.SelectCard(tenyiId);
                    return;
                }
            }

            // drop dump card
            foreach (ClientCard hand in Bot.Hand)
            {
                if (Bot.Hand.Where(card => card.IsCode(hand.Id)).Count() > 1)
                {
                    AI.SelectCard(hand);
                    return;
                }
            }

            // check discard list
            List<int> discardList = new List<int>{
                CardId.CrossoutDesignator, _CardId.PotOfDesires, CardId.TenyiSpirit_Ashuna, CardId.TenyiSpirit_Vishuda,
                CardId.TenyiSpirit_Adhara, CardId.NibiruThePrimalBeing, CardId.SwordsoulSacredSummit, CardId.IncredibleEcclesiaTheVirtuous,
                _CardId.InfiniteImpermanence, _CardId.CalledByTheGrave, CardId.SwordsoulOfTaia, CardId.SwordsoulOfMoYe,
                CardId.SwordsoulStrategistLongyuan, _CardId.AshBlossom, _CardId.MaxxC, _CardId.EffectVeiler,
                CardId.SwordsoulEmergence,  CardId.SwordsoulBlackout
            };
            foreach (int discardCheck in discardList)
            {
                if (Bot.HasInHand(discardCheck))
                {
                    AI.SelectCard(discardCheck);
                    return;
                }
            }

        }
    }
}
