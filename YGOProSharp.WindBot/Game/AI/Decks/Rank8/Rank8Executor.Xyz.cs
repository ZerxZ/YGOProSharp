namespace WindBot.Game.AI.Decks;

internal partial class Rank8Executor
{
    private List<ClientCard> GetRank8Materials()
    {
        return Bot.GetMonsters()
            .Where(m => m.IsFaceup()
                && m.Level == 8
                && !m.HasType(CardType.Xyz)
                && (!m.IsCode(CardId.ThunderDragonColossus) || m.IsDisabled()))
            .OrderBy(m => m.IsCode(CardId.QebehsenuefProtectionOfHorus) ? 0
                : m.IsCode(CardId.ImsetyGloryOfHorus) ? 1 : 2)
            .ThenBy(m => m.Attack)
            .ToList();
    }

    private bool SelectRank8Materials()
    {
        List<ClientCard> materials = GetRank8Materials();
        if (materials.Count < 2)
            return false;

        AI.SelectMaterials(materials.Take(2).ToList());
        return true;
    }

    private bool MinervaSummon() => Util.IsTurn1OrMain2() && SelectRank4Materials(reserveAleister: false);

    private bool SelectRank4Materials(bool reserveAleister)
    {
        var materials = Bot.GetMonsters()
            .Where(c => c.IsFaceup() && c.Level == 4 && !c.HasType(CardType.Xyz))
            .OrderBy(c => reserveAleister && c.IsCode(CardId.AleisterTheInvoker))
            .ThenBy(c => c.Attack)
            .Take(2)
            .ToList();
        if (materials.Count < 2) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool MinervaEffect()
    {
        return !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool Number38Summon()
    {
        if (!Util.IsTurn1OrMain2()) return false;
        return SelectRank8Materials();
    }

    private bool Number38Effect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;

        if (ActivateDescription == Util.GetStringId(CardId.Number38HopeHarbingerDragonTitanicGalaxy, 0))
            return Duel.LastChainPlayer == 1;

        return true;
    }

    private bool GarunixSummon()
    {
        if (Enemy.GetMonsterCount() < 2) return false;

        int remainingOwnMonsters = Bot.GetMonsterCount() - 2;
        if (remainingOwnMonsters >= Enemy.GetMonsterCount())
            return false;
        return SelectRank8Materials();
    }

    private bool GarunixEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;

        if (ActivateDescription == Util.GetStringId(CardId.GarunixEternityHyangOfTheFireKings, 0)
            || (ActivateDescription == -1 && Card.Location == CardLocation.MonsterZone))
            return Enemy.GetMonsterCount() > 0;

        if (ActivateDescription == Util.GetStringId(CardId.GarunixEternityHyangOfTheFireKings, 2)
            || (ActivateDescription == -1 && Card.Location != CardLocation.MonsterZone))
            return true;

        if (ActivateDescription != Util.GetStringId(CardId.GarunixEternityHyangOfTheFireKings, 1)
            || !Card.HasXyzMaterial())
            return false;

        ClientCard target = Util.GetProblematicEnemyCard(0, true);
        if (target == null || target.Location != CardLocation.SpellZone)
            target = Enemy.GetSpells().FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool DingirsuSummon()
    {
        if (Util.GetProblematicEnemyCard() == null && !Util.IsTurn1OrMain2()) return false;
        return SelectRank8Materials();
    }

    private bool DingirsuEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == 96)
            return true;

        ClientCard target = Util.GetProblematicEnemyCard()
            ?? Util.GetBestEnemyMonster(true)
            ?? Enemy.GetSpells().FirstOrDefault();
        if (target != null)
        {
            AI.SelectOption(0);
            AI.SelectCard(target);
            return true;
        }

        ClientCard material = Bot.Banished.FirstOrDefault(c => c.IsFaceup()
            && c.HasRace(CardRace.Machine)
            && c.HasType(CardType.Monster));
        if (material == null)
            return false;

        // 只有吸收素材这一项可选时，它仍是选项列表中的第 0 项。
        AI.SelectOption(0);
        AI.SelectCard(material);
        return true;
    }

    private bool ZombieVampireSummon()
    {
        if (_zombieVampireEffectUsed || Bot.HasInMonstersZone(CardId.TheZombieVampire))
            return false;
        if (!Util.IsTurn1OrMain2() || Util.GetProblematicEnemyCard() != null)
            return false;
        return SelectRank8Materials();
    }

    private bool ZombieVampireEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        _zombieVampireEffectUsed = true;
        return true;
    }

    private bool Number39UtopiaSummon() =>
        DefaultNumberS39UtopiaTheLightningSummon() && SelectRank4Materials(reserveAleister: true);

    private bool ZeusSummon()
    {
        if (!ShouldUseZeusBoardWipe())
            return false;

        ClientCard material = Bot.GetMonsters()
            .Where(c => c.IsFaceup()
                && c.HasType(CardType.Xyz)
                && c.HasXyzMaterial())
            .OrderByDescending(c => c.Overlays.Count)
            .ThenBy(c => c.Attack)
            .FirstOrDefault();
        if (material == null)
            return false;

        AI.SelectMaterials(new List<ClientCard> { material });
        return true;
    }

    private bool ShouldUseZeusBoardWipe()
    {
        int enemyCards = Enemy.GetMonsterCount() + Enemy.GetSpellCount();
        int ownCardsLost = Math.Max(0, Bot.GetMonsterCount() + Bot.GetSpellCount() - 1);
        return enemyCards > ownCardsLost
            || Util.GetProblematicEnemyCard() != null;
    }

    private bool ZeusEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;

        if (ActivateDescription == -1
            || ActivateDescription == Util.GetStringId(CardId.DivineArsenalAAZEUSSkyThunder, 2))
        {
            AI.SelectCard(
                CardId.ArtemisTheMagistusMoonMaiden,
                CardId.MinervaTheExaltedLightsworn,
                CardId.Number39Utopia,
                CardId.NumberS39UtopiaTheLightning,
                CardId.TheZombieVampire);
            return true;
        }

        return ActivateDescription == Util.GetStringId(CardId.DivineArsenalAAZEUSSkyThunder, 1)
            && (ShouldUseZeusBoardWipe()
                || Util.IsChainTarget(Card));
    }
}
