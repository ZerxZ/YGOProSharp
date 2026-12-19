using Id = WindBot.Game.AI.DefaultExecutor._CardId;

namespace WindBot.Game.AI;

/// <summary>发动解场效果前，根据双方公开场面判断能否只破坏对方的卡。</summary>
internal static class RemovalPolicy
{
    // 槌击在结算时比较双方表侧攻击表示的怪兽。并列时可以自行选一只。
    internal static bool CanHitOpponentWithHammerShot(Duel duel)
    {
        int highest = -1;
        bool hasTarget = false;
        foreach (var card in duel.Fields[1].MonsterZone.AsSpan())
        {
            if (card?.Position != (int)CardPosition.FaceUpAttack)
                continue;
            hasTarget = true;
            if (card.HasAttack)
                highest = Math.Max(highest, card.Attack);
        }
        if (!hasTarget)
            return false;

        foreach (var card in duel.Fields[0].MonsterZone.AsSpan())
        {
            if (card == null || card.IsFacedown() || card.IsDefense())
                continue;
            // 队友的怪兽可能还没同步攻守，不把未知攻击力当成零。
            if (!card.HasAttack || card.Attack < 0 || card.Attack > highest)
                return false;
        }
        return true;
    }

    // 优先处理仍在生效的封锁卡。自己回合沿用先拆盖卡的习惯，盖卡只看表示形式。
    internal static ClientCard SpellTarget(ClientField enemy, bool allowFacedown)
    {
        ClientCard facedown = null, active = null;
        foreach (var card in enemy.SpellZone.AsSpan())
        {
            if (card == null)
                continue;
            if (card.IsFacedown() && allowFacedown)
                facedown ??= card;
            if (!card.IsFaceup() || card.IsDisabled())
                continue;
            if (card.IsFloodgate())
                return card;
            if (card.HasType(CardType.Continuous | CardType.Field | CardType.Equip))
                active ??= card;
        }
        return facedown ?? active;
    }

    internal static bool HasOneSidedAlternative(Duel duel, ClientCard card, IList<ClientCard> offered)
    {
        var field = duel.Fields[0];
        if (card?.Id == Id.HeavyStorm)
        {
            if (field.SpellZone?.Any(c => c != null && c != card) != true)
                return false;
            bool oneSpell = duel.Fields[1].GetSpellCount() == 1;
            return offered.Any(c => c?.Id == Id.HarpiesFeatherDuster
                || oneSpell && c?.Id is Id.MysticalSpaceTyphoon or Id.CosmicCyclone);
        }
        if (card?.Id != Id.DarkHole || field.GetMonsterCount() == 0)
            return false;

        // 对方只剩一只怪兽时，菜单中能发动的单体去除也能清场。
        bool oneMonster = duel.Fields[1].GetMonsterCount() == 1;
        return offered.Any(c => c?.Id switch
        {
            Id.Raigeki => true,
            Id.Fissure or Id.SmashingGround => oneMonster,
            Id.HammerShot => oneMonster && CanHitOpponentWithHammerShot(duel),
            _ => false
        });
    }
}
