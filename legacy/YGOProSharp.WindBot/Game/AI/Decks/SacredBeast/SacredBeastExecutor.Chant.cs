namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool IsMartyrNegatedOrInterrupted()
    {
        ClientCard martyr = Bot.GetMonsters()
            .FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.MartyrOfTheSacredBeasts));
        if (martyr == null) return false;
        if (DefaultCheckWhetherCardIsNegated(martyr) || martyr.IsDisabled()) return true;

        /*return CountFaceupSpellTrap(CardId.SkyfireOfTheSacredBeast) == 0
            && !Bot.HasInSpellZone(CardId.SkyfireOfTheSacredBeast, true)
            && HasCardAccessible(CardId.UnleashingTheSacredBeasts);*/
        return false;
    }

    private bool HasCardAccessible(int id)
    {
        return Bot.HasInHand(id)
            || Bot.HasInSpellZone(id, true)
            || Bot.HasInMonstersZone(id, true)
            || Bot.Graveyard.Any(c => c != null && c.IsCode(id));
    }

    private int CountFaceupSpellTrap(int id)
    {
        return Bot.GetSpells().Count(c => c != null && c.IsFaceup() && c.IsCode(id));
    }

    private bool LinkuribohSummon()
    {
        if (!IsMartyrNegatedOrInterrupted()) return false;

        ClientCard martyr = Bot.GetMonsters()
            .FirstOrDefault(c => c != null
                && c.IsFaceup()
                && c.Level == 1
                && c.IsCode(CardId.MartyrOfTheSacredBeasts));

        if (martyr == null) return false;

        AI.SelectMaterials(new List<ClientCard> { martyr });
        return true;
    }

    private bool PhantasmalSacredBeastsOfChaosActivate()
    {
        if (CheckWhetherNegated(true, false, CardType.Monster)) return false;

        List<ClientCard> targetList = GetMonsterListForTargetNegate(true, CardType.Monster);
        if (targetList.Count == 0) return false;

        ClientCard target = targetList.FirstOrDefault(c =>
            c != null
            && c.Controller == 1
            && c.IsFaceup()
            && !c.IsDisabled()
            && c.HasType(CardType.Effect)
        );

        if (target == null) return false;

        if (Duel.LastChainPlayer != 1
            && !target.IsMonsterShouldBeDisabledBeforeItUseEffect()
            && !target.IsMonsterDangerous())
        {
            return false;
        }

        AI.SelectCard(target);
        currentNegateCardList.Add(target);
        return true;
    }

    private bool DivineAbyssActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Trap)) return false;

        if (Card.Location == CardLocation.SpellZone)
        {
            if (Duel.Player != 1) return false;
            if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer != 1)
                return false;
            if (CountFaceupSpellTrap(CardId.DivineAbyssOfTheSacredBeast) < 3
                && Bot.GetSpellCount() <= 3
                && Bot.HasInDeck(CardId.DivineAbyssOfTheSacredBeast))
            {
                return true;
            }
            List<ClientCard> targetList = GetNormalEnemyTargetList(canBeTarget: true, ignoreCurrentDestroy: true, selfType: CardType.Trap)
            .Where(c => c != null && c.Controller == 1 && c.Location == CardLocation.MonsterZone && c.IsFaceup()).ToList();

            if (targetList.Count == 0) return false;

            return true;
        }

        if (Card.Location == CardLocation.Grave
            && Duel.Player == 1
            && Duel.Phase == DuelPhase.End)
        {
            return true;
        }

        return false;
    }

    private bool DestructionChantActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Trap)) return false;

        if (Card.Location == CardLocation.SpellZone)
        {
            if (Duel.LastChainPlayer != 1) return false;
            if (!CheckLastChainShouldNegated()) return false;
            if (!HasSacredBeastInGYForDestructionChant()) return false;

            if (!HasFreeMonsterZone()) return false;

            int summonTarget = PickDestructionChantSummonTarget();
            if (summonTarget == 0) return false;

            return true;
        }

        if (Card.Location == CardLocation.Grave)
        {
            if (ShouldWaitRavielBoardWipe())
                return false;

            if (!CanMakePhantasmalFusion()) return false;
            return true;
        }

        return false;
    }

    private bool HasSacredBeastInGYForDestructionChant()
    {
        return Bot.Graveyard.Any(c => c != null && c.HasSetcode(SetcodeSacredBeast));
    }

    private int PickDestructionChantSummonTarget()
    {
        if (CountLevel10MonstersOnField() >= 2
            && Bot.HasInGraveyard(CardId.MartyrOfTheSacredBeasts))
        {
            return CardId.MartyrOfTheSacredBeasts;
        }

        int[] priority =
        {
            CardId.RavielSacredBeastOfEndlessEternity,
            CardId.HamonSacredBeastOfSinfulCatastrophe,
            CardId.UriaSacredBeastOfCataclysmicFire
        };

        foreach (int id in priority)
        {
            if (Bot.HasInMonstersZone(id, true)) continue;
            if (Bot.HasInGraveyard(id)) return id;
        }
        return 0;
    }

    private bool CanMakePhantasmalFusion()
    {
        int materialCount = Bot.GetMonsters().Count(c => c != null && c.IsFaceup() && IsPhantasmalChaosMaterial(c))
                            + Bot.Hand.Count(c => c != null && IsPhantasmalChaosMaterial(c));

        return materialCount >= 3;
    }

    private bool PhantasmalSacredBeastsOfChaosSummon()
    {
        return Bot.GetMonsters()
            .Count(c => c != null && c.IsFaceup() && IsPhantasmalChaosMaterial(c)) >= 3;
    }

    private bool IsPhantasmalChaosMaterial(ClientCard card)
    {
        return card != null
            && card.IsMonster()
            && card.Level == 10
            && !card.IsCode(CardId.PhantasmalSacredBeastsOfChaos)
            && (card.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe)
                || card.IsCode(CardId.RavielSacredBeastOfEndlessEternity)
                || card.IsCode(CardId.UriaSacredBeastOfCataclysmicFire)
            );
    }

    private int CountLevel10MonstersOnField()
    {
        return Bot.GetMonsters().Count(c => c != null && c.IsFaceup() && c.Level == 10 && c.HasSetcode(SetcodeSacredBeast));
    }

    private bool HasFreeMonsterZone()
    {
        return Bot.GetMonstersInMainZone().Count(c => c != null) < 5;
    }

    private int CountFaceupMartyrOnField()
    {
        return Bot.GetMonsters().Count(c => c != null && c.IsFaceup() && c.IsCode(CardId.MartyrOfTheSacredBeasts));
    }
}
