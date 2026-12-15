namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public bool Level4Summon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Extra)) return false;
        ClientCard leastAttackLevel4 = Bot.Hand.Where(c => c.Level == 4).OrderBy(c => c.Attack).FirstOrDefault();
        if (leastAttackLevel4 == null || Card != leastAttackLevel4) return false;

        if (GetLevel4CountOnField() == 1)
        {
            ClientCard target = Duel.MainPhase.SummonableCards.Where(c => c != null && c.Level == 4).OrderBy(c => c.Attack).FirstOrDefault();
            if (Card != target) return false;
            summonCount -= 1;
            return true;
        }

        return false;
    }

    public bool SpellSetCheck()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;

        // select place
        if ((Card.IsTrap() || Card.HasType(CardType.QuickPlay)))
        {
            // do not set infinite impermanence if don't need to set other cards
            if (Card.IsCode(_CardId.InfiniteImpermanence) && Bot.GetMonsterCount() == 0 && Bot.GetSpellCount() == 0
                && !Bot.Hand.Any(c => !c.IsCode(_CardId.InfiniteImpermanence) && (c.IsTrap() || c.HasType(CardType.QuickPlay)))
                && Bot.Hand.Count() <= 6)
            {
                return false;
            }

            if (Card.IsCode(CardId.RyzealPlugIn))
            {
                bool targetFlag = Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && (c.Level == 4 || c.IsCanRevive()));
                targetFlag |= Bot.Banished.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && (c.Level == 4 || c.IsCanRevive()));
                if (!targetFlag)
                {
                    return false;
                }
            }

            List<int> avoid_list = new List<int>();
            int setForInfiniteImpermanence = 0;
            for (int i = 0; i < 5; ++i)
            {
                if (Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFaceup() && Bot.SpellZone[4 - i] == null)
                {
                    avoid_list.Add(4 - i);
                    setForInfiniteImpermanence += (int)System.Math.Pow(2, 4 - i);
                }
            }
            if (Bot.HasInHand(_CardId.InfiniteImpermanence))
            {
                if (Card.IsCode(_CardId.InfiniteImpermanence))
                {
                    AI.SelectPlace(setForInfiniteImpermanence);
                    return true;
                }
                else
                {
                    SelectSTPlace(Card, false, avoid_list);
                    return true;
                }
            }
            else
            {
                SelectSTPlace();
            }
            return true;
        }

        else if (Enemy.HasInSpellZone(_CardId.AntiSpellFragrance, true) || Bot.HasInSpellZone(_CardId.AntiSpellFragrance, true))
        {
            if (Card.IsSpell() && !Bot.HasInSpellZone(Card.Id))
            {
                SelectSTPlace();
                return true;
            }
        }

        return false;
    }

    public bool ChangePositionFirst()
    {
        if (Card.IsFacedown() && Card.Level == 4)
        {
            return true;
        }

        if (Enemy.MonsterZone.Any(c => c != null && c.HasPosition(CardPosition.FaceUpDefence) && !c.IsDisabled() && c.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir)))
        {
            return false;
        }

        if (Card.IsCode(_CardId.Number41BagooskatheTerriblyTiredTapir))
        {
            bool haveDangerMonster = Enemy.MonsterZone.Any(c => c != null && c.IsFloodgate() && !c.IsDisabled());
            if (Card.IsDefense())
            {
                return !haveDangerMonster && !Util.IsTurn1OrMain2();
            } else
            {
                return haveDangerMonster || Util.IsTurn1OrMain2();
            }
        }

        return false;
    }

    protected override bool DefaultSetForDiabellze()
    {
        if (base.DefaultSetForDiabellze())
        {
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }
}
