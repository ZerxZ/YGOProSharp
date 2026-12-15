namespace WindBot.Game.AI.Decks;

public partial class PhantasmExecutor
{
    private bool ProtectWithSeaStealth()
    {
        AI.SelectCard(CardId.MegalosmasherX);
        SeaStealthAttackeff_used = true;
        return true;
    }

    private bool ActivateSeaStealth()
    {
        const int field = CardId.PacifisThePhantasmCity;
        if (!Bot.HasInHandOrInSpellZoneOrInGraveyard(field) || !UniqueFaceupSpell()) return false;
        if (Bot.HasInSpellZone(field))
        {
            AI.SelectYesNo(false);
            return true;
        }

        var target = Bot.Graveyard.Concat(Bot.Hand).FirstOrDefault(c => c.IsCode(field));
        if (target == null) return false;
        AI.SelectYesNo(true);
        AI.SelectCard(target);
        return true;
    }

    private bool SeaStealthAttackeff()
    {
        if (DefaultOnBecomeTarget()) return ProtectWithSeaStealth();
        if (Card.IsFacedown()) return ActivateSeaStealth();
        if (!Card.IsFaceup()) return false;

        var field = Bot.GetSpells().FirstOrDefault(c => c.IsCode(CardId.PacifisThePhantasmCity));
        if (field != null && Util.IsChainTarget(field))
        {
            SeaStealthAttackeff_used = true;
            return true;
        }
        var last = Util.GetLastChainCard();
        if (last == null) return false;
        return (last.IsCode(CardId.BrandishSkillAfterburner)
            || last.IsCode(CardId.BrandishSkillJammingWave) && Enemy.GetGraveyardSpells().Count >= 3)
            && ProtectWithSeaStealth();
    }
}
