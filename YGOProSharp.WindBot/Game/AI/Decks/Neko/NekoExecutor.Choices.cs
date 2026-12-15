namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    public override void OnNewTurn()
    {
        Count.Clear();
        base.OnNewTurn();
    }

    private bool MonsterRepos()
    {
        if (!Enemy.GetMonsters().Any(i => i.IsDefense())
            && Util.GetTotalAttackingMonsterAttack(0) + Card.Attack >= Enemy.LifePoints + Util.GetTotalAttackingMonsterAttack(1)
            && Card.IsDefense()
            && !Count.ChkBeastOnly()
        )
            return true;
        return Card.IsFacedown();
    }

    private bool GoToBattlePhase()
    {
        if (!Enemy.GetMonsters().Any(i => i.IsDefense()))
        {
            if (Util.GetTotalAttackingMonsterAttack(0) >= Enemy.LifePoints + Util.GetTotalAttackingMonsterAttack(1)
            && !Count.ChkBeastOnly())
            {
                return true;
            }
        }
        return false;
    }

    public override void OnChainEnd()
    {
        Activate_Neko_Quick = false;
        base.OnChainEnd();
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if (Duel.Turn < 1)
            return CardPosition.FaceUpDefence;
        if (Enemy.GetMonsterCount() == 0)
            return CardPosition.FaceUpAttack;
        if (cardId == CardId.Herald_of_the_Arc_Light)
            return CardPosition.FaceUpDefence;
        if (Bot.HasInHandOrInSpellZone(CardId.Neko_Field)
            && new[]
                {
                    CardId.Neko_Cake,
                    CardId.Neko_Cookie,
                    CardId.Neko_Marshmallow,
                    CardId.Neko_Lollipop
                }.Contains(cardId)
        )
            return CardPosition.FaceUpAttack;
        return base.OnSelectPosition(cardId, positions);
    }

    public override int OnSelectOption(IList<int> options)
    {
        for (int idx = 0; idx < options.Count(); ++idx)
        {
            int option = options[idx];
            if (option == Util.GetStringId(CardId.Neko_Marshmallow, Duel.Player + 1))
                return idx;

            if (option == Util.GetStringId(CardId.Neko_Quick, 1) && (Duel.Player == 1 || Duel.LastChainPlayer == 1))
            {
                Activate_Neko_Quick = true;
                Count.AddActivate(CardId.Neko_Quick + 1);
                return idx;
            }
            else if (option == Util.GetStringId(CardId.Neko_Quick, 2))
            {
                Count.AddActivate(CardId.Neko_Quick);
                return idx;
            }
        }
        return base.OnSelectOption(options);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.Neko_Cake, 2))
            return Bot.Hand.Any(i => i.HasSetcode(SetCode.Neko) && !i.HasType(CardType.Field));
        else if (desc == Util.GetStringId(CardId.Neko_Lollipop, 2)
            || desc == Util.GetStringId(CardId.Neko_Cookie, 2))
            return true;
        else if (desc == Util.GetStringId(CardId.Neko_Marshmallow, 2))
        {
            if (Duel.Player == 0 && (!Bot.HasInGraveyard(CardId.Neko_Quick) || (Bot.HasInHand(CardId.Neko_Quick) && Count.CheckActivate(CardId.Neko_Quick)))
                && (!Count.CheckActivate(CardId.Neko_Field)
                || Bot.GetSpells().Any(i => i.IsCode(CardId.Neko_Field)))
            )
                return false;
            else if (Duel.Player == 1 && Bot.GetSpells().Any(i => i.IsCode(CardId.Neko_Field_II)))
                return false;
            return true;
        }

        return base.OnSelectYesNo(desc);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            if (cardId == CardId.Shamisen_Samsara_Sorrowcat && Bot.HasInExtra(CardId.Gravity_Controller) && Count.CheckActivate(cardId))
            {
                if ((Zones.z6 & available) > 0) return Zones.z6;
                if ((Zones.z5 & available) > 0) return Zones.z5;
            }
            else if (cardId == CardId.Neko_Link)
            {
                if ((Zones.z6 & available) > 0 && Bot.MonsterZone[3] == null) return Zones.z6;
                if ((Zones.z5 & available) > 0 && Bot.MonsterZone[1] == null) return Zones.z5;
            }
            int[] cards = new[]
                {
                    CardId.Neko_Sycro_Cake,
                    CardId.Neko_Sycro_Cookie,
                    CardId.Neko_Sycro_Lollipop
                };
            if (Duel.CurrentChain.Any(i => i.Controller == 0 && i.IsCode(cards))
                && Duel.GetCurrentSolvingChainInfo() != null
                && !Duel.GetCurrentSolvingChainInfo().IsActivateCode(cards)
                && Bot.GetMonstersInMainZone().Count() > 3
            )
            {
                if ((Zones.z6 & available) > 0) return Zones.z6;
                if ((Zones.z5 & available) > 0) return Zones.z5;
            }
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }
}
