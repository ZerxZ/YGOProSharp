namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private bool MinervaTheExaltedEffect()
    {
        if (!ShouldMillCards())
            return false;

        if (Card.Location == CardLocation.MonsterZone)
        {
            if (DefaultCheckWhetherCardIsNegated(Card))
                return false;

            SelectXyzDetachMaterial();
            _minervaTheExaltedUsed = true;
            return true;
        }

        return Card.Location == CardLocation.Grave &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool Number39UtopiaEffect()
    {
        if (Duel.Player == 0)
            return false;

        SelectXyzDetachMaterial();
        return true;
    }

    private bool NumberS39UtopiaTheLightningEffect()
    {
        if (!DefaultNumberS39UtopiaTheLightningEffect())
            return false;

        SelectXyzDetachMaterial();
        return true;
    }

    private bool EvilswarmExcitonKnightEffect()
    {
        if (!DefaultEvilswarmExcitonKnightEffect() || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        SelectXyzDetachMaterial();
        return true;
    }

    private bool Number101SilentHonorARKEffect()
    {
        if (ActivateDescription == 96) return true;

        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        ClientCard target = GetEnemyTargetPriority(SpecialSummonedAttackers()).FirstOrDefault();
        if (target == null)
            return false;

        SelectXyzDetachMaterial();
        AI.SelectNextCard(target);
        return true;
    }

    private bool CastelEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        ClientCard target;
        if (ActivateDescription == Util.GetStringId(CardId.CastelTheSkyblasterMusketeer, 1))
        {
            target = GetEnemyTargetPriority(
                Enemy.GetMonsters().Concat(Enemy.GetSpells()).Where(card => card.IsFaceup()))
                .FirstOrDefault();
        }
        else
        {
            target = GetEnemyTargetPriority(
                Enemy.GetMonsters().Where(card => card.IsFaceup() && !card.HasType(CardType.Link)))
                .FirstOrDefault();
            if (target != null && Util.GetProblematicEnemyMonster() == null)
                return false;
        }
        if (target == null)
            return false;

        SelectXyzDetachMaterial();
        AI.SelectNextCard(target);
        return true;
    }

    private bool DanteEffect()
    {
        if (Card.Location != CardLocation.MonsterZone ||
            !ShouldMillCards() ||
            DefaultCheckWhetherCardIsNegated(Card))
        {
            return false;
        }

        SelectXyzDetachMaterial();
        AI.SelectNumber(Math.Min(3, Bot.Deck.Count));
        return true;
    }
}
