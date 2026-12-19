namespace WindBot.Game.AI.Decks;

public partial class NekoExecutor
{
    private bool ActivateNekoField()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.Hand)
            return Count.CheckActivate(Card.Id);
        else if (Card.Location == CardLocation.SpellZone)
            Count.AddActivate(CardId.Neko_Field);
        else if (Card.Location == CardLocation.Grave)
            return !Count.CheckActivate(CardId.Neko_Sycro_Lollipop);
        return true;
    }

    private bool ActivateNekoQuick()
    {
        if (Duel.CurrentChain.Any(i => i.IsCode(Card.Id)))
            return false;
        if (Duel.LastChainPlayer == 0 && !Duel.LastChainTargets.Any(i => i.HasSetcode(SetCode.Neko)
            && Bot.GetMonsters().Contains(i)))
            return false;
        if (Duel.CurrentChain.Any(i => i.IsCode(CardId.Neko_Link))
            && Bot.GetMonsters().Count(i => i.HasSetcode(SetCode.Neko)) < 4
        )
            return false;
        else if (Duel.LastChainPlayer == 1 && Duel.LastChainTargets.Any(i => i.HasSetcode(SetCode.Neko)
            && Bot.GetMonsters().Contains(i)) && Enemy.GetFieldCount() >= 2 && Count.CheckActivate(Card.Id + 1))
            return true;
        if (Duel.Player == 0 && Count.CheckActivate(Card.Id)
                && ((Bot.HasInGraveyard(CardId.Neko_Marshmallow)
                && Count.CheckActivate(CardId.Neko_Marshmallow)
            ) || (
                Bot.GetMonsters().Any(i => i.LinkCount == 1)
                && !Bot.GetMonsters().Any(i => i.Level == 1)
                && !Bot.Hand.Any(i => i.HasSetcode(SetCode.Neko) && i.HasType(CardType.Monster) && Count.CheckActivate(i.Id + 1))
                && Bot.Graveyard.Any(i => i.HasSetcode(SetCode.Neko) && i.Level == 1)
            )))
            return true;
        if (Duel.Player == 1
            && Bot.GetMonsters().Any(i => i.IsCode(CardId.Neko_Link) && !DefaultCheckWhetherCardIsNegated(i))
            && Bot.GetMonsters().Any(i => i.Level == 1)
            && Bot.GetMonsters().Count(i => (i.Level == 1 || i.LinkCount == 1) && i.HasAttribute(CardAttribute.Light) && i.HasRace(CardRace.Beast)) >= 2
            && Enemy.GetMonsters().Count(i => i.IsFaceup()) + Enemy.GetSpellCount() >= 2
            && Count.CheckActivate(Card.Id + 1)
        )
            return true;
        return false;
    }

    private bool ActivateNekoFieldII()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.Hand)
            return !Count.CheckActivate(CardId.Neko_Field) || (
                    !Count.CheckActivate(CardId.Neko_Link)
                    && !Bot.HasInHand(CardId.Neko_Field)
                    && !Bot.HasInSpellZone(CardId.Neko_Field)
                );
        else if (Card.Location == CardLocation.Grave)
            return !Count.CheckActivate(CardId.Neko_Sycro_Lollipop);
        return true;
    }

    private bool ActivateNekoMarshmallow()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIdIsNegated(Card.Id)
                || Bot.GetMonsterCount() >= 3) return false;
            Count.AddActivate(CardId.Neko_Marshmallow + 1);
            return true;
        }
        else
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            Count.AddActivate(CardId.Neko_Marshmallow);
            return true;
        }
    }

    private bool ActivateNekoMarshmallowII()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIdIsNegated(Card.Id)
                || Bot.HasInGraveyard(Card.Id)) return false;
            if (Bot.HasInHand(CardId.Neko_Quick) && Count.CheckActivate(Card.Id)) return false;
            Count.AddActivate(CardId.Neko_Marshmallow + 1);
            return true;
        }
        return false;
    }

    private bool Activate()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == Util.GetStringId(Card.Id, 1))
        {
            if (Duel.LastChainTargets.Contains(Card))
            {
                Count.AddActivate(Card.Id + 1);
                return true;
            }
            if (Bot.Graveyard.Count(i => i.HasSetcode(SetCode.Neko) && i.HasType(CardType.Monster)) < 2
                && !Bot.HasInMonstersZoneOrInGraveyard(CardId.Neko_Link)
            )
                return false;
            if (Count.CheckActivate(CardId.Neko_Cake)
                || Count.CheckActivate(CardId.Neko_Cookie)
                || Count.CheckActivate(CardId.Neko_Lollipop)
                || Count.CheckActivate(CardId.Neko_Marshmallow)
                || Bot.HasInGraveyard(CardId.Neko_Link)
                || Bot.GetMonsters().Any(i => i.IsCode(CardId.Neko_Link) && (!DefaultCheckWhetherCardIsNegated(i) || Duel.Player == 0)))
            {
                Count.AddActivate(Card.Id + 1);
                return true;
            }
            return false;
        }
        else
        {
            if (Card.IsCode(CardId.Neko_Sycro_Cookie)
                && !Enemy.GetMonsters().Any(i => i.IsFaceup()
                    && !i.HasType(CardType.Link | CardType.Token)
                    && !i.IsShouldNotBeTarget()
                    && !i.IsShouldNotBeMonsterTarget()))
                return false;
            Count.AddActivate(Card.Id);
            return true;
        }
    }
}
