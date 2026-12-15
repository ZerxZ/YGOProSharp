namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool EvenlyMatched_ready()
    {
        if (!Bot.HasInHand(CardId.EvenlyMatched) ||
            Duel.Turn < 2 ||
            Duel.Phase >= DuelPhase.Main2 ||
            Enemy.GetFieldCount() < 3 ||
            Bot.GetSpellCount() != 0)
            return false;

        if (Bot.GetFieldCount() == 0)
            return true;

        ClientCard iblee = Bot.GetMonsters()
            .FirstOrDefault(card => card.IsCode(CardId.Iblee));
        return Bot.GetFieldCount() == 1 &&
            iblee != null &&
            GetEvenlyMatchedCrashTarget(iblee) != null;
    }

    private ClientCard GetEvenlyMatchedCrashTarget(ClientCard iblee)
    {
        ClientCard target = Enemy.GetMonsters()
            .Where(card =>
                card.IsFaceup() &&
                card.IsDefense() &&
                card.Defense > iblee.Attack)
            .OrderBy(card => card.Defense)
            .FirstOrDefault();
        if (target != null)
            return target;

        return Enemy.GetMonsters()
            .Where(card =>
                card.IsAttack() &&
                card.Attack > iblee.Attack &&
                card.Attack - iblee.Attack < Bot.LifePoints)
            .OrderBy(card => card.Attack)
            .FirstOrDefault();
    }

    public bool has_altergeist_left()
    {
        return Bot.HasInDeck(
            CardId.Marionetter,
            CardId.Multifaker,
            CardId.Meluseek,
            CardId.Silquitous,
            CardId.Kunquery
        );
    }

    public bool EvenlyMatched_Repos()
    {
        if (EvenlyMatched_ready())
        {
            return (!Card.HasPosition(CardPosition.Attack));
        }
        return false;
    }

    private bool EvenlyMatchedToBattle()
    {
        if (!EvenlyMatched_ready())
            return false;

        if (Bot.GetFieldCount() == 0)
            return true;

        return Bot.GetMonsters().Any(card =>
            card.IsCode(CardId.Iblee) &&
            card.IsAttack());
    }

    public bool EvenlyMatched_activate()
    {
        if (!spell_trap_activate()) return false;

        int bot_count = Bot.GetFieldCount();
        if (Card.Location == CardLocation.Hand) bot_count += 1;
        int enemy_count = Enemy.GetFieldCount();
        if (enemy_count - bot_count < 2) return false;

        if (Card.Location == CardLocation.Hand) AI.SelectPlace(SelectSTPlace(Card, true));
        return true;
    }
}
