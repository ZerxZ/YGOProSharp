namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    public override bool OnSelectHand() { return true; }

    public bool MonsterRepos()
        => ShouldChangeBattlePosition();

    public bool CheckAtAdvantage()
    {
        if (GetProblematicEnemyMonster() == null && Bot.GetMonsters().Any(card => card.IsFaceup()))
        {
            return true;
        }
        return false;
    }

    public bool CheckInDanger()
    {
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            int totalAtk = 0;
            foreach (ClientCard m in Enemy.GetMonsters())
            {
                if (m.IsAttack() && !m.Attacked) totalAtk += m.Attack;
            }
            if (totalAtk >= Bot.LifePoints) return true;
        }
        return false;
    }

    private int GetMyLinkedMMZMask()
    {
        int mask = 0;
        foreach (var m in Bot.GetMonsters())
        {
            if (m == null || !m.IsFaceup() || !m.HasType(CardType.Link)) continue;
            mask |= m.GetLinkedZones();
        }
        mask &= 0x1F;
        return mask;
    }

    private bool IsPawnId(int id)
    {
        return id == CardId.MalissP_Dormouse
            || id == CardId.MalissP_WhiteRabbit
            || id == CardId.MalissP_ChessyCat
            || id == CardId.MalissP_MarchHare;
    }

    private int GetQueenLinkedMMZMask()
    {
        int mask = 0;
        foreach (var m in Bot.GetMonsters())
        {
            if (m == null || !m.IsFaceup()) continue;

            if (m.IsCode(CardId.MalissQ_RedRansom)
             || m.IsCode(CardId.MalissQ_WhiteBinder)
             || m.IsCode(CardId.MalissQ_HeartsCrypter))
            {
                mask |= m.GetLinkedZones();
            }
        }
        mask &= 0x1F;
        return mask;
    }

    private int LinkValOf(ClientCard c)
    {
        return c.HasType(CardType.Link) ? Math.Max(1, c.LinkCount) : 1;
    }

    private bool IsOneVal(ClientCard c)
    {
        return !c.HasType(CardType.Link) || Math.Max(1, c.LinkCount) == 1;
    }

    private bool IsMaliss(ClientCard c)
    {
        return c.HasSetcode(0x1bf);
    }

    private int ScoreForBanishedMaliss(ClientCard c)
    {
        if (c.IsCode(CardId.MalissInTheMirror)) return 100;
        if (c.IsCode(CardId.MalissC_MTP07)) return 95;
        if (c.IsCode(CardId.MalissC_GWC06)) return 90;
        if (c.IsCode(CardId.MalissInUnderground)) return 85;
        if (c.IsCode(CardId.MalissP_MarchHare)) return 80;
        if (c.IsCode(CardId.MalissP_ChessyCat)) return 75;
        if (c.IsCode(CardId.MalissP_WhiteRabbit)) return 70;
        if (c.IsCode(CardId.MalissP_Dormouse)) return 65;
        return 50;
    }

    private int LinkVal(ClientCard c) => (c != null && c.HasType(CardType.Link)) ? Math.Max(1, c.LinkCount) : 1;
    private static readonly int EMZ_LEFT = 5;
    private static readonly int EMZ_RIGHT = 6;

    private bool IsInEMZ(ClientCard c)
    {
        var mz = Bot.MonsterZone;
        return (mz.Length > 5 && mz[5] == c) || (mz.Length > 6 && mz[6] == c);
    }

    private bool HasFreeEMZ()
    {
        var mz = Bot.MonsterZone;
        bool slot5Free = mz.Length > 5 && mz[5] == null;
        bool slot6Free = mz.Length > 6 && mz[6] == null;
        return slot5Free || slot6Free;
    }
}
