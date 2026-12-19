namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private static readonly int[] MonsterRedirectIds =
        [_CardId.BanisheroftheRadiance, _CardId.BanisheroftheLight, _CardId.KashtiraAriseHeart];

    private static readonly int[] SacredBeastIds =
        [_CardId.UriaLordofSearingFlames, _CardId.HamonLordofStrikingThunder, _CardId.RavielLordofPhantasms];

    protected bool DefaultCheckWhetherBotWillBeBanished(ClientCard card = null) =>
        card == null
            ? DefaultCheckWhetherBotWillBeBanished(0, 0)
            : DefaultCheckWhetherBotWillBeBanished((CardType)card.Type, card.Location);

    protected bool DefaultCheckWhetherBotWillBeBanished(CardType type, CardLocation location = 0)
    {
        // 禁止除外优先于所有送墓替代效果。
        if (resolvedEffectIdList.Contains(_CardId.ArtifactLancea)
            || Bot.HasInSpellZone(_CardId.ImperialIronWall, true, true)
            || Enemy.HasInSpellZone(_CardId.ImperialIronWall, true, true))
            return false;

        if (_restrictions.ShifterActive || HasGlobalGraveRedirect())
            return true;

        // 次元的裂缝不影响超量素材，也不影响当前兼具魔陷种类的怪兽。
        bool monster = (type & CardType.Monster) != 0;
        if (monster && (type & (CardType.Spell | CardType.Trap)) == 0 && (location & CardLocation.Overlay) == 0
            && HasFissureRedirect())
            return true;

        if (!monster)
            return type != 0 && Duel.Fields.Any(field => field.HasInPendulumZone(_CardId.AntihumanIntelligenceMEPSYYA, true));

        if ((location & (CardLocation.Hand | CardLocation.Deck)) != 0
            && Duel.Fields.Any(field => field.HasInMonstersZone(_CardId.HeraldoftheArcLight, true, false, true)))
            return true;

        // 只在控制者的对方回合影响离开怪兽区的怪兽。
        return (location & CardLocation.MonsterZone) != 0 &&
            (Duel.Player == 1 && Bot.HasInSpellZone(_CardId.RyuGeRealmWyrmWinds, true, true)
             || Duel.Player == 0 && Enemy.HasInSpellZone(_CardId.RyuGeRealmWyrmWinds, true, true));
    }

    private bool HasGlobalGraveRedirect()
    {
        foreach (var field in Duel.Fields)
            if (field.HasInMonstersZone(MonsterRedirectIds, true, false, true)
                || field.HasInSpellZone(_CardId.MacroCosmos, true, true))
                return true;

        if (_retaliatingC.Any(card => card.IsCode(_CardId.RetaliatingC)
            && card.Location == CardLocation.MonsterZone && card.IsFaceup() && !card.IsDisabled()))
            return true;

        if (Enemy.HasInMonstersZone(_CardId.MaskedHERODarkLaw, true, false, true)
            || Enemy.MonsterZone.Any(card => card != null && card.IsCode(_CardId.FAHangOnMach)
                && card.IsFaceup() && !card.IsDisabled() && card.Level >= 7))
            return true;

        // 仅凭种类和位置无法判断送墓卡的字段，保留原来的场面估计。
        foreach (var field in Duel.Fields)
            if (field.HasInPendulumZone(_CardId.AmorphageGoliath, true)
                && field.MonsterZone.Any(card => card != null && card.IsFaceup() && card.HasSetcode(_Setcode.Amorphage)))
                return true;
        return false;
    }

    private bool HasFissureRedirect()
    {
        if (resolvedEffectIdList.Contains(_CardId.DifferentDimensionGround)
            || Duel.Fields.Any(field => field.HasInSpellZone(_CardId.DimensionalFissure, true, true)))
            return true;

        return Enemy.HasInSpellZone(_CardId.AwakeningoftheSacredBeasts, true, true)
            && SacredBeastIds.All(id => Enemy.HasInMonstersZone(id, faceUp: true) || Enemy.HasInSpellZone(id, faceUp: true));
    }
}
