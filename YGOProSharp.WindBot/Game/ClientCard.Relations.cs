namespace WindBot.Game;

public partial class ClientCard
{
    /// <summary>装备目标和被装备卡的列表须双向一致。</summary>
    public void SetEquipTarget(ClientCard target)
    {
        if (EquipTarget != target)
        {
            EquipTarget?.EquipCards.RemoveAll(card => card == this);
            EquipTarget = target;
        }
        if (target != null && !target.EquipCards.Contains(this))
            target.EquipCards.Add(this);
    }

    public void ClearEquipRelations()
    {
        SetEquipTarget(null);
        foreach (var equip in EquipCards)
            if (equip.EquipTarget == this)
                equip.EquipTarget = null;
        EquipCards.Clear();
    }

    public void AddCardTarget(ClientCard target)
    {
        if (target == null)
            return;
        if (!TargetCards.Contains(target))
            TargetCards.Add(target);
        if (!target.OwnTargets.Contains(this))
            target.OwnTargets.Add(this);
    }

    public void RemoveCardTarget(ClientCard target)
    {
        if (target == null)
            return;
        TargetCards.RemoveAll(card => card == target);
        target.OwnTargets.RemoveAll(card => card == this);
    }

    private void ClearOutgoingCardTargets()
    {
        foreach (var target in TargetCards)
            target.OwnTargets.RemoveAll(card => card == this);
        TargetCards.Clear();
    }

    public void ClearCardTargets()
    {
        ClearOutgoingCardTargets();
        foreach (var owner in OwnTargets)
            owner.TargetCards.RemoveAll(card => card == this);
        OwnTargets.Clear();
    }
}
