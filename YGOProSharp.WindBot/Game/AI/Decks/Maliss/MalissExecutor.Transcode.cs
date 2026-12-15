namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool Emergency_NS()
    {
        if (usedNormalSummon) return false;
        if (Bot.GetMonsterCount() != 0) return false;
        if (Bot.HasInHand(CardId.MalissP_Dormouse) || Bot.HasInHand(CardId.MalissP_WhiteRabbit)
            || Bot.HasInHand(CardId.MalissP_ChessyCat)
            || Bot.HasInHand(CardId.GoldSarcophagus) || Bot.HasInHand(CardId.MalissInUnderground)) return false;
        if (!Bot.HasInHand(CardId.BackupIgnister)) return false;
        usedNormalSummon = true;
        nsplan = true;
        return true;
    }

    private bool IsWicInEMZ(ClientCard wic)
    {
        return wic != null
            && wic.Location == CardLocation.MonsterZone
            && (wic.Sequence == EMZ_LEFT || wic.Sequence == EMZ_RIGHT);
    }

    private IEnumerable<int> GetWicDownSeq(ClientCard wic)
    {
        if (!IsWicInEMZ(wic)) yield break;
        if (wic.Sequence == EMZ_LEFT) { yield return 1; yield return 2; }
        if (wic.Sequence == EMZ_RIGHT) { yield return 3; yield return 4; }
    }

    private bool IsUnderWic(ClientCard wic, ClientCard m)
    {
        if (wic == null || m == null) return false;
        if (m.Controller != wic.Controller) return false;
        if (m.Location != CardLocation.MonsterZone) return false;
        if (m.Sequence < 0 || m.Sequence > 4) return false;
        return GetWicDownSeq(wic).Contains(m.Sequence);
    }

    private ClientCard PickUnderlingForTranscode(ClientCard wic, System.Collections.Generic.IList<ClientCard> pool)
    {
        if (!IsWicInEMZ(wic)) return null;
        var underlings = pool.Where(x => x != null && x != wic && x.IsFaceup()
                                                            && x.Location == CardLocation.MonsterZone
                                                            && x.Controller == wic.Controller
                                                            && x.Sequence >= 0 && x.Sequence <= 4
                                                            && IsUnderWic(wic, x)
                                                            && (x.HasType(CardType.Link) || x.HasType(CardType.Effect))
                                                            && !x.HasType(CardType.Token))
                                                            .ToList();

        if (underlings.Count == 0) return null;

        var preferLD = underlings.FirstOrDefault(x => x.IsCode(CardId.LinkDecoder));
        if (preferLD != null) return preferLD;
        return underlings
                        .OrderByDescending(x => x.HasType(CardType.Link) ? 2 : 1)
                        .ThenByDescending(x => x.Attack)
                        .FirstOrDefault();
    }

    private static readonly int[] PreferCenterMainSeq = new[] { 2, 1, 3, 0, 4 };

    private bool SummonTranscode()
    {
        if (!enemyActivateLancea) return false;
        var wic = Bot.GetMonsters().FirstOrDefault(
            x => x != null && x.IsFaceup() && x.IsCode(CardId.CyberseWicckid));

        if (!IsWicInEMZ(wic)) return false;

        var under = PickUnderlingForTranscode(wic, Bot.GetMonsters());
        if (under == null) return false;

        AI.SelectMaterials(new List<ClientCard> { wic, under });

        return true;
    }

    int ChooseWicckidEmz(int available)
    {
        int emzAvail = available & EMZ_ALL;
        if (emzAvail == 0) return 0;

        int best = 0;
        int bestScore = int.MinValue;

        foreach (int emz in new[] { EMZ_L, EMZ_R })
        {
            if ((emzAvail & emz) == 0) continue;

            int score = 0;
            int downSeq = emz == EMZ_L ? 1 : 3;
            if (Bot.MonsterZone[downSeq] == null) score += 10;
            if (Bot.MonsterZone[downSeq + 1] == null) score += 10;

            if (score > bestScore)
            {
                bestScore = score;
                best = emz;
            }
        }

        if (best == 0)
            best = (emzAvail & EMZ_L) != 0 ? EMZ_L : EMZ_R;

        return best;
    }
}
