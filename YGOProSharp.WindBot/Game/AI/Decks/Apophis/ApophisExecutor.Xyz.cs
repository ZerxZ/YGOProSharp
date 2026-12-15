namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public bool SuperdreadnoughtRailCannonJuggernautLiebeActivate()
    {
        if (CheckWhetherNegated()) return false;
        return true;
    }

    public bool SuperdreadnoughtRailCannonJuggernautLiebeSpSummon()
    {
        if (!SuperdreadnoughtRailCannonJuggernautLiebeSpSummonCheck()) return false;
        return true;
    }

    public bool SuperdreadnoughtRailCannonJuggernautLiebeSpSummonCheck()
    {
        int enemyPower = Util.GetBestPower(Enemy);
        int botPower = GetBotBestPower(true);
        if (botPower < enemyPower)
        {
            int currentAttack = 4000;
            if (!CheckWhetherNegated(true, true, CardType.Monster) && CheckWhetherCanActivateMonsterEffect(CardAttribute.Earth) && !lodeSpSummonEffectResolved)
            {
                currentAttack += 2000;
            }
            if (currentAttack >= enemyPower)
            {
                return true;
            }
        }
        return false;
    }

    public bool SuperdreadnoughtRailCannonFlyingLauncherActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.SuperdreadnoughtRailCannonFlyingLauncher, 2))
        {
            List<ClientCard> targetList = GetNormalEnemySpellTargetList(true, false, CardType.Monster);
            if (targetList.Count() > 0)
            {
                return true;
            }
        }
        return false;
    }

    public bool SuperdreadnoughtRailCannonFlyingLauncherSpSummon()
    {
        bool hasLiebeInExtra = Bot.ExtraDeck.Any(c => c.IsCode(CardId.SuperdreadnoughtRailCannonJuggernautLiebe));
        int enemyPower = Util.GetBestPower(Enemy);
        int botPower = GetBotBestPower(true);
        bool needSummonLiebe = SuperdreadnoughtRailCannonJuggernautLiebeSpSummonCheck();

        if ((hasLiebeInExtra && needSummonLiebe)
            || (!hasLiebeInExtra && botPower < enemyPower && enemyPower <= 3800)
            || (CheckWhetherCanActivateMonsterEffect(CardAttribute.Earth)
                && !CheckWhetherNegated(true, true, CardType.Monster)
                && !lodeSpSummonEffectResolved
                && GetNormalEnemySpellTargetList(true, false, CardType.Monster).Count() > 0))
        {
            return true;
        }
        return false;
    }

    public bool EvilswarmExcitonKnightSummon()
    {
        if (CheckWhetherNegated(true, true, CardType.Monster) || !CheckWhetherCanActivateMonsterEffect(CardAttribute.Light)) return false;
        int selfCount = Bot.GetMonsterCount() + Bot.GetSpellCount() + Bot.GetHandCount();
        int oppoCount = Enemy.GetMonsterCount() + Enemy.GetSpellCount() + Enemy.GetHandCount();
        return (selfCount - 1 < oppoCount) && DefaultEvilswarmExcitonKnightEffect();
    }
}
