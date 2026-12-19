namespace WindBot.Game.AI.Decks;

[Deck("Horus", "AI_Horus", "Easy")]
public class HorusExecutor : DefaultExecutor
{
    public class CardId
    {
        public const int AlexandriteDragon = 43096270;
        public const int LusterDragon = 11091375;
        public const int WhiteNightDragon = 79473793;
        public const int HorusTheBlackFlameDragonLv8 = 48229808;
        public const int HorusTheBlackFlameDragonLv6 = 11224103;
        public const int CyberDragon = 70095154;
        public const int AxeDragonute = 84914462;
        public const int DodgerDragon = 47013502;
        public const int GolemDragon = 9666558;
        public const int Raigeki = 12580477;
        public const int HammerShot = 26412047;
        public const int DarkHole = 53129443;
        public const int Fissure = 66788016;
        public const int StampingDestruction = 81385346;
        public const int FoolishBurial = 81439173;
        public const int MonsterReborn = 83764718;
        public const int MysticalSpaceTyphoon = 5318639;
        public const int BellowOfTheSilverDragon = 80600103;
        public const int Mountain = 50913601;
        public const int DragonsRebirth = 20638610;
        public const int MirrorForce = 44095762;
        public const int DimensionalPrison = 70342110;
    }

    public HorusExecutor(GameAI ai, Duel duel) : base(ai, duel)
    {
        AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);

        AddExecutor(ExecutorType.Activate, CardId.HorusTheBlackFlameDragonLv6);
        AddExecutor(ExecutorType.Activate, CardId.StampingDestruction, DefaultMysticalSpaceTyphoon);
        AddExecutor(ExecutorType.Activate, CardId.MysticalSpaceTyphoon, DefaultMysticalSpaceTyphoon);
        AddExecutor(ExecutorType.Activate, CardId.FoolishBurial, FoolishBurial);
        AddExecutor(ExecutorType.Activate, CardId.Mountain, DefaultField);
        AddExecutor(ExecutorType.Activate, CardId.DarkHole, DefaultDarkHole);

        AddExecutor(ExecutorType.SpSummon, CardId.CyberDragon);

        AddExecutor(ExecutorType.Activate, CardId.Raigeki, DefaultRaigeki);
        AddExecutor(ExecutorType.Activate, CardId.HammerShot, DefaultHammerShot);
        AddExecutor(ExecutorType.Activate, CardId.Fissure);

        AddExecutor(ExecutorType.Activate, CardId.BellowOfTheSilverDragon, BellowOfTheSilverDragon);
        AddExecutor(ExecutorType.Activate, CardId.MonsterReborn, MonsterReborn);

        AddExecutor(ExecutorType.Summon, CardId.WhiteNightDragon, WhiteNightDragon);
        AddExecutor(ExecutorType.Summon, CardId.HorusTheBlackFlameDragonLv6, DefaultMonsterSummon);
        AddExecutor(ExecutorType.Summon, CardId.AlexandriteDragon);
        AddExecutor(ExecutorType.SummonOrSet, CardId.AxeDragonute);
        AddExecutor(ExecutorType.SummonOrSet, CardId.DodgerDragon);
        AddExecutor(ExecutorType.MonsterSet, CardId.GolemDragon);
        AddExecutor(ExecutorType.SummonOrSet, CardId.LusterDragon);

        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);

        AddExecutor(ExecutorType.Activate, CardId.HorusTheBlackFlameDragonLv8, HorusTheBlackFlameDragonLv8);
        AddExecutor(ExecutorType.Activate, CardId.MirrorForce, DefaultTrap);
        AddExecutor(ExecutorType.Activate, CardId.DimensionalPrison, DefaultTrap);
        AddExecutor(ExecutorType.Activate, CardId.DragonsRebirth, DragonsRebirth);
    }

    private bool FoolishBurial()
    {
        if (Bot.HasInHandOrInGraveyard(CardId.WhiteNightDragon)) return false;
        if (Bot.Banished.Count(card => card.IsCode(CardId.WhiteNightDragon)) >= 2) return false;
        AI.SelectCard(CardId.WhiteNightDragon);
        return true;
    }

    private bool BellowOfTheSilverDragon()
    {
        if (Duel.Player == 0 && Duel.Phase is DuelPhase.Draw or DuelPhase.Standby) return false;
        if (Duel.Player == 1 && Duel.Phase == DuelPhase.End) return false;
        return ReviveStrongest(Bot.GetGraveyardMonsters().Where(card =>
            card.HasType(CardType.Normal) && card.HasRace(CardRace.Dragon)));
    }

    private bool MonsterReborn() =>
        ReviveStrongest(Bot.GetGraveyardMonsters().Concat(Enemy.GetGraveyardMonsters()));

    private bool ReviveStrongest(IEnumerable<ClientCard> candidates)
    {
        var target = candidates.Where(card => card.Attack >= 1000 && card.IsCanRevive())
            .MaxBy(card => card.Attack);
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool WhiteNightDragon()
    {
        // 有可战破的目标时优先召唤 LV6，为升级做准备。
        if (Enemy.GetMonsterCount() > 0 && !Util.IsAllEnemyBetterThanValue(2299, false)
            && Duel.MainPhase.SummonableCards.Any(card => card.IsCode(CardId.HorusTheBlackFlameDragonLv6)))
            return false;
        return DefaultMonsterSummon();
    }

    private bool HorusTheBlackFlameDragonLv8()
    {
        return Duel.LastChainPlayer == 1;
    }

    private bool DragonsRebirth()
    {
        var tribute = Bot.GetFaceupMonsters()
            .Where(card => card.Attack <= 2000 && card.HasRace(CardRace.Dragon))
            .MinBy(card => card.Attack);
        if (tribute == null) return false;
        var summon = Bot.Hand.Concat(Bot.Graveyard)
            .Where(card => card.Attack >= 2300 && card.HasRace(CardRace.Dragon)
                && !card.IsCode(CardId.HorusTheBlackFlameDragonLv8))
            .MaxBy(card => card.Attack);
        if (summon == null) return false;
        AI.SelectCard(tribute);
        AI.SelectNextCard(summon);
        return true;
    }
}
