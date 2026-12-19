namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // power fix
    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (!MadameVerreGainedATK && Bot.HasInMonstersZone(CardId.MadameVerre, true, false, true) && attacker.HasSetcode(Witchcraft_setcode))
            {
                attacker.RealPower += CheckPlusAttackforMadameVerre();
            }
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    /// <summary>
    /// Check how many attack MadameVerre can provide
    /// </summary>
    /// <param name="ignore_activated">whether ignore the activate of MadameVerre</param>
    /// <param name="check_recycle">check prerecycle spells in grave</param>
    /// <param name="force">force check whether have MadameVerre</param>
    public int CheckPlusAttackforMadameVerre(bool ignore_activated = false, bool check_recycle = false, bool force = false)
    {
        // not MadameVerre on field
        if (!force && Bot.MonsterZone.GetFirstMatchingCard(card => card.Id == CardId.MadameVerre && !card.IsDisabled()) == null) return 0;
        if (!ignore_activated && MadameVerreGainedATK) return 0;

        HashSet<int> spells_id = new HashSet<int>();
        foreach (ClientCard card in Bot.Hand)
        {
            if (card.IsSpell())
            {
                spells_id.Add(card.Id);
            }
        }
        if (check_recycle && Bot.MonsterZone.GetFirstMatchingCard(card => card.IsFaceup() && card.HasSetcode(Witchcraft_setcode)) != null)
        {
            List<int> spell_checklist = new List<int> { CardId.Holiday, CardId.Creation, CardId.Draping, CardId.Unveiling, CardId.Collaboration };
            foreach (int cardid in spell_checklist)
            {
                if (Bot.HasInGraveyard(cardid) && !ActivatedCards.Contains(cardid))
                {
                    spells_id.Add(cardid);
                }
            }
        }
        int max_hand = spells_id.Count() >= 6 ? 6 : spells_id.Count();
        return max_hand * 1000;

    }

    // use for repos
    public bool MonsterRepos()
    {
        int self_attack = Card.Attack + 1;
        int extra_attack = CheckPlusAttackforMadameVerre(true, true);
        Logger.DebugWriteLine("self_attack of " + (Card.Name ?? "X") + ": " + self_attack.ToString());
        if (Card.HasSetcode(Witchcraft_setcode))
        {
            self_attack += extra_attack;
        }

        if (Card.IsFaceup() && Card.IsDefense() && self_attack <= 1)
            return false;

        int best_attack = 0;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            int attack = card.Attack;
            if (card.HasSetcode(Witchcraft_setcode))
            {
                attack += extra_attack;
            }
            if (attack >= best_attack)
            {
                best_attack = attack;
            }
        }

        bool enemyBetter = Util.IsAllEnemyBetterThanValue(best_attack, true);

        if (Card.IsAttack() && enemyBetter)
            return true;
        if (Card.IsDefense() && !enemyBetter && self_attack >= Card.Defense)
            return true;
        return false;
    }
}
