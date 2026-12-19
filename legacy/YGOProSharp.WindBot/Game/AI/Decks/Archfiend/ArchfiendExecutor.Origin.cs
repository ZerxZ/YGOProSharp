namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    private bool OriginActivate()
    {
        if (CheckWhetherNegated()) return false;

        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard() != null)
        {
            ClientCard last = Util.GetLastChainCard();

            if (last.IsMonster()
                && Bot.HasInMonstersZone(CardId.SMSkull, faceUp: true)
                && CheckLastChainShouldNegated())
            {
                currentNegateCardList.Add(last);
                return true;
            }

            return false;
        }

        if (Card.Location == CardLocation.Hand)
        {
            ClientCard tribute = GetOriginTributeCost();
            if (tribute == null) return false;

            AI.SelectCard(tribute);
            return true;
        }

        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Bot.HasInHand(CardId.SMSkull) || Bot.HasInDeck(CardId.SMSkull) || Bot.HasInGraveyard(CardId.SMSkull))
            {
                AI.SelectCard(CardId.SMSkull);
                return true;
            }
        }

        return false;
    }

    private bool OriginSpSummon()
    {
        if (Card.Location != CardLocation.Hand) return false;
        if (CheckWhetherNegated()) return false;

        ClientCard tribute = GetOriginTributeCost();
        if (tribute == null) return false;

        AI.SelectCard(tribute);
        return true;
    }

    private ClientCard GetOriginTributeCost()
    {
        List<ClientCard> candidates = new List<ClientCard>();

        candidates.AddRange(Bot.Hand.Where(c =>
            c != null
            && c != Card
            && c.HasSetcode(SetcodeArchfiend)));

        candidates.AddRange(Bot.GetMonsters().Where(c =>
            c != null
            && c != Card
            && c.HasSetcode(SetcodeArchfiend)));

        return candidates
            .OrderBy(c => GetOriginTributePriority(c))
            .FirstOrDefault(c => GetOriginTributePriority(c) < 9999);
    }

    private int GetOriginTributePriority(ClientCard card)
    {
        if (card == null) return 9999;

        if (card.IsCode(CardId.RegenArch) && card.Location == CardLocation.MonsterZone)
            return 9999;

        int locationScore = 0;

        if (card.Location == CardLocation.Hand) locationScore = 0;
        else if (card.Location == CardLocation.MonsterZone) locationScore = 100;
        else return 9999;

        int cardScore = 100;

        if (card.IsCode(CardId.Highness) && (card.Location == CardLocation.MonsterZone)) cardScore = -99;
        else if (card.IsCode(CardId.SMSkull)) cardScore = 2;
        else if (card.IsCode(CardId.Origin)) cardScore = 3;
        else if (card.IsCode(CardId.Highness)) cardScore = 4;
        else if (card.IsCode(CardId.RegenArch)) cardScore = 5;
        else if (card.IsCode(CardId.Royal)) cardScore = 6;

        return locationScore + cardScore;
    }

    private bool MakouraiActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;

        if (Card.Location == CardLocation.Grave)
        {
            if (Duel.Player != 0) return false;
            if (!Bot.HasInGraveyard(CardId.SMSkull)) return false;

            AI.SelectCard(CardId.SMSkull);
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        ClientCard target = GetBestMakouraiTarget();
        if (target == null) return false;

        bool canDestroySomething = Enemy.GetMonsters().Any(e =>
            e != null
            && e.IsFaceup()
            && e.Attack >= 0
            && e.Attack < target.Attack + 600);

        bool battlePush = Duel.Phase == DuelPhase.BattleStep || Duel.Phase == DuelPhase.Damage;

        if (!canDestroySomething && !battlePush) return false;

        if (Card.Location == CardLocation.Hand)
        {
            SelectSTPlace(Card, true);
        }

        AI.SelectCard(target);
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    private ClientCard GetBestMakouraiTarget()
    {
        List<ClientCard> archfiends = Bot.GetMonsters()
            .Where(c => c != null
                && c.IsFaceup()
                && c.HasSetcode(SetcodeArchfiend)
                && !c.IsDisabled())
            .OrderByDescending(c => CountMakouraiDestroyTargets(c))
            .ThenByDescending(c => c.Attack)
            .ToList();

        if (archfiends.Count <= 0) return null;

        return archfiends[0];
    }

    private int CountMakouraiDestroyTargets(ClientCard target)
    {
        if (target == null) return 0;

        int afterBoostAtk = target.Attack + 600;

        return Enemy.GetMonsters().Count(e =>
            e != null
            && e.IsFaceup()
            && e.Attack >= 0
            && e.Attack < afterBoostAtk);
    }

    private bool IsArchfiendBoardReady()
    {
        bool hasOrigin = Bot.HasInMonstersZone(CardId.Origin, faceUp: true);
        bool hasSMSkull = Bot.HasInMonstersZone(CardId.SMSkull, faceUp: true);
        bool hasRegen = Bot.HasInHandOrHasInMonstersZone(CardId.RegenArch) && Bot.HasInMonstersZone(CardId.RegenArch, faceUp: true);

        if (hasOrigin && hasSMSkull && hasRegen)
            return true;

        return false;
    }

    private int GetMurakumoDiscardPriority(ClientCard card)
    {
        if (card == null)
            return int.MaxValue;

        bool hasDuplicate = Bot.Hand.Count(c =>
            c != null && c.IsCode(card.Id)) > 1;

        int duplicateScore = hasDuplicate ? 0 : 10000;

        return duplicateScore
            + GetArchfiendCostPriority(card);
    }
}
