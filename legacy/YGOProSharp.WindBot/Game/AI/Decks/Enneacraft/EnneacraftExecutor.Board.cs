namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private bool CanMoveFlippedToScale(ClientCard card)
    {
        if (card == null || PendulumScaleCount() >= 2)
            return false;
        if (!IsLevel1(card.Id))
            return false;
        if (IsCore(card.Id) && !HasCoreOnMonsterZoneExcept(card.Id, card)
            && !Bot.Hand.Any(c => c != null && c.Id == card.Id))
            return false;
        return true;
    }

    private List<ClientCard> GetUnusedSearchScales()
    {
        return GetPendulumScales().Where(c => c != null && IsLevel1(c.Id)
                && !pendulumSearchAttempted.Contains(c.Id))
            .ToList();
    }

    private List<ClientCard> GetPendulumScales()
    {
        List<ClientCard> result = new List<ClientCard>();
        ClientCard left = Util.GetPZone(0, 0);
        ClientCard right = Util.GetPZone(0, 1);
        if (left != null)
            result.Add(left);
        if (right != null && !Object.ReferenceEquals(left, right))
            result.Add(right);

        return result.Where(c => c.IsFaceup() && c.HasType(CardType.Pendulum))
            .ToList();
    }

    private ClientCard GetFieldSpell()
    {
        return Bot.GetFieldSpellCard();
    }

    private bool IsCurrentFieldSpell(ClientCard card)
    {
        ClientCard field = GetFieldSpell();
        return field != null && card != null
            && (Object.ReferenceEquals(field, card)
                || card.Location == CardLocation.FieldZone && field.Id == card.Id);
    }

    private bool IsEnneapolisOnField()
    {
        ClientCard field = GetFieldSpell();
        return field != null && field.IsCode(CardId.Enneapolis) && field.IsFaceup();
    }

    private bool IsPendulumScale(ClientCard card)
    {
        return card != null && GetPendulumScales().Any(scale =>
            Object.ReferenceEquals(scale, card)
            || scale.Sequence == card.Sequence && scale.Id == card.Id);
    }

    private int PendulumScaleCount()
    {
        return GetPendulumScales().Count;
    }

    private List<ClientCard> GetFacedownEnneacraftMonsters()
    {
        return Bot.GetMonsters().Where(c => c != null && c.IsFacedown()
            && IsEnneacraftMonster(c)).ToList();
    }

    private List<ClientCard> GetFlippableFacedownEnneacraftMonsters()
    {
        return GetFacedownEnneacraftMonsters()
            .Where(c => !monstersSetThisTurn.Contains(c))
            .ToList();
    }

    private List<ClientCard> GetFaceupEnneacraftMonsters()
    {
        return Bot.GetMonsters().Where(c => c != null && c.IsFaceup()
            && IsEnneacraftMonster(c)).ToList();
    }

    private IEnumerable<ClientCard> GetFaceupLevel9SpellZoneCards()
    {
        return Bot.GetSpells().Where(c => c != null && c.IsFaceup()
            && IsLevel9(c.Id) && IsEnneacraftMonster(c));
    }

    private int OpenMonsterZones()
    {
        int count = 0;
        for (int i = 0; i < 5 && i < Bot.MonsterZone.Length; ++i)
        {
            if (Bot.MonsterZone[i] == null)
                count++;
        }
        return count;
    }

    private List<int> MissingCoreIds()
    {
        List<int> result = new List<int>();
        foreach (int id in CoreFourIds)
        {
            if (!Bot.Hand.Any(c => c != null && c.Id == id)
                && !Bot.MonsterZone.Any(c => c != null && c.Id == id))
                result.Add(id);
        }
        return result;
    }

    private bool HasCoreOnMonsterZone(int id)
    {
        return Bot.MonsterZone.Any(c => c != null && c.Id == id);
    }

    private bool HasCoreOnMonsterZoneExcept(int id, ClientCard except)
    {
        return Bot.MonsterZone.Any(c => c != null && !Object.ReferenceEquals(c, except)
            && c.Id == id);
    }

    private bool HasVisibleOwnCard(int id)
    {
        return Bot.Hand.Any(c => c != null && c.Id == id)
            || Bot.MonsterZone.Any(c => c != null && c.Id == id)
            || Bot.SpellZone.Any(c => c != null && c.Id == id)
            || Bot.Graveyard.Any(c => c != null && c.Id == id)
            || Bot.Banished.Any(c => c != null && c.Id == id);
    }

    private bool IsOwnMainPhase()
    {
        return Duel.Player == 0
            && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2);
    }

    private bool IsSpellActivationFromHandOrSet(ClientCard card)
    {
        return card != null && (card.Location == CardLocation.Hand
            || (card.Location == CardLocation.SpellZone
                || card.Location == CardLocation.FieldZone) && card.IsFacedown());
    }

    private bool IsPendulumPlacementPrompt(ClientCard card)
    {
        if (card == null || card.Location != CardLocation.Hand
            || !IsEnneacraftMonster(card) || !card.HasType(CardType.Pendulum))
            return false;
        return ActivateDescription == PendulumActivateDescription;
    }

    private bool IsEnneacraftMonster(ClientCard card)
    {
        return card != null && IsEnneacraftMonsterId(card.Id)
            && card.HasType(CardType.Monster)
            && card.HasSetcode(EnneacraftSetcode);
    }

    private bool IsEnneacraftMonsterId(int id)
    {
        return MonsterIds.Contains(id);
    }

    private bool IsLevel1(int id)
    {
        return Level1Ids.Contains(id);
    }

    private bool IsLevel9(int id)
    {
        return Level9Ids.Contains(id);
    }

    private bool IsCore(int id)
    {
        return CoreFourIds.Contains(id);
    }
}
