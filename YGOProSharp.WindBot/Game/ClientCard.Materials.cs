namespace WindBot.Game;

public partial class ClientCard
{
    // 旧执行器直接读取或修改卡号列表。只有在素材需要按对象访问时才建立对应的引用。
    public List<int> Overlays { get; private set; } = [];
    private List<ClientCard> _materials;

    internal ClientCard MaterialAt(int index)
    {
        if ((uint)index >= (uint)Overlays.Count)
            return null;
        return MaterialCards()[index];
    }

    private List<ClientCard> MaterialCards()
    {
        _materials ??= [];
        if (_materials.Count > Overlays.Count)
            _materials.RemoveRange(Overlays.Count, _materials.Count - Overlays.Count);
        for (int i = 0; i < Overlays.Count; i++)
        {
            if (i < _materials.Count && _materials[i].Id == Overlays[i])
                continue;
            var card = new ClientCard(Overlays[i], CardLocation.Overlay, i) { Controller = Controller };
            if (i < _materials.Count)
                _materials[i] = card;
            else
                _materials.Add(card);
        }
        return _materials;
    }

    internal void AttachMaterial(ClientCard card, int index)
    {
        var materials = MaterialCards();
        index = Math.Min(index, materials.Count);
        materials.Insert(index, card);
        Overlays.Insert(index, card.Id);
        card.Location = CardLocation.Overlay;
        card.Controller = Controller;
        card.Position = 0;
        UpdateMaterialSlots(index);
    }

    internal void DetachMaterial(int index)
    {
        // 来源已经通过 MaterialAt 解析，同卡号的不同副本按下标区分。
        _materials.RemoveAt(index);
        Overlays.RemoveAt(index);
        UpdateMaterialSlots(index);
    }

    private void UpdateMaterialSlots(int start)
    {
        for (int i = start; i < _materials.Count; i++)
            _materials[i].Sequence = i;
    }

    private void ReplaceMaterials(int[] codes)
    {
        // 查询经常重复回传刚刚处理过的 MOVE。相同的素材不能因此丢失对象身份。
        if (Overlays.SequenceEqual(codes))
            return;
        Overlays.Clear();
        Overlays.AddRange(codes);
        if (_materials != null)
            MaterialCards();
    }
}
