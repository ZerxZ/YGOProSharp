namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool SakitamaActivate()
    {
        // summon
        if (Card.Location == CardLocation.Hand)
        {
            // summon for xyz
            if (Bot.GetMonsters().Count(card => CheckAbleForXyz(card)) == 1)
            {
                AI.SelectCard(CardId.Aratama, CardId.Sakitama);
                sakitamaEffect1Activated = true;
                return true;
            }

            // summon for summon donner
            if (!CheckLessOperation(CardLocation.Hand) && Bot.HasInExtra(CardId.DonnerDaggerFurHire) &&
                !Bot.HasInHand(CardId.ExosisterMartha) || Bot.HasInHandOrInSpellZone(CardId.ExosisterReturnia))
            {
                List<ClientCard> illegalList = Bot.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Xyz) && card.Level != 4
                    && (card.Data == null || !card.HasSetcode(SetcodeExosister))).ToList();
                if (illegalList.Count() > 0)
                {
                    if (illegalList.Count() == 1)
                    {
                        List<ClientCard> otherMaterialList = Bot.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Xyz)).ToList();
                        otherMaterialList.Sort(CardContainer.CompareCardAttack);
                        illegalList.AddRange(otherMaterialList);
                    }
                    if (illegalList.Count() == 1)
                    {
                        Logger.DebugWriteLine("===Exosister: activate sakitama for donner");
                        AI.SelectCard(CardId.Aratama, CardId.Sakitama);
                        sakitamaEffect1Activated = true;
                        return true;
                    }
                }
            }
            return false;
        }
        // add to hand
        if (Card.Location == CardLocation.Grave)
        {
            AI.SelectCard(CardId.Sakitama, CardId.Aratama);
            return true;
        }
        return true;
    }

    public bool DonnerDaggerFurHireActivate()
    {
        if (CheckAtAdvantage() && !Bot.HasInHand(CardId.ExosisterMartha) && !Bot.HasInHandOrInSpellZone(CardId.ExosisterReturnia))
        {
            return false;
        }

        ClientCard targetCard = Util.GetProblematicEnemyMonster(canBeTarget: true);
        if (targetCard == null)
        {
            List<ClientCard> enemyMonsters = Enemy.GetMonsters();
            if (enemyMonsters.Count() > 0)
            {
                enemyMonsters.Sort(CardContainer.CompareCardAttack);
                enemyMonsters.Reverse();
                targetCard = enemyMonsters[0];
            }
        }

        if (targetCard != null)
        {
            AI.SelectCard(Card);
            AI.SelectNextCard(targetCard);
            return true;
        }

        return false;
    }

    public bool AratamaSummonCheck()
    {
        if (sakitamaEffect1Activated || CheckCalledbytheGrave(CardId.Aratama) > 0 || CheckCalledbytheGrave(CardId.Sakitama) > 0)
        {
            return false;
        }
        if (!DefaultCheckWhetherBotCanSearch() && CheckAtAdvantage())
        {
            return false;
        }
        if (Bot.HasInDeck(CardId.Sakitama))
        {
            summoned = true;
            return true;
        }
        return false;
    }

    public bool ForSakitamaSummonCheck()
    {
        if (sakitamaEffect1Activated || CheckCalledbytheGrave(CardId.Sakitama) > 0 || CheckLessOperation(CardLocation.Hand))
        {
            return false;
        }
        if (Bot.Hand.Count(card => card?.Data != null && Card != card && card.IsCode(CardId.Sakitama)) == 0)
        {
            return false;
        }
        if (!DefaultCheckWhetherBotCanSearch() && CheckAtAdvantage())
        {
            return false;
        }
        if (Card?.Data != null && !Card.IsCode(CardId.ExosisterMartha) && Card.Level == 4)
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool DonnerDaggerFurHireSpSummonCheck()
    {
        if (!Bot.HasInHand(CardId.ExosisterMartha) && !Bot.HasInHandOrInSpellZone(CardId.ExosisterReturnia))
        {
            return false;
        }

        if (CheckLessOperation(CardLocation.Extra))
        {
            return false;
        }

        List<ClientCard> illegalList = Bot.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Xyz) && card.Level != 4
            && (card.Data == null || !card.HasSetcode(SetcodeExosister))).ToList();

        if (illegalList.Count() == 1)
        {

            List<ClientCard> otherMaterialList = Bot.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Xyz)).ToList();
            otherMaterialList.Sort(CardContainer.CompareCardAttack);
            illegalList.AddRange(otherMaterialList);
        }
        if (illegalList.Count() > 1)
        {
            AI.SelectMaterials(illegalList);
            return true;
        }

        return false;
    }
}
