namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // activate of AshBlossom_JoyousSpring
    public bool AshBlossom_JoyousSpringActivate()
    {
        if (NegatedCheck(true) || CheckLastChainNegated()) return false;
        return DefaultAshBlossomAndJoyousSpring();
    }

    // activate of PSYGamma
    public bool PSYGammaActivate()
    {
        if (NegatedCheck(true)) return false;
        return true;
    }

    // activate of MaxxC
    public bool MaxxCActivate()
    {
        if (NegatedCheck(true)) return false;
        if (!DefaultCheckWhetherBotCanDraw()) return false;
        return DefaultMaxxC();
    }

    // activate of CalledbytheGrave
    public bool CalledbytheGraveActivate()
    {
        if (NegatedCheck(true)) return false;
        if (Duel.LastChainPlayer == 1)
        {
            // negate
            if (Util.GetLastChainCard().IsMonster())
            {
                int code = Util.GetLastChainCard().GetOriginCode();
                if (code == 0) return false;
                if (CheckCalledbytheGrave(code) > 0) return false;
                ClientCard target = Enemy.Graveyard.GetFirstMatchingCard(card => card.IsMonster() && card.IsOriginalCode(code));
                if (target != null)
                {
                    if (!(Card.Location == CardLocation.SpellZone))
                    {
                        SelectSTPlace(null, true);
                    }
                    AI.SelectCard(target);
                    currentNegatingIdList.Add(code);
                    return true;
                }
            }

            // banish target
            foreach (ClientCard cards in Enemy.Graveyard)
            {
                if (Duel.ChainTargets.Contains(cards))
                {
                    int code = cards.GetOriginCode();
                    AI.SelectCard(cards);
                    currentNegatingIdList.Add(code);
                    return true;
                }
            }

            // become targets
            if (Duel.ChainTargets.Contains(Card))
            {
                List<ClientCard> enemy_monsters = Enemy.Graveyard.GetMatchingCards(card => card.IsMonster()).ToList();
                if (enemy_monsters.Count > 0)
                {
                    enemy_monsters.Sort(CardContainer.CompareCardAttack);
                    enemy_monsters.Reverse();
                    int code = enemy_monsters[0].GetOriginCode();
                    AI.SelectCard(enemy_monsters);
                    currentNegatingIdList.Add(code);
                    return true;
                }
            }
        }

        // avoid danger monster in grave
        if (Duel.LastChainPlayer == 1) return false;
        List<ClientCard> targets = CheckDangerousCardinEnemyGrave(true);
        if (targets.Count() > 0)
        {
            int code = targets[0].GetOriginCode();
            if (!(Card.Location == CardLocation.SpellZone))
            {
                SelectSTPlace(null, true);
            }
            AI.SelectCard(targets);
            currentNegatingIdList.Add(code);
            return true;
        }

        return false;
    }

    // activate of CrossoutDesignator
    public bool CrossoutDesignatorActivate()
    {
        if (NegatedCheck(true) || CheckLastChainNegated()) return false;
        // negate
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard() != null)
        {
            int code = Util.GetLastChainCard().GetOriginCode();
            if (code == 0) return false;
            if (CheckCalledbytheGrave(code) > 0) return false;
            if (Bot.HasInDeck(code))
            {
                if (!(Card.Location == CardLocation.SpellZone))
                {
                    SelectSTPlace(null, true);
                }
                AI.SelectAnnounceID(code);
                currentNegatingIdList.Add(code);
                return true;
            }
        }
        return false;
    }

    // activate of Impermanence
    public bool InfiniteImpermanenceActivate()
    {
        if (SpellNegatable() || CheckLastChainNegated()) return false;
        // 这套卡组还会在战斗阶段预先处理阻止薇儿发动效果的怪兽。
        if (Duel.LastChainPlayer != 0)
        {
            var target = Enemy.GetMonsters().FirstOrDefault(c => !c.IsDisabled() && (c.IsMonsterShouldBeDisabledBeforeItUseEffect()
                || c.IsFloodgate() || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2
                    && (c.IsMonsterDangerous() || c.IsMonsterInvincible()
                        || (c.IsMonsterHasPreventActivationEffectInBattle() && Bot.HasInMonstersZone(CardId.MadameVerre))))));
            if (target != null)
            {
                if (Card.Location == CardLocation.Hand) SelectSTPlace(Card, true);
                AI.SelectCard(target);
                return true;
            }
        }
        return TryCounterWithImpermanence();
    }
}
