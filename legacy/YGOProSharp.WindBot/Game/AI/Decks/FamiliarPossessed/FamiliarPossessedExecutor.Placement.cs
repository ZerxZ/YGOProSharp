namespace WindBot.Game.AI.Decks;

public partial class FamiliarPossessedExecutor
{
    private bool SpellSet()
    {
        if (Card.IsCode(CardId.MacroCosmos) && Bot.HasInSpellZone(CardId.MacroCosmos)) return false;
        if (Card.IsCode(CardId.Unpossessed) && Bot.HasInSpellZone(CardId.Unpossessed)) return false;
        if (Card.IsCode(CardId.Crackdown) && Bot.HasInSpellZone(CardId.Crackdown)) return false;
        if (Card.IsCode(CardId.SkillDrain) && Bot.HasInSpellZone(CardId.SkillDrain)) return false;
        if (Card.IsCode(CardId.Mistake) && Bot.HasInSpellZone(CardId.Mistake)) return false;
        if (Card.IsCode(CardId.Scapegoat))
            return true;
        if (Card.HasType(CardType.Trap))
            return Bot.GetSpellCountWithoutField() < 4;
        return false;
    }

    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders) =>
        attackers.FirstOrDefault(c => c.IsCode(CardId.BirrelswordDragon, CardId.BorreloadDragon));

    public override bool OnSelectHand()
    {
        return true;
    }
}
