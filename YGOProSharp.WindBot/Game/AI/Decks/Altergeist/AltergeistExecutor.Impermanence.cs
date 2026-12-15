namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool Impermanence_activate()
    {
        if (!Should_counter() || !spell_trap_activate()) return false;
        bool enableMultifaker = Duel.Player == 1 && Duel.Phase > DuelPhase.Main2 && Bot.HasInHand(CardId.Multifaker)
            && Multifaker_candeckss() && !Multifaker_ssfromhand;
        return TryCounterWithImpermanence(is_should_not_negate, proactive: enableMultifaker);
    }

}
