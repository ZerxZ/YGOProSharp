namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    private bool ShouldSetTrap()
    {
        switch (Card.Id)
        {
            case _CardId.InfiniteImpermanence:
                // do not set infinite impermanence if don't need to set other cards
                if (Bot.GetMonsterCount() == 0 && Bot.GetSpellCount() == 0
                    && !Bot.Hand.Any(c => !c.IsCode(_CardId.InfiniteImpermanence) && (c.IsTrap() || c.HasType(CardType.QuickPlay)))
                    && Bot.Hand.Count() <= 6)
                {
                    return false;
                }
                break;
            case CardId.SongsOfTheDominators:
                // do not set songs of the dominators if don't need to set
                if (!Bot.Graveyard.Any(c => c.IsMonster()) && Bot.GetMonsterCount() == 0)
                {
                    return false;
                }
                if (Bot.GetSpells().Any(c => c.IsCode(CardId.SongsOfTheDominators) && c.IsFacedown()))
                {
                    return false;
                }
                break;
            case CardId.ApophisTheSwampDeity:
                // do not set swamp deity if don't need to set
                if (
                    !Bot.Hand.Any(c => c != Card && c.HasType(CardType.Continuous) && c.HasType(CardType.Trap)) &&
                    !Bot.GetSpells().Any(c => c != Card && c.HasType(CardType.Continuous) && c.HasType(CardType.Trap)) &&
                    !Bot.GetMonsters().Any(c => c != Card && c.HasType(CardType.Continuous) && c.HasType(CardType.Trap)) &&
                    !Bot.HasInHandOrInSpellZone(CardId.PrimiteDrillbeam) &&
                    !(Bot.GetMonsterCount() == 0
                        && !Bot.Hand.Any(c => c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity) && c != Card)
                        && !Bot.GetSpells().Any(c => c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity) && c != Card && c.IsFacedown())
                    )
                )
                {
                    return false;
                }
                break;
            case CardId.SolemnReport:
                {
                    if (Bot.LifePoints <= 1500)
                    {
                        return false;
                    }
                    break;
                }
            case CardId.ApophisTheSerpent:
            case CardId.DominusImpulse:
            case CardId.DominusPurge:
            case CardId.DominusSpark:
                if (Bot.GetSpells().Any(c => c.IsCode(Card.Id) && c.IsFacedown()))
                {
                    return false;
                }
                break;
            default:
                break;
        }
        return true;
    }

    public bool SpellSetFirst()
    {
        // pretend to have solemn report
        int setCount = Bot.GetSpells().Count(c => c.IsFacedown() && c.Sequence < 5);
        if (setCount < 2 && Bot.LifePoints > 1500)
        {
            if (setCount == 1 && !Bot.HasInSpellZone(CardId.SolemnReport) && Bot.HasInHand(CardId.SolemnReport) && Bot.GetSpells().Any(c => c.IsTrap() && c.IsFacedown()))
            {
                if (!Card.IsCode(CardId.SolemnReport))
                {
                    return false;
                }
                SelectSTPlace(Card, true);
                return true;
            }
            // if card should set
            List<ClientCard> canSetSpells = GetCanSetSpells();
            if (setCount + canSetSpells.Count() > 0 && canSetSpells.Contains(Card) && (!Bot.HasInHand(CardId.SolemnReport) || Card.IsTrap()))
            {
                bool avoidImpermanence = Card.IsCode(CardId.SolemnReport);
                SelectSTPlace(Card, avoidImpermanence);
                return true;
            }
        }
        return false;
    }

    public List<ClientCard> GetCanSetSpells()
    {
        List<ClientCard> canSetSpells = new List<ClientCard>();
        foreach (ClientCard card in Bot.Hand)
        {
            bool setFlag = false;
            switch (Card.Id)
            {
                case CardId.Terraforming:
                    setFlag |= Bot.HasInDeck(CardId.TreasuresOfTheKings) && DefaultCheckWhetherBotCanSearch();
                    break;
                case CardId.PrimiteLordlyLode:
                    setFlag |= PrimiteLordlyLodeActivateCheck() && !canSetSpells.Any(c => c.IsCode(CardId.PrimiteLordlyLode));
                    break;
                case CardId.DominusSpark:
                    setFlag |= !enemyActivateMonsterEffectFromHandGrave;
                    break;
                case _CardId.InfiniteImpermanence:
                case CardId.VerdictOfAnubis:
                case CardId.SolemnReport:
                    setFlag = true;
                    break;
                case CardId.DominusPurge:
                case CardId.DominusImpulse:
                    setFlag |= Enemy.GetMonsterCount() + Enemy.GetSpellCount() == 0;
                    break;
                case CardId.SongsOfTheDominators:
                    setFlag |= !Bot.Graveyard.Any(c => c.IsMonster());
                    break;
                case CardId.ApophisTheSwampDeity:
                    setFlag |= Bot.Hand.Any(c => c != card && c.HasType(CardType.Continuous) && c.HasType(CardType.Trap));
                    setFlag |= Bot.GetSpells().Any(c => c != card && c.HasType(CardType.Continuous) && c.HasType(CardType.Trap));
                    setFlag |= Bot.GetMonsters().Any(c => c != card && c.HasType(CardType.Continuous) && c.HasType(CardType.Trap));
                    break;
                case CardId.ApophisTheSerpent:
                    setFlag |= Bot.HasInDeck(CardId.ApophisTheSwampDeity);
                    setFlag |= Bot.HasInHandOrInSpellZone(CardId.ApophisTheSwampDeity);
                    break;
                default:
                    setFlag = false;
                    break;
            }
            if (setFlag)
            {
                canSetSpells.Add(card);
            }
        }
        return canSetSpells;
    }

    public bool SpellSet()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;

        if (Card.IsTrap() || Card.HasType(CardType.QuickPlay))
            return ShouldSetTrap() && SetWithImpermanence(avoidNegatedColumns: false);

        if (Enemy.HasInSpellZone(_CardId.AntiSpellFragrance, true) || Bot.HasInSpellZone(_CardId.AntiSpellFragrance, true))
        {
            if (Card.IsSpell() && !Bot.HasInSpellZone(Card.Id))
            {
                SelectSTPlace();
                return true;
            }
        }

        return false;
    }
}
