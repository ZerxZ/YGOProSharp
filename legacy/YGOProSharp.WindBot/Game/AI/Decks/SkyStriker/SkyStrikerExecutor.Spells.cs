namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool ReinforcementOfTheArmyEffect()
    {
        AI.SelectCard(CardId.Raye);
        return true;
    }

    private bool FoolishBurialGoodsEffect()
    {
        if (Bot.HasInDeck(CardId.MetalfoesFusion))
            AI.SelectCard(CardId.MetalfoesFusion);
        else if (!KagariSummoned && Bot.HasInExtra(CardId.Kagari))
            AI.SelectCard(CardId.Engage, CardId.WidowAnchor, CardId.HornetDrones);
        else
            AI.SelectCard(CardId.ReinforcementOfTheArmy, CardId.UpstartGoblin, CardId.TwinTwisters);
        return true;
    }

    private bool TwinTwistersEffect()
    {
        if (Util.ChainContainsCard(CardId.TwinTwisters))
            return false;

        List<ClientCard> targets = Enemy.GetSpells()
            .Where(card => card.IsFloodgate() || card.IsFacedown() ||
                card.HasType(CardType.Continuous) || card.HasType(CardType.Equip) ||
                card.HasType(CardType.Field) || card.HasType(CardType.Pendulum))
            .Where(card => !IsCurrentChainHandled(card))
            .Distinct()
            .ToList();
        if (targets.Count == 0)
            return false;

        bool hasPriorityTarget = targets.Any(card => card.IsFloodgate() || card.IsFaceup());
        if (Duel.Player == 1 && !hasPriorityTarget && Duel.Phase != DuelPhase.End &&
            targets.Count < 2)
            return false;

        targets = targets
            .OrderBy(card => card.IsFloodgate() ? 0 : card.IsFaceup() ? 1 : 2)
            .Take(2)
            .ToList();

        foreach (ClientCard target in targets)
            MarkCurrentChainHandled(target);
        SelectDiscard();
        AI.SelectNextCard(targets);
        return true;
    }

    private bool AfterburnersEffect()
    {
        ClientCard target = GetEnemyMonsterTarget(false);
        if (target == null)
            return false;
        MarkCurrentChainHandled(target);
        AI.SelectCard(target);
        return true;
    }

    private bool JammingWavesEffect()
    {
        ClientCard target = Enemy.GetSpells().FirstOrDefault(card => card.IsFacedown() && !IsCurrentChainHandled(card));
        if (target == null)
        {
            ClientCard field = Bot.GetFieldSpellCard();
            if (field != null && field.IsFacedown() && !IsCurrentChainHandled(field))
                target = field;
        }
        if (target == null)
            return false;
        AreaZeroSetForJamming = false;
        MarkCurrentChainHandled(target);
        AI.SelectCard(target);
        return true;
    }

    private bool EngageEffect()
    {
        AI.SelectCard(GetSkyStrikerSearchPriority(false));
        return true;
    }

    private bool HornetDronesEffect()
    {
        if (Bot.HasInMonstersZone(CardId.TopologicBomberDragon, true) &&
            Enemy.GetMonstersInMainZone().Count >= 2 &&
            !Duel.CurrentChainInfo.Any(chain => chain.ActivatePlayer == 0 &&
                chain.IsActivateCode(CardId.TopologicBomberDragon, CardId.HornetDrones)))
            return true;

        if (Duel.CurrentChain.Count > 0 || Duel.Player == 1)
            return false;

        if (Duel.Phase != DuelPhase.Main1)
            return false;

        if (Bot.GetMonstersExtraZoneCount() == 0)
            return true;

        if (!Bot.HasInMonstersZone(CardId.Linkuriboh))
        {
            if (!ShouldStartBorrelswordCombo(true))
                return false;
            BorrelswordComboStarted = true;
            return true;
        }

        return false;
    }

    private bool HerculesBaseEffect()
    {
        if (Card.Location == CardLocation.SpellZone && !Card.IsFacedown())
            return true;

        if (Card.Location == CardLocation.Grave)
        {
            List<ClientCard> targets = Bot.Graveyard
                .Where(card => !card.IsCode(CardId.HerculesBase) && card.HasSetcode(0x115))
                .ToList();
            AI.SelectCard(OrderCardsById(targets, new[]
            {
                CardId.Engage,
                CardId.Kagari,
                CardId.Shizuku,
                CardId.WidowAnchor,
                CardId.HornetDrones,
                CardId.SharkCannon,
                CardId.Afterburners,
                CardId.JammingWaves,
                CardId.Hayate,
                CardId.Raye,
                CardId.AreaZero,
                CardId.Multirole
            }, false));
            return true;
        }

        if (Util.IsTurn1OrMain2())
            return false;
        ClientCard monster = Util.GetBestBotMonster(true);
        if (monster == null)
            return false;

        int beatable = Enemy.GetMonsters().Count(target =>
            target.GetDefensePower() < monster.Attack && !target.IsMonsterInvincible());
        if (beatable == 0 || (beatable < 2 && !HaveThreeSpellsInGrave()))
            return false;
        AI.SelectCard(monster);
        return true;
    }

    private bool MetalfoesFusionEffect()
    {
        return Bot.Graveyard.Count(card => card.IsSpell()) > 3 || Bot.GetHandCount() < 3;
    }

    private bool SetHornetDrones()
    {
        return Util.IsTurn1OrMain2() && (SetWhenHandIsFull() || Bot.HasInMonstersZone(CardId.TopologicBomberDragon, true));
    }

    private bool SetWhenHandIsFull()
    {
        return Bot.GetSpellCountWithoutField() < 4 && Bot.Hand.Count > 6;
    }
}
