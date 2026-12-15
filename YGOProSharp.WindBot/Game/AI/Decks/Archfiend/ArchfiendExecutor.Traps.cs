namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    private bool Playtime()
    {
        if (CheckWhetherNegated(true, true, CardType.Trap)) return false;
        if (IsArchfiendBoardReady()) return false;
        if (Duel.Player == 0 && Bot.HasInHand(CardId.Royal)) return false;

        int target = GetPlaytimeTarget();
        if (target == 0) return false;

        AI.SelectCard(target);
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    private int GetPlaytimeTarget()
    {
        if (Duel.Player == 0)
        {
            if (CanPlaytimeSummon(CardId.Royal)) return CardId.Royal;
            if (!Bot.HasInMonstersZone(CardId.Origin, faceUp: true) && CanPlaytimeSummon(CardId.Origin)) return CardId.Origin;
            if (CanPlaytimeSummon(CardId.SMSkull)) return CardId.SMSkull;
            return 0;
        }

        if (Bot.HasInMonstersZone(CardId.Origin, faceUp: true) && Bot.HasInMonstersZone(CardId.SMSkull, faceUp: true))
            return 0;

        if (!Bot.HasInMonstersZone(CardId.Origin, faceUp: true) && CanPlaytimeSummon(CardId.Origin)) return CardId.Origin;
        if (!Bot.HasInMonstersZone(CardId.SMSkull, faceUp: true) && CanPlaytimeSummon(CardId.SMSkull)) return CardId.SMSkull;
        if (CanPlaytimeSummon(CardId.Royal)) return CardId.Royal;

        return 0;
    }

    private bool CanPlaytimeSummon(int id)
    {
        return Bot.HasInHand(id) || Bot.HasInDeck(id);
    }

    private bool Usurpation()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Bot.GetSpellCountWithoutField() >= 5) return false;
        int trapId = GetUsurpationTrapToSet();
        if (trapId == 0) return false;

        SelectSTPlace(Card, true);
        AI.SelectCard(trapId);
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    private int GetUsurpationTrapToSet()
    {
        if (IsArchfiendBoardReady() && CanSetArchfiendTrap(CardId.Simul))
            return CardId.Simul;

        if (Bot.HasInHand(CardId.Royal) && CanSetArchfiendTrap(CardId.Simul))
            return CardId.Simul;

        if (IsArchfiendCardUsedThisTurn(CardId.Royal) && CanSetArchfiendTrap(CardId.Simul))
            return CardId.Simul;

        if (Duel.Player == 1 && CanSetArchfiendTrap(CardId.Simul) && ShouldUseSimul())
            return CardId.Simul;

        if (CanSetArchfiendTrap(CardId.Playtime))
            return CardId.Playtime;

        if (CanSetArchfiendTrap(CardId.Simul))
            return CardId.Simul;

        return 0;
    }

    private bool Simul()
    {
        if (CheckWhetherNegated(true, true, CardType.Trap)) return false;
        activatedCardIdList.Add(Card.Id);
        return ShouldUseSimul();
    }

    private bool ShouldUseSimul()
    {
        if (Duel.Player == 1)
        {
            if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
            return Enemy.GetMonsters().Any(IsRitualFusionSynchroXyzLink);
        }
        return false;
    }

    private bool IsRitualFusionSynchroXyzLink(ClientCard card)
    {
        return card != null && card.IsFaceup() && card.IsMonster()
            && (card.HasType(CardType.Ritual)
                || card.HasType(CardType.Fusion)
                || card.HasType(CardType.Synchro)
                || card.HasType(CardType.Xyz)
                || card.HasType(CardType.Link));
    }

    private bool CanSetArchfiendTrap(int id)
    {
        return Bot.HasInGraveyard(id) || Bot.HasInDeck(id);
    }
}
