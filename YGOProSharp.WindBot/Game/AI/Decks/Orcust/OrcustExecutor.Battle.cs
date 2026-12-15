namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (attacker.IsCode(CardId.TrickstarCandina) && Bot.HasInHand(CardId.TrickstarCarobein))
                attacker.RealPower = attacker.RealPower + 1800;

            if (attacker.IsCode(CardId.BorrelswordDragon) && !attacker.IsDisabled() &&
                !BorrelswordDragonUsed && defender.IsFaceup())
            {
                int halfAttack = (defender.Attack + 1) / 2;
                attacker.RealPower += halfAttack;
                if (defender.IsAttack())
                    defender.RealPower = halfAttack;
            }
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    private bool BorrelswordDragonSummon()
    {
        if (Util.IsTurn1OrMain2())
            return false;

        List<ClientCard> mats = Bot.MonsterZone.GetMatchingCards(card => card.IsFaceup() && card.HasType(CardType.Effect) && card.Attack <= 2000).ToList();
        mats.Sort(CardContainer.CompareCardAttack);
        mats.Reverse();

        List<ClientCard> selected = LinkMaterialSearch.Enumerate(mats, 4, 3, 4)
            .FirstOrDefault(materials => Util.GetBotAvailZonesForLink(materials) != 0);
        if (selected != null)
        {
            AI.SelectMaterials(selected);
            return true;
        }
        return false;
    }

    private bool BorrelswordDragonEffect()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.BorrelswordDragon, 1))
        {
            BorrelswordDragonUsed = true;
            return true;
        }
        if (Duel.Player == 0 && (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2)) return false;

        static bool CanChangePosition(ClientCard c) => c.IsAttack() && !c.HasType(CardType.Link);
        var target = Bot.MonsterZone.GetFirstMatchingCard(c => CanChangePosition(c) && c.Attacked && !c.IsShouldNotBeTarget());
        if (target == null && !Bot.MonsterZone.IsExistingMatchingCard(CanChangePosition))
            target = Enemy.MonsterZone.GetFirstMatchingCard(c => CanChangePosition(c) && !c.IsShouldNotBeTarget());
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool MonsterRepos()
    {
        if (Card.IsFacedown())
            return true;
        return DefaultMonsterRepos();
    }
}
