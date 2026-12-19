namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    public bool CheckCardShouldNegate(ClientCard card)
    {
        if (card == null) return false;
        if (card.IsMonster() && card.HasSetcode(_Setcode.TimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (notToNegateIdList.Contains(card.Id)) return false;
        if (card.HasSetcode(_Setcode.Danger) && card.Location == CardLocation.Hand) return false;
        if (card.IsMonster() && card.Location == CardLocation.MonsterZone && card.HasPosition(CardPosition.Defence))
        {
            if (DefaultCheckWhetherNumber41IsActive()) return false;
        }
        if (DefaultCheckWhetherCardIsNegated(card)) return false;
        if (card.Location == CardLocation.SpellZone)
        {
            int sequence = card.Sequence;
            if (card.Controller == 1) sequence = 4 - sequence;
            if (infiniteImpermanenceNegatedColumns.Contains(sequence)) return false;
        }
        if (card.IsCode(_CardId.MulcharmyPurulia, _CardId.MulcharmyFuwalos, _CardId.MulcharmyNyalus, _CardId.MaxxC)) return false;
        if (card.IsDisabled()) return false;

        return true;
    }

    public bool PotOfExtravaganceActivate()
    {
        if (CheckWhetherNegated()) return false;
        SelectSTPlace(Card, true);
        AI.SelectOption(1);
        return true;
    }
}
