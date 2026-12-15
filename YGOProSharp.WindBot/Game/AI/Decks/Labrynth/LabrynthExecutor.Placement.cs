namespace WindBot.Game.AI.Decks;

public partial class LabrynthExecutor
{
    /// <summary>
    /// Select spell/trap's place randomly to avoid InfiniteImpermanence and so on.
    /// </summary>
    /// <param name="card">Card to set(default current card)</param>
    /// <param name="avoidImpermanence">Whether need to avoid InfiniteImpermanence</param>
    /// <param name="avoidList">Whether need to avoid set in this place</param>
    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null)
        => ChooseSpellTrapZone(card ?? Card, avoidImpermanence, avoidList);

    public bool SpellSetCheck()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        if (Card.IsCode(CardId.BigWelcomeLabrynth) && Bot.HasInSpellZone(Card.Id)) return false;
        if (Card.IsCode(CardId.TransactionRollback) && !Bot.HasInSpellZone(CardId.TransactionRollback))
        {
            // check enemy grave trap
            bool haveCopyTrap = false;
            if (Enemy.Graveyard.Any(card => card.IsCode(
                CardId.WelcomeLabrynth, CardId.BigWelcomeLabrynth, _CardId.InfiniteImpermanence, _CardId.DimensionalBarrier, CardId.DestructiveDarumaKarmaCannon,
                _CardId.CompulsoryEvacuationDevice, _CardId.BreakthroughSkill
            )))
            {
                haveCopyTrap = true;
            }

            if (!haveCopyTrap && !Bot.HasInHand(CardId.UnchainedSoulOfSharvara)) return false;
        }
        if (Card.IsCode(CardId.EscapeOfTheUnchained) && !Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeUnchained))) return false;

        // select place
        if (Card.IsTrap() || Card.HasType(CardType.QuickPlay))
        {
            List<int> avoidList = new List<int>();
            int setFornfiniteImpermanence = 0;
            for (int i = 0; i < 5; ++i)
            {
                if (Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFaceup() && Bot.SpellZone[4 - i] == null)
                {
                    avoidList.Add(4 - i);
                    setFornfiniteImpermanence += (int)System.Math.Pow(2, 4 - i);
                }
            }
            if (Bot.HasInHand(_CardId.InfiniteImpermanence))
            {
                if (Card.IsCode(_CardId.InfiniteImpermanence))
                {
                    AI.SelectPlace(setFornfiniteImpermanence);
                    return true;
                } else
                {
                    SelectSTPlace(Card, false, avoidList);
                    return true;
                }
            } else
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

    public bool SpellSetForCooClockCheck()
    {
        // set to destroy for Sharvara
        if (Card.IsCode(CardId.PotOfExtravagance, CardId.TransactionRollback, CardId.WelcomeLabrynth) && Bot.HasInHand(CardId.UnchainedSoulOfSharvara)
            && !activatedCardIdList.Contains(CardId.UnchainedSoulOfSharvara))
        {
            SelectSTPlace(Card, false);
            return true;
        }
        // set to activate by cooclock
        bool haveLabrynth = Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeLabrynth));
        if (!cooclockAffected || (haveLabrynth && Bot.HasInHand(CardId.LabrynthCooclock) && !activatedCardIdList.Contains(CardId.LabrynthCooclock))) return false;
        if (!Card.IsCode(CardId.BigWelcomeLabrynth, CardId.WelcomeLabrynth, _CardId.InfiniteImpermanence, _CardId.DimensionalBarrier)) return false;
        if (haveLabrynth)
        {
            SelectSTPlace(Card, true);
            return true;
        }
        if (!Card.IsCode(CardId.BigWelcomeLabrynth, CardId.WelcomeLabrynth)) return false;
        if (!summoned && Bot.Hand.Any(card => card.IsMonster() && card.Level <= 4 && card.HasSetcode(SetcodeLabrynth)))
        {
            SelectSTPlace(Card, true);
            return true;
        }

        return false;
    }
}
