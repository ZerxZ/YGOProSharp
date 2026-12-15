namespace WindBot.Game.AI.Decks;

public partial class PhantasmExecutor
{
    private bool CardOfDemiseeff()
    {
        if (DefaultSpellWillBeNegated()) return false;
        AI.SelectPlace(Zones.z2);
        if (Card.Location == CardLocation.Hand)
        {
            if (Bot.Hand.Count <= 1 && Bot.GetSpellCountWithoutField() <= 3)
            {
                CardOfDemiseeff_used = true;
                return true;
            }
        }
        else
        {
            if (Bot.Hand.Count <= 1 && Bot.GetSpellCountWithoutField() <= 4)
            {
                CardOfDemiseeff_used = true;
                return true;
            }
        }
        return false;
    }

    private bool FossilDigeff()
    {
        if (DefaultSpellWillBeNegated()) return false;
        if (CardOfDemiseeff_used && summon_used) return false;
        return true;
    }

    private bool PotOfDualityeff()
    {
        if (!Bot.HasInHandOrInSpellZone(CardId.PacifisThePhantasmCity) &&
            !Bot.HasInHandOrInSpellZone(CardId.Metaverse))
        {
            if (Bot.HasInGraveyard(CardId.PacifisThePhantasmCity) && !Bot.HasInHandOrInSpellZone(CardId.SeaStealthAttack))
            {
                AI.SelectCard(
                    CardId.SeaStealthAttack,
                    CardId.PacifisThePhantasmCity,
                    CardId.Terraforming,
                    CardId.Metaverse,
                    CardId.CardOfDemise,
                    CardId.Scapegoat
                    );
            }
            else
            {
                AI.SelectCard(
                    CardId.PacifisThePhantasmCity,
                    CardId.Terraforming,
                    CardId.Metaverse,
                    CardId.CardOfDemise,
                    CardId.Scapegoat
                    );
            }

        }
        else if (!Bot.HasInHandOrInSpellZone(CardId.SeaStealthAttack))
        {
            AI.SelectCard(
                CardId.SeaStealthAttack,
                CardId.CardOfDemise,
                CardId.PotOfDesires,
                CardId.Scapegoat
                );
        }
        else
        {
            AI.SelectCard(
                CardId.CardOfDemise,
                CardId.PotOfDesires,
                CardId.Scapegoat
                );
        }
        return true;
    }

    private bool Terraformingeff()
    {
        if (DefaultSpellWillBeNegated()) return false;
        if (CardOfDemiseeff_used && Bot.HasInSpellZone(CardId.PacifisThePhantasmCity)) return false;
        return true;
    }

    private bool PacifisThePhantasmCityeff()
    {
        if (DefaultSpellWillBeNegated()) return false;
        if (Card.Location == CardLocation.Hand) return !Bot.HasInSpellZone(CardId.PacifisThePhantasmCity);

        var protection = Bot.GetSpells().FirstOrDefault(c => c.IsCode(CardId.SeaStealthAttack) && c.IsFaceup());
        if (protection != null && !SeaStealthAttackeff_used && Bot.GetMonsters().Any(c => c.HasAttribute(CardAttribute.Water))
            && (Util.IsChainTarget(Card) || Util.IsChainTarget(protection))) return false;

        AI.SelectPlace(Zones.z1 | Zones.z3);
        return true;
    }

    private bool MegalosmasherXsummon()
    {
        AI.SelectPlace(Zones.z1 | Zones.z3);
        summon_used = true;
        return true;
    }
}
