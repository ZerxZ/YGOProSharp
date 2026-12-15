namespace WindBot.Game.AI.Decks;

public partial class FamiliarPossessedExecutor
{
    public void SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false, List<int> avoid_list = null) =>
        ChooseSpellTrapZone(card ?? Card, avoid_Impermanence, avoid_list);
    public bool SpellNegatable(bool isCounter = false, ClientCard target = null) =>
        SpellOrTrapWillBeNegated(target ?? Card, isCounter);

    private bool MacroCosmoseff()
    {

        return (Duel.LastChainPlayer == 1 || Duel.LastSummonPlayer == 1 || Duel.Player == 0) && UniqueFaceupSpell();
    }

    private bool ImperialOrderfirst()
    {
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (lastChainCard == null || lastChainCard.IsCode(CardId.PotOfDesires))
            return false;
        return DefaultOnBecomeTarget() && lastChainCard.HasType(CardType.Spell);
    }

    private bool ImperialOrdereff()
    {
        if (Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(CardId.PotOfDesires))
            return false;
        if (Duel.LastChainPlayer == 1)
        {
            foreach (ClientCard check in Enemy.GetSpells())
            {
                if (Util.GetLastChainCard() == check)
                    return true;
            }
        }
        return false;
    }

    private bool PotOfDesireseff()
    {
        return Bot.Deck.Count > 14 && !DefaultSpellWillBeNegated();
    }

    // activate of PotofExtravagance
    public bool PotofExtravaganceActivate()
    {
        // won't activate if it'll be negate
        if (SpellNegatable()) return false;
        SelectSTPlace(Card, true);
        AI.SelectOption(1);
        return true;
    }

    private bool Crackdowneff()
    {
        if (Util.GetOneEnemyBetterThanMyBest(true, true) != null && Bot.UnderAttack)
            AI.SelectCard(Util.GetOneEnemyBetterThanMyBest(true, true));
        return Util.GetOneEnemyBetterThanMyBest(true, true) != null && Bot.UnderAttack;
    }

    private bool SkillDrainEffect()
    {
        return (Bot.LifePoints > 1000) && DefaultUniqueTrap();
    }

    private bool UnpossessedEffect()
    {
        AI.SelectCard(new List<int>() {
            CardId.Lyna,
            CardId.Hiita,
            CardId.Wynn,
            CardId.Eria,
            CardId.Aussa
        });
        return true;
    }
}
