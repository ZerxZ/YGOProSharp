namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public override bool OnSelectHand()
    {
        // go first
        return true;
    }

    public override void OnNewTurn()
    {
        Multifaker_ssfromhand = false;
        Multifaker_ssfromdeck = false;
        Marionetter_reborn = false;
        Hexstia_searched = false;
        Meluseek_searched = false;
        summoned = false;
        Silquitous_bounced = false;
        Silquitous_recycled = false;
        ss_other_monster = false;
        attacked_Meluseek.Clear();
        base.OnNewTurn();
    }

    public override void OnChaining(int player, ClientCard card)
    {
        if (card != null) base.OnChaining(player, card);
    }
}
