namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    /// <summary>
    /// Original level used by Helldive Bomber damage (script GetOriginalLevel). Xyz/Link contribute 0.
    /// </summary>
    public int BomberDestroyLevel(ClientCard card)
    {
        if (card == null || !card.IsFaceup()) return 0;
        if (card.HasType(CardType.Xyz | CardType.Link)) return 0;
        if (card.Data != null && card.Data.Level > 0) return card.Data.Level;
        return card.Level > 0 ? card.Level : 0;
    }

    /// <summary>
    /// Green Field makes our Sequence 2 monster cannot be destroyed by bomber.
    /// </summary>
    public bool BomberEffectWouldDestroy(ClientCard card)
    {
        if (card == null || !card.IsFaceup()) return false;
        if (card.Controller == 0 && card.Sequence == 2 && Bot.HasInSpellZone(CardId.GreenField, true, true))
            return false;
        return true;
    }

    public int EstimateBomberDamage(IList<ClientCard> leaving = null, bool includeBomber = false)
    {
        int levelSum = 0;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card == null) continue;
            if (leaving != null && leaving.Contains(card)) continue;
            if (!BomberEffectWouldDestroy(card)) continue;
            levelSum += BomberDestroyLevel(card);
        }
        foreach (ClientCard card in Enemy.GetMonsters())
        {
            if (card == null) continue;
            if (leaving != null && leaving.Contains(card)) continue;
            if (!BomberEffectWouldDestroy(card)) continue;
            levelSum += BomberDestroyLevel(card);
        }
        if (includeBomber)
        {
            NamedCard bomber = CardDatabase.Get(CardId.HelldiveBomber);
            levelSum += bomber != null && bomber.Level > 0 ? bomber.Level : 7;
        }
        return levelSum * 200;
    }

    /// <summary>
    /// Skip Battle to Main 2 when Bomber ① would reduce enemy LP to 0.
    /// Gate resolved: non-Jail cannot attack, skip if lethal. Gate not resolved (or negated):
    /// skip only if the opponent still has a monster to convert into Bomber damage.
    /// </summary>
    public bool ShouldSkipBattleForBomber()
    {
        if (!HelldiveBomberDestroyEffectCanApply()) return false;
        foreach (ClientCard monster in Enemy.GetMonsters())
        {
            if (monster == null || monster.Data == null || !monster.IsFaceup()) continue;
            if (monster.IsFloodgate())
                return false;
        }

        int dmg;
        bool bomberOnField = Bot.GetMonsters().Any(c => c != null && c.IsFaceup()
            && c.IsCode(CardId.HelldiveBomber) && !c.IsDisabled());
        if (bomberOnField)
            dmg = EstimateBomberDamage();
        else if (HasChickenAndLevel6OnField() && Bot.HasInExtra(CardId.HelldiveBomber))
        {
            List<ClientCard> mats = FindSynchroMaterials(7, true);
            if (mats == null) return false;
            dmg = EstimateBomberDamage(mats, true);
        }
        else
            return false;

        if (dmg < Enemy.LifePoints) return false;
        if (jailGateResolvedThisTurn) return true;
        return Enemy.GetMonsterCount() > 0;
    }

    /// <summary>
    /// Helldive Bomber ① is once per turn. Skill Drain / Number 41 in Defense would stop it.
    /// </summary>
    public bool HelldiveBomberDestroyEffectCanApply()
    {
        if (activatedCardIdList.Contains(CardId.HelldiveBomber)) return false;
        if (ElvenotesSynchroSecondWouldBeNegatedOnSummon(CardId.HelldiveBomber)) return false;
        return true;
    }

    public bool ShouldDeferSynchroForHelldiveBomber()
    {
        if (Duel.Turn == 1) return false;
        if (!HelldiveBomberDestroyEffectCanApply()) return false;
        if (!Bot.HasInExtra(CardId.HelldiveBomber)) return false;
        if (Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.IsCode(CardId.HelldiveBomber) && !c.IsDisabled()))
            return false;
        List<ClientCard> mats = FindSynchroMaterials(7, true);
        if (mats == null) return false;
        return EstimateBomberDamage(mats, true) > Enemy.LifePoints;
    }

    public bool JailGateCannotRemove()
    {
        return BanishRedirectPrevented();
    }

    public bool JailGateGyBanishReady()
    {
        if (activatedCardIdList.Contains(CardId.JailGodGate + 1)) return false;
        if (!Bot.HasInGraveyard(CardId.JailGodGate)) return false;
        if (JailGateCannotRemove()) return false;
        return true;
    }

    public bool EnemyMonsterAcceptsJailGateBanish(ClientCard defender)
    {
        if (defender == null || !defender.IsMonster()) return false;
        if (defender.HasType(CardType.Token)) return false;
        if (JailGateCannotRemove()) return false;
        return true;
    }

    public ClientCard PickJailGateBanishTarget(IList<ClientCard> defenders)
    {
        if (defenders == null) return null;
        ClientCard best = null;
        int bestPower = -1;
        foreach (ClientCard defender in defenders)
        {
            if (!EnemyMonsterAcceptsJailGateBanish(defender)) continue;
            int power = defender.GetDefensePower();
            if (best == null || power > bestPower)
            {
                best = defender;
                bestPower = power;
            }
        }
        return best;
    }
}
