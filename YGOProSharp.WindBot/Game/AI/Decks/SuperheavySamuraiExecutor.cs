namespace WindBot.Game.AI.Decks;

[Deck("SuperheavySamurai", "AI_SuperheavySamurai")]
public partial class SuperheavySamuraiExecutor : DefaultExecutor
{
    public SuperheavySamuraiExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        AddExecutor(ExecutorType.Repos, MonsterRepos);
        AddExecutor(ExecutorType.Activate, CardId.PSYFramelordOmega, PSYFunction);
        AddExecutor(ExecutorType.Activate, CardId.IP, IPFunction);
        AddExecutor(ExecutorType.Activate, CardId.Sarutobi, SarutobiFunction);
        AddExecutor(ExecutorType.Activate, CardId.Unicorn, UnicornFunction);
        AddExecutor(ExecutorType.Activate, CardId.MaxxG, MaxxCFunction);
        AddExecutor(ExecutorType.Activate, CardId.JoyousSpring, DefaultAshBlossomAndJoyousSpring);
        AddExecutor(ExecutorType.Activate, CardId.SnowRabbit, DefaultGhostOgreAndSnowRabbit);
        AddExecutor(ExecutorType.Activate, CardId.EffectVeiler, DefaultBreakthroughSkill);
        AddExecutor(ExecutorType.Activate, CardId.LockBird, LockBirdFunction);
        AddExecutor(ExecutorType.Activate, CardId.PsyFramegearGamma, FunctionInHand);
        AddExecutor(ExecutorType.Activate, CardId.HauntedMansion, FunctionInHand);
        AddExecutor(ExecutorType.Activate, CardId.Masurawo, MasurawoFunction);
        AddExecutor(ExecutorType.Activate, CardId.Genius, GeniusFunction);

        //Motorbike's Effect
        AddExecutor(ExecutorType.Activate, CardId.Motorbike, MotorbikeFunction);

        //Scales's Effect
        AddExecutor(ExecutorType.SpSummon, CardId.Scales);
        AddExecutor(ExecutorType.Activate, CardId.Scales, ScalesFunction);

        //Synchron
        AddExecutor(ExecutorType.SpSummon, CardId.PSYFramelordOmega, PSYFramelordOmegaSynchronFunction);

        //Pendulum
        AddExecutor(ExecutorType.Activate, CardId.Wakaushi, WakaushiFunction);
        AddExecutor(ExecutorType.Activate, CardId.Wakaushi, WakaushiEffectFunction);
        AddExecutor(ExecutorType.Activate, CardId.Benkei, BenkeiFunction);
        AddExecutor(ExecutorType.Activate, CardId.Benkei, BenkeiEffectFunction);

        //Normal Summon & Effect
        AddExecutor(ExecutorType.Summon, CardId.Soulpiercer, NormalSummonFunction);
        AddExecutor(ExecutorType.Activate, CardId.Soulpiercer, SoulpiercerFunction);

        AddExecutor(ExecutorType.Summon, CardId.Wagon, NormalSummonFunction);
        AddExecutor(ExecutorType.Activate, CardId.Wagon, WagonFunction);

        AddExecutor(ExecutorType.Summon, CardId.Booster, BoosterNormalSummonFunction);
        AddExecutor(ExecutorType.Summon, CardId.Scales, ScalesNormalSummonFunction);

        //boost & Gear
        AddExecutor(ExecutorType.Activate, CardId.Booster, BoosterEquipFunction);
        AddExecutor(ExecutorType.Activate, CardId.Booster, BoosterFunction);
        AddExecutor(ExecutorType.SpSummon, CardId.GearGigant, GearGigantXyzFunction);
        AddExecutor(ExecutorType.Activate, CardId.GearGigant, GearGigantFunction);

        //equip Soulpiercer
        AddExecutor(ExecutorType.Activate, CardId.Soulpiercer, SoulpiercerEquipFunction);

        //Link Scarecrow
        AddExecutor(ExecutorType.SpSummon, CardId.Scarecrow, ScarecrowLinkFunction);
        AddExecutor(ExecutorType.Activate, CardId.Scarecrow, ScarecrowFunction);
        AddExecutor(ExecutorType.SpSummon, CardId.Scarecrow, ScarecrowLinkFunction2);

        //Synchron
        AddExecutor(ExecutorType.SpSummon, CardId.ASStardustDragon, ASStardustDragonSynchronFunction);

        //Effect After Synchron
        AddExecutor(ExecutorType.Activate, CardId.SavageDragon, SavageDragonFunction);
        AddExecutor(ExecutorType.Activate, CardId.ASStardustDragon, ASStardustDragonFunction);

        //Wakaushi's Effect After Synchron
        AddExecutor(ExecutorType.Activate, CardId.Wakaushi, WakaushiReturnPFunction);

        //Synchron
        AddExecutor(ExecutorType.SpSummon, CardId.Fleur, FleurSynchronFunction);
        AddExecutor(ExecutorType.Activate, CardId.Fleur, FleurFunction);

        //equip Soulpeacemaker
        AddExecutor(ExecutorType.Activate, CardId.Soulpeacemaker, SoulpeacemakerEquipFunction);
        AddExecutor(ExecutorType.Activate, CardId.Soulpeacemaker, SoulpeacemakerFunction);

        //Link
        AddExecutor(ExecutorType.SpSummon, CardId.Genius, GeniusLinkFunction);

        AddExecutor(ExecutorType.SpSummon, Psummon);

        //Link
        AddExecutor(ExecutorType.SpSummon, CardId.Elf, ElfLinkFunction);
        AddExecutor(ExecutorType.Activate, CardId.Elf, ElfFunction);

        AddExecutor(ExecutorType.Activate, CardId.Motorbike, MotorbikeFunction);

        //Synchron
        AddExecutor(ExecutorType.SpSummon, CardId.SavageDragon, SavageDragonSynchronFunction);

        //Link
        AddExecutor(ExecutorType.SpSummon, CardId.IP, IPLinkFunction);

        //Regulus's Effect
        AddExecutor(ExecutorType.Activate, CardId.Regulus, RegulusFunction);

        //booster
        AddExecutor(ExecutorType.Activate, CardId.Booster, BoosterEquipFunction2);
        AddExecutor(ExecutorType.Activate, CardId.Booster, BoosterFunction);
        AddExecutor(ExecutorType.Activate, CardId.Booster, BoosterEquipFunction3);
        AddExecutor(ExecutorType.Activate, CardId.Booster, BoosterFunction);

        //Synchron
        AddExecutor(ExecutorType.SpSummon, CardId.Masurawo, MasurawoSynchronFunction);
        AddExecutor(ExecutorType.SpSummon, CardId.Sarutobi, DeSynchronFunction);

        //equip Soulhorns
        AddExecutor(ExecutorType.Activate, CardId.Soulhorns, SoulhornsEquipFunction);

    }
}
