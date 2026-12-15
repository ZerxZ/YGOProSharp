namespace WindBot.Game.AI.Decks;

[Deck("Labrynth", "AI_Labrynth")]
public partial class LabrynthExecutor : DefaultExecutor
{
    public LabrynthExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // 注册顺序决定同一询问的行动优先级，具体规则在同名目录中按效果分组。
        // startup effect/triggered chain
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC,                          MaxxCActivate);
        AddExecutor(ExecutorType.Activate, CardId.PotOfExtravagance,               PotOfExtravaganceActivate);
        AddExecutor(ExecutorType.Repos, CardId.LovelyLabrynthOfTheSilverCastle, ReposForLabrynth);
        AddExecutor(ExecutorType.Activate, CardId.ChaosAngel,                      ChaosAngelActivate);
        AddExecutor(ExecutorType.Activate, CardId.LovelyLabrynthOfTheSilverCastle, LovelyLabrynthOfTheSilverCastleActivate);
        AddExecutor(ExecutorType.Activate, CardId.RelinquishedAnima,               RelinquishedAnimaActivate);
        AddExecutor(ExecutorType.Activate, CardId.AriannaTheLabrynthServant,       AriannaTheLabrynthServantActivate);
        AddExecutor(ExecutorType.Activate, CardId.ArianeTheLabrynthServant,        ArianeTheLabrynthServantActivate);
        AddExecutor(ExecutorType.Activate, CardId.LabrynthChandraglier,            RecycleActivate);
        AddExecutor(ExecutorType.Activate, CardId.LabrynthStovieTorbie,            RecycleActivate);
        AddExecutor(ExecutorType.Activate, CardId.LabrynthCooclock,                RecycleActivate);
        AddExecutor(ExecutorType.Activate, CardId.UnchainedSoulLordOfYama,         UnchainedSoulLordOfYamaActivate);
        AddExecutor(ExecutorType.Activate, CardId.WelcomeLabrynth,                 RecycleActivate);
        AddExecutor(ExecutorType.Activate, CardId.SuperStarslayerTYPHON,           SuperStarslayerTYPHONActivate);
        AddExecutor(ExecutorType.Activate, CardId.UnchainedAbomination,            UnchainedAbominationActivate);

        // repos
        AddExecutor(ExecutorType.Repos, CardId.ArianeTheLabrynthServant,        ReposForLabrynth);
        AddExecutor(ExecutorType.Repos, CardId.AriannaTheLabrynthServant,       ReposForLabrynth);

        // negate/chain
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom,                   AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, CardId.LadyLabrynthOfTheSilverCastle, LadyLabrynthOfTheSilverCastleFieldActivate);
        AddExecutor(ExecutorType.Activate, CardId.AriasTheLabrynthButler,        RecycleActivate);
        AddExecutor(ExecutorType.Activate, CardId.SPLittleKnight,                SPLittleKnightActivate);
        AddExecutor(ExecutorType.Activate, _CardId.DimensionalBarrier,           DimensionalBarrierActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence,         InfiniteImpermanenceActivate);

        AddExecutor(ExecutorType.Activate, CardId.MuckrakerFromTheUnderworld,   MuckrakerFromTheUnderworldActivate);
        AddExecutor(ExecutorType.Activate, CardId.UnchainedSoulOfRage,          UnchainedSoulOfRageActivate);
        AddExecutor(ExecutorType.Activate, CardId.TransactionRollback,          TransactionRollbackActivate);
        AddExecutor(ExecutorType.Activate, CardId.DestructiveDarumaKarmaCannon, DestructiveDarumaKarmaCannonActivate);
        AddExecutor(ExecutorType.Activate, CardId.EscapeOfTheUnchained,         EscapeOfTheUnchainedActivate);

        // sp summon
        AddExecutor(ExecutorType.Activate, CardId.LadyLabrynthOfTheSilverCastle, LadyLabrynthOfTheSilverCastleHandActivate);
        AddExecutor(ExecutorType.Activate, CardId.BigWelcomeLabrynth,            BigWelcomeLabrynthBecomeTargetActivate);
        AddExecutor(ExecutorType.Activate, CardId.WelcomeLabrynth,               WelcomeLabrynthActivate);
        AddExecutor(ExecutorType.Activate, CardId.BigWelcomeLabrynth,            BigWelcomeLabrynthActivate);

        // clock
        AddExecutor(ExecutorType.Activate, CardId.AriasTheLabrynthButler, AriasTheLabrynthButlerActivate);
        AddExecutor(ExecutorType.Activate, CardId.LabrynthCooclock,       LabrynthCooclockActivate);
        AddExecutor(ExecutorType.Activate, CardId.BigWelcomeLabrynth,     BigWelcomeLabrynthGraveActivate);
        AddExecutor(ExecutorType.Activate, CardId.UnchainedSoulOfAnguish, UnchainedSoulOfAnguishActivate);

        // summon step
        AddExecutor(ExecutorType.SpellSet, SpellSetForCooClockCheck);
        AddExecutor(ExecutorType.Summon,   CardId.ArianeTheLabrynthServant,  ArianeTheLabrynthServantForRollbackSummon);
        AddExecutor(ExecutorType.Summon,   CardId.AriannaTheLabrynthServant, AriannaTheLabrynthServantSummon);
        AddExecutor(ExecutorType.Summon,   CardId.ArianeTheLabrynthServant,  ArianeTheLabrynthServantSummon);
        AddExecutor(ExecutorType.Summon,   LabrynthForCooClockSummon);
        AddExecutor(ExecutorType.Summon,   ForLinkSummon);
        AddExecutor(ExecutorType.Summon,   ForSynchroSummon);
        AddExecutor(ExecutorType.Summon,   CardId.LabrynthCooclock,          ForAnimaSummon);

        // furniture set
        AddExecutor(ExecutorType.Activate, CardId.LabrynthChandraglier,   FurnitureSetWelcomeActivate);
        AddExecutor(ExecutorType.Activate, CardId.LabrynthStovieTorbie,   FurnitureSetWelcomeActivate);

        // sp summon from extra
        AddExecutor(ExecutorType.SpSummon, CardId.ChaosAngel,                 ChaosAngelSpSummonWith2Monster);
        AddExecutor(ExecutorType.SpSummon, CardId.RelinquishedAnima,          RelinquishedAnimaSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.UnchainedSoulLordOfYama,    UnchainedSoulLordOfYamaSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.UnchainedSoulOfAnguish,     UnchainedSoulOfAnguishSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.UnchainedSoulOfRage,        UnchainedSoulOfRageSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.UnchainedAbomination,       UnchainedAbominationSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.SPLittleKnight,             SPLittleKnightSpSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.ChaosAngel,                 ChaosAngelSpSummonWith3Monster);
        AddExecutor(ExecutorType.SpSummon, CardId.MuckrakerFromTheUnderworld, MuckrakerFromTheUnderworldSpSummon);

        // hand eff
        AddExecutor(ExecutorType.Activate, CardId.UnchainedSoulOfSharvara, UnchainedSoulOfSharvaraActivate);

        AddExecutor(ExecutorType.SpSummon, CardId.SuperStarslayerTYPHON, SuperStarslayerTYPHONSpSummon);
        AddExecutor(ExecutorType.Repos,       MonsterRepos);
        AddExecutor(ExecutorType.Summon,      SummonForTYPHONCheck);
        AddExecutor(ExecutorType.SummonOrSet, ForBigWelcomeSummon);
        AddExecutor(ExecutorType.SpellSet,    SpellSetCheck);
    }
}
