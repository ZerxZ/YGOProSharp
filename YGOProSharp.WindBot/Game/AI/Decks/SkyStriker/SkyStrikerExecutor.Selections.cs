namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max,
        int hint, bool cancelable)
    {
        ChainInfo solving = Duel.GetCurrentSolvingChainInfo();
        if (solving != null && solving.ActivatePlayer == 0 && solving.IsActivateCode(CardId.Multirole))
        {
            List<ClientCard> ordered = OrderCardsById(cards, new[]
            {
                CardId.Engage,
                CardId.WidowAnchor,
                CardId.SharkCannon,
                CardId.HornetDrones,
                CardId.Afterburners,
                CardId.JammingWaves
            }, true);
            return Util.CheckSelectCount(ordered, cards, min, max);
        }

        if (solving != null && solving.ActivatePlayer == 0 && solving.IsActivateCode(CardId.AreaZero))
        {
            List<ClientCard> ordered = OrderCardsById(cards, GetSkyStrikerSearchPriority(true), false);
            return Util.CheckSelectCount(ordered, cards, min, max);
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player != 0 || location != CardLocation.MonsterZone)
            return base.OnSelectPlace(cardId, player, location, available);
        if (cardId == CardId.TopologicBomberDragon && (available & Zones.ExtraMonsterZones) != 0)
            return available & Zones.ExtraMonsterZones;

        // 只有能清理关键怪兽时才主动触发拓扑逻辑轰炸龙，否则避开它的连接区。
        int linked = GetAvailableLinkedZones(CardId.TopologicBomberDragon, available, requireActive: true);
        if (linked != 0 && ShouldTriggerTopologic())
            return linked & -linked;
        bool avoidLinked = linked != 0 && (available & ~linked) != 0;
        if (avoidLinked)
            available &= ~linked;

        if (cardId is CardId.KnightmarePhoenix or CardId.KnightmareCerberus &&
            (available & Zones.ExtraMonsterZones) != 0)
            return available & Zones.ExtraMonsterZones;
        if (cardId == CardId.Hayate && (available & Zones.z5) != 0)
            return Zones.z5;

        if (cardId is CardId.Linkuriboh or CardId.CrystronHalqifibrax or CardId.BorrelswordDragon)
        {
            int hayateZones = GetAvailableLinkedZones(CardId.Hayate, available);
            if (hayateZones != 0)
                return hayateZones & -hayateZones;
        }
        return avoidLinked ? available : base.OnSelectPlace(cardId, player, location, available);
    }

    private int GetAvailableLinkedZones(int id, int available, bool requireActive = false)
    {
        var link = Bot.GetMonsters().FirstOrDefault(c => c.IsCode(id) && (!requireActive || !c.IsDisabled()));
        return link == null ? 0 : link.GetLinkedZones() & available & Zones.MainMonsterZones;
    }

    private bool ShouldTriggerTopologic() =>
        Enemy.GetMonstersInMainZone().Count >= 2 || Util.GetProblematicEnemyMonster()?.Sequence < 5;

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.Engage, 0))
            return true;
        if (desc == Util.GetStringId(CardId.AreaZero, 2))
            return true;
        if (desc == Util.GetStringId(CardId.WidowAnchor, 0))
            return ShouldTakeControlWithWidowAnchor();
        if (desc == Util.GetStringId(CardId.SharkCannon, 0))
            return !SharkCannonBanishOnly && ShouldReviveWithSharkCannon(SharkCannonTarget);
        if (desc == Util.GetStringId(CardId.KnightmarePhoenix, 1) ||
            desc == Util.GetStringId(CardId.KnightmareCerberus, 1) ||
            desc == Util.GetStringId(CardId.KnightmareUnicorn, 1))
            return true;
        if (desc == Util.GetStringId(CardId.JammingWaves, 0))
            return SelectAdditionalTarget(Util.GetBestEnemyMonster());
        if (desc == Util.GetStringId(CardId.Afterburners, 0))
            return SelectAdditionalTarget(Util.GetBestEnemySpell());
        return base.OnSelectYesNo(desc);
    }

    private bool ShouldTakeControlWithWidowAnchor()
    {
        if (Duel.Player == 1)
        {
            if (Bot.UnderAttack && WidowAnchorTakeControl &&
                WidowAnchorTarget == Enemy.BattlingMonster)
                return true;
            return !Bot.GetSpells().Any(card => card.IsFacedown() &&
                card.IsCode(CardId.WidowAnchor));
        }
        return WidowAnchorTakeControl && WidowAnchorTarget != null;
    }

    private bool SelectAdditionalTarget(ClientCard target)
    {
        if (target == null)
            return false;
        AI.SelectCard(target);
        return true;
    }
}
