namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private const int MainZones = MZ0 | MZ1 | MZ2 | MZ3 | MZ4;

    private static int PreferCenter(int mask)
    {
        if ((mask & MZ2) != 0) return MZ2;
        if ((mask & (MZ1 | MZ3)) != 0) return LowestBit(mask & (MZ1 | MZ3));
        return LowestBit(mask);
    }

    private int GetTranscodeArrows()
    {
        var transcode = Bot.MonsterZone.FirstOrDefault(m => m != null && m.IsCode(CardId.TranscodeTalker));
        return GetLinkedMaskFor(transcode);
    }

    private int SelectWicckidArrow(int cardId, int main)
    {
        if (!_preferWicckidArrows || _didSummonToWicckidArrow || cardId is CardId.CyberseWicckid or CardId.TranscodeTalker)
            return 0;
        var wicckid = GetWicckid();
        if (wicckid == null) return 0;
        int choices = GetLinkedMaskFor(wicckid) & main;
        // 斜向的连接端优先，保留正下方供转码语者苏生。
        int diagonal = choices & ~(wicckid.Sequence == 5 ? MZ1 : MZ3);
        return LowestBit(diagonal != 0 ? diagonal : choices);
    }

    private int SelectAlliedZone(int available)
    {
        var firewall = Bot.MonsterZone.FirstOrDefault(m => m != null && m.IsCode(CardId.FirewallDragon));
        if (firewall == null || !firewall.IsFaceup()) return PreferSafeSummonZones(available);

        int linked = firewall.GetLinkedZones() & available;
        int extra = linked & EMZ_ALL;
        if (extra == 0) extra = available & EMZ_ALL;
        if (extra == 0) return linked != 0 ? PreferCenter(linked) : PreferSafeSummonZones(available);

        // 防火龙在中央且两侧都能用时，优先选择剩余主怪兽区较多的一侧。
        if (extra == EMZ_ALL && firewall.Controller == 0 && firewall.Location == CardLocation.MonsterZone && firewall.Sequence == 2)
        {
            int left = System.Numerics.BitOperations.PopCount((uint)(available & (MZ0 | MZ1)));
            int right = System.Numerics.BitOperations.PopCount((uint)(available & (MZ3 | MZ4)));
            if (right > left) return EMZ_R;
        }
        return LowestBit(extra);
    }

    private int SelectTranscodeZone(int available)
    {
        int best = 0;
        int bestScore = int.MinValue;
        for (int seq = 0; seq < 7; ++seq)
        {
            int bit = 1 << seq;
            if ((available & bit) == 0) continue;
            int linkedMainSeq = seq == 5 ? 1 : seq == 6 ? 3 : seq + 1;
            bool freeArrow = linkedMainSeq < 5 && Bot.MonsterZone[linkedMainSeq] == null;
            int score = (freeArrow ? 10 : 0) + (seq >= 5 ? 1 : 0);
            var linkedMonster = linkedMainSeq < 5 ? Bot.MonsterZone[linkedMainSeq] : null;
            if (linkedMonster != null && linkedMonster.IsFaceup() && linkedMonster.HasType(CardType.Link)
                && linkedMonster.HasLinkMarker(seq >= 5 ? CardLinkMarker.Top : CardLinkMarker.Left))
                score += 5;
            if (score > bestScore)
            {
                best = bit;
                bestScore = score;
            }
        }
        return best;
    }

    static int LowestBit(int m) => m & -m;

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player != 0 || location != CardLocation.MonsterZone || available == 0)
            return base.OnSelectPlace(cardId, player, location, available);

        int main = available & MainZones;
        var chain = Duel.GetCurrentSolvingChainInfo();
        if (chain?.ActivatePlayer == 0 && chain.IsActivateCode(CardId.TranscodeTalker))
        {
            // 转码语者苏生的怪兽必须在它的连接端，优先于被苏生怪兽自身的站位策略。
            int linked = GetLinkedMaskFor(chain.RelatedCard) & main;
            return LowestBit(linked != 0 ? linked : available);
        }

        int arrow = SelectWicckidArrow(cardId, main);
        if (arrow != 0) return arrow;
        if (IsPawnId(cardId))
        {
            int queen = GetQueenLinkedMMZMask() & main;
            if (queen != 0) return PreferCenter(queen);
        }

        switch (cardId)
        {
            case CardId.AlliedCodeTalkerIgnister:
                return SelectAlliedZone(available);
            case CardId.CyberseWicckid:
                int extra = ChooseWicckidEmz(available);
                return extra != 0 ? extra : LowestBit(available);
            case CardId.TranscodeTalker:
                return SelectTranscodeZone(available);
            case CardId.MalissQ_RedRansom when _rrSelfSSPlacing:
                _rrSelfSSPlacing = false;
                int side = main & (MZ1 | MZ3) & ~GetLinkedMaskFor(GetWicckid());
                if (side != 0) return LowestBit(side);
                break;
            case CardId.LinkDecoder:
                int safe = main & ~GetTranscodeArrows();
                if (safe != 0) return PreferCenter(safe);
                break;
            case CardId.FirewallDragon:
                int under = main & (MZ1 | MZ3) & GetTranscodeArrows();
                if (under != 0) return LowestBit(under);
                break;
            case CardId.AccesscodeTalker:
            case CardId.MalissQ_WhiteBinder:
            case CardId.MalissQ_HeartsCrypter:
                return PreferSafeSummonZones(available);
        }

        int linkedMain = GetMyLinkedMMZMask() & main;
        int unlinked = main & ~linkedMain;
        if (avoidLinkedZones && unlinked != 0) return LowestBit(unlinked);
        return LowestBit(linkedMain != 0 ? linkedMain : available);
    }

    private int PreferSafeSummonZones(int available)
    {
        int extra = available & EMZ_ALL;
        if (extra != 0) return LowestBit(extra);
        int safe = available & MainZones & ~Enemy.GetLinkedZones();
        return safe != 0 ? PreferCenter(safe) : LowestBit(available);
    }
}
