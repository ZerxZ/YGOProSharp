namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    private bool StrategyActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;

        if (!Bot.HasInSpellZone(CardId.Strategy, true, true))
        {
            SelectSTPlace(Card, true);
            activatedCardIdList.Add(Card.Id);
            return true;
        }

        if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
        {
            if (!DefaultCheckWhetherBotCanSearch()) return false;
            if (!HasArchfiendCostForStrategy()) return false;

            int target = GetArchfiendSearchTarget(exceptId: CardId.Strategy);
            if (target == 0) return false;

            activatedCardIdList.Add(Card.Id + 1);

            AI.SelectCard(target);
            return true;
        }

        return false;
    }

    private bool RoyalActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (!DefaultCheckWhetherBotCanSearch()) return false;

        int target = GetArchfiendSearchTarget(exceptId: CardId.Royal);
        if (target == 0) return false;

        activatedCardIdList.Add(Card.Id);
        AI.SelectCard(target);
        return true;
    }

    private bool HighnessActivate()
    {
        if (CheckWhetherNegated()) return false;

        if (Card.Location == CardLocation.Grave)
        {
            return true;
        }

        // Normal Summon effect
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (!DefaultCheckWhetherBotCanSearch()) return false;
            if (!HasArchfiendCostInGrave()) return false;

            List<int> targets = GetHighnessSearchTargets();
            if (targets.Count < 2) return false;

            activatedCardIdList.Add(Card.Id);
            AI.SelectCard(targets[0], targets[1]);
            return true;
        }

        return false;
    }

    private bool HasArchfiendCostForStrategy()
    {
        return Bot.Hand.Any(c => c != null && (c.IsMonster() && c.HasRace(CardRace.Fiend) || c.HasSetcode(SetcodeArchfiend)))
            || Bot.Graveyard.Any(c => c != null && (c.IsMonster() && c.HasRace(CardRace.Fiend) || c.HasSetcode(SetcodeArchfiend)));
    }

    private bool HasArchfiendCostInGrave()
    {
        return Bot.Graveyard.Any(c => c != null && c.HasSetcode(SetcodeArchfiend));
    }

    private int GetArchfiendSearchTarget(int exceptId = 0)
    {
        List<int> priority = new List<int>
        {
            CardId.Royal,
            CardId.Highness,
            CardId.Origin,
            CardId.RegenArch,
            CardId.Usurpation,
            CardId.Makourai
        };

        foreach (int id in priority)
        {
            if (id == exceptId) continue;
            if (!Bot.HasInDeck(id)) continue;
            if (HasUnusedInHand(id)) continue;

            return id;
        }

        return 0;
    }

    private bool HasUnusedInHand(int id)
    {
        return Bot.HasInHand(id) && !IsArchfiendCardUsedThisTurn(id);
    }

    private List<int> GetHighnessSearchTargets()
    {
        return new List<int>
        {
            CardId.Origin,
            CardId.RegenArch,
            CardId.Makourai,
            CardId.Usurpation,
            CardId.Strategy,
            CardId.Royal
        }
        .Where(id => id != CardId.Highness)
        .Where(id => Bot.HasInDeck(id))
        .OrderBy(id => GetHighnessSearchPriority(id))
        .Take(2)
        .ToList();
    }

    private int GetHighnessSearchPriority(int id)
    {
        int score = 0;

        // ใบที่ใช้แล้วในเทิร์นนี้ ลด priority หนัก ๆ
        if (IsArchfiendCardUsedThisTurn(id))
            score += 1000;

        // มีอยู่แล้วในมือก็ไม่ค่อยอยากหยิบซ้ำ
        if (Bot.HasInHand(id))
            score += 200;

        // มี face-up อยู่แล้วก็ลด priority
        if (Bot.HasInMonstersZone(id, faceUp: true) || Bot.HasInSpellZone(id, true))
            score += 300;

        // base priority
        if (id == CardId.Royal) score += 1;
        else if (id == CardId.Usurpation) score += 2;
        else if (id == CardId.Origin) score += 3;
        else if (id == CardId.Makourai) score += 4;
        else if (id == CardId.Strategy) score += 5;
        else if (id == CardId.Playtime) score += 6;
        else if (id == CardId.Simul) score += 7;
        else if (id == CardId.SMSkull) score += 8;
        else score += 100;

        return score;
    }

    private bool IsArchfiendCardUsedThisTurn(int id)
    {
        if (activatedCardIdList.Contains(id)) return true;
        if (activatedCardIdList.Contains(id + 1)) return true;

        return false;
    }

    private int GetArchfiendCostPriority(ClientCard card)
    {
        if (card == null) return 999;

        int locationScore = 0;

        if (card.Location == CardLocation.Grave) locationScore = 0;
        else if (card.Location == CardLocation.Hand) locationScore = 100;
        else locationScore = 500;

        int cardScore = 100;

        if (card.IsCode(CardId.Playtime) && (card.Location == CardLocation.Hand)) cardScore = 1;
        else if (card.IsCode(CardId.Usurpation)) cardScore = 2;
        else if (card.IsCode(CardId.Strategy)) cardScore = 3;
        else if (card.IsCode(CardId.Highness)) cardScore = 4;
        else if (card.IsCode(CardId.Makourai)) cardScore = 6;
        else if (card.IsCode(CardId.Royal)) cardScore = 7;
        else if (card.IsCode(CardId.Origin)) cardScore = 8;
        else if (card.IsCode(CardId.SMSkull)) cardScore = 9;
        else if (card.IsCode(CardId.Playtime) && (card.Location == CardLocation.Grave)) cardScore = 501;
        else if (card.IsCode(CardId.Simul) && (card.Location == CardLocation.Grave)) cardScore = 502;

        return locationScore + cardScore;
    }
}
