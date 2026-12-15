namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    private bool BattlePhaseIsAvailableThisTurn()
    {

        return Duel.Player == 0
            && Duel.Turn > 1
            && Duel.Phase == DuelPhase.Main1;
    }

    private bool ShouldUseSamuelAttackForConfirmedLethal(
        ClientCard existingSamuel = null)
    {
        if (!BattlePhaseIsAvailableThisTurn()
            || Enemy.GetMonsterCount() + Enemy.GetSpellCount() > 0)
        {
            return false;
        }

        int samuelAttack = existingSamuel != null
            ? existingSamuel.Attack
            : (CardDatabase.Get(CardId.OfficiatorOfDoomSamuel) == null
                ? 0
                : CardDatabase.Get(CardId.OfficiatorOfDoomSamuel).Attack);
        int otherDamage = Bot.GetMonsters()
            .Where(c => c != null
                && c != existingSamuel
                && !c.IsCode(CardId.OfficiatorOfDoomSamuel))
            .Sum(GetPotentialAttackContribution);

        return otherDamage < Enemy.LifePoints
            && otherDamage + samuelAttack >= Enemy.LifePoints;
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        bool canAttack = positions.Contains(CardPosition.FaceUpAttack);
        bool canDefend = positions.Contains(CardPosition.FaceUpDefence);
        if (!canAttack || !canDefend)
            return base.OnSelectPosition(cardId, positions);

        NamedCard data = CardDatabase.Get(cardId);

        if (cardId == CardId.TheUndyingLegion)
        {
            DebugRoute("POSITION Undying: Attack; DEF is 0");
            return CardPosition.FaceUpAttack;
        }

        if (cardId == CardId.OfficiatorOfDoomSamuel)
        {
            if (ShouldUseSamuelAttackForConfirmedLethal())
            {
                DebugRoute("POSITION Samuel: Attack for confirmed lethal");
                return CardPosition.FaceUpAttack;
            }

            DebugRoute("POSITION Samuel: Defence; preserve interaction body");
            return CardPosition.FaceUpDefence;
        }

        if (Duel.Player == 1)
        {
            DebugRoute("POSITION " + cardId + ": Defence on opponent turn");
            return CardPosition.FaceUpDefence;
        }

        if (Duel.Turn == 1)
        {
            DebugRoute("POSITION " + cardId + ": Defence on first turn; no Battle Phase");
            return CardPosition.FaceUpDefence;
        }

        if (cardId == CardId.Varudras)
        {
            if (BattlePhaseIsAvailableThisTurn())
            {
                DebugRoute("POSITION Varudras: Attack; Battle Phase available");
                return CardPosition.FaceUpAttack;
            }

            DebugRoute("POSITION Varudras: Defence; no Battle Phase available");
            return CardPosition.FaceUpDefence;
        }

        if (BattlePhaseIsAvailableThisTurn()
            && data != null
            && data.Attack > 0)
        {
            return CardPosition.FaceUpAttack;
        }

        if (Duel.Phase >= DuelPhase.Main2
            || data == null
            || data.Defense >= data.Attack)
        {
            return CardPosition.FaceUpDefence;
        }

        return CardPosition.FaceUpAttack;
    }

    private bool MonsterRepos()
    {
        if (Card == null || !Card.IsMonster() || Duel.Player != 0)
            return false;

        if (Duel.Turn == 1)
            return false;

        if (Duel.Phase == DuelPhase.Main1)
        {

            if (Card.IsCode(CardId.OfficiatorOfDoomSamuel))
            {
                if (Card.IsDefense()
                    && ShouldUseSamuelAttackForConfirmedLethal(Card))
                {
                    DebugRoute("REPOS Samuel: Defence -> Attack for confirmed lethal");
                    return true;
                }
                return false;
            }

            if (Card.IsCode(CardId.Varudras))
            {
                if (Card.IsDefense())
                {
                    DebugRoute("REPOS Varudras: Defence -> Attack before Battle Phase");
                    return true;
                }
                return false;
            }

            return Card.IsDefense() && Card.Attack > 0;
        }

        if (Duel.Phase >= DuelPhase.Main2
            && !Card.IsCode(CardId.Varudras))
        {
            if (Card.IsCode(CardId.OfficiatorOfDoomSamuel))
                return Card.IsAttack();
            return Card.IsAttack() && Card.Defense > Card.Attack;
        }

        return false;
    }

    private bool SpellSet()
    {
        if (Card == null || !HasOpenSpellZone())
            return false;

        if (Card.IsTrap())
        {

            SelectSTPlace(Card, true);
            return true;
        }

        if (Card.HasType(CardType.QuickPlay))
        {
            SelectSTPlace(Card, true);
            return true;
        }

        return false;
    }
}
