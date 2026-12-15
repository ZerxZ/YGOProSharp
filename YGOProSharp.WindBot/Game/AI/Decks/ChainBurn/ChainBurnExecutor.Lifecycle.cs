namespace WindBot.Game.AI.Decks;

public partial class ChainBurnExecutor
{
    private bool noSpecialSummons;
    private bool lethalWithoutStrike;
    private bool lethalWithStrike;
    private bool preventionUsed;
    private bool useOjamaTrio;
    private bool linkuribohAvailable = true;
    private bool hadTimelord;
    private int strikeCount;

    public override bool OnSelectHand()
    {
        return true;
    }

    public override void OnNewTurn()
    {
        noSpecialSummons = false;
        preventionUsed = false;
        linkuribohAvailable = true;
        hadTimelord = false;
        base.OnNewTurn();
    }

    public override void OnNewPhase()
    {
        useOjamaTrio = false;
        UpdateTimelordProtection();
        UpdateBurnEstimate(includeOjama: false);
        base.OnNewPhase();
    }

    private void UpdateTimelordProtection()
    {
        bool sandaion = Bot.HasInMonstersZone(CardId.SandaionTheTimelord);
        bool michion = Bot.HasInMonstersZone(CardId.MichionTimelord);
        hadTimelord |= sandaion || michion;
        if (hadTimelord) preventionUsed = sandaion && michion;
    }

    public override void OnChaining(int player, ClientCard card)
    {
        UpdateBurnEstimate(includeOjama: CanUseOjamaTrio());
        base.OnChaining(player, card);
    }

    private int EnemyMainMonsterCount => Enemy.GetMonsterCount() - Enemy.GetMonstersExtraZoneCount();

    private bool CanUseOjamaTrio() => Bot.HasInSpellZone(CardId.OjamaTrio) && EnemyMainMonsterCount is 1 or 2;

    private void UpdateBurnEstimate(bool includeOjama)
    {
        var spells = Bot.GetSpells();
        int Copies(int code) => spells.Count(c => c.IsCode(code));
        int desserts = Copies(CardId.JustDesserts);
        int barrel = Copies(CardId.SectetBarrel);
        int blast = Copies(CardId.SecretBlast);
        strikeCount = Copies(CardId.ChainStrike);

        // 直接烧血时计入全部副本。评估连锁爆击时，每种配合卡只取一张。
        int direct = TrapDamage(desserts, barrel, blast, tokens: 0);
        lethalWithoutStrike = Duel.Player == 1 && Enemy.LifePoints <= direct;
        lethalWithStrike = false;
        if (Duel.Player != 1 || lethalWithoutStrike || !Bot.HasInSpellZone(CardId.ChainStrike)) return;

        desserts = Math.Min(1, desserts);
        barrel = Math.Min(1, barrel);
        blast = Math.Min(1, blast);
        // 保留原策略对和睦使者的双倍权重。干扰三人组只在连锁期间计入甜点伤害。
        int chain = Duel.CurrentChain.Count + desserts + barrel + blast
            + Math.Min(1, Copies(CardId.RecklessGreed)) + Math.Min(1, Copies(CardId.ThreateningRoar))
            + 2 * Math.Min(1, Copies(CardId.Waboku));
        int damage = TrapDamage(desserts, barrel, blast, includeOjama ? 3 : 0) + (chain + 1) * 400;
        if (strikeCount != 1) damage += (chain + 2) * 400;

        lethalWithStrike = Enemy.LifePoints <= damage;
        if (lethalWithStrike) useOjamaTrio = true;
    }

    private int TrapDamage(int desserts, int barrel, int blast, int tokens) =>
        (Enemy.GetMonsterCount() + tokens) * 500 * desserts
        + Enemy.GetFieldHandCount() * 200 * barrel
        + Enemy.GetFieldCount() * 300 * blast;
}
