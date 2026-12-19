using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Scripting;

public sealed partial class EgoLuaBridge
{
    [EgoLuaMethod("Card", "GetRealCode", Summary = "返回 KCG 实体卡密、当前印刷卡密及实体变更前的别名", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public uint CardGetRealCode(EgoCard c) => c.Data.RealCode;

    [EgoLuaMethod("Card", "SetCardData", Summary = "改变单张卡的 CARDDATA_* 数据项，传入效果属性时可重置", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardSetCardData(EgoCard c, EgoCardDataField field, object? value,
        ulong? property = null, EgoResetFlags reset = EgoResetFlags.None, EgoCard? owner = null)
    {
        if (value is null || !Enum.IsDefined(field))
            return null;
        // 快照仅保存值类型及自有字段数组，不持有 NLua 表或对宿主的脚本回调。
        long raw = field == EgoCardDataField.Setcode ? 0 : ToInt64Unchecked(value);
        ushort[] sets = field == EgoCardDataField.Setcode ? NormalizeSets(value) : [];
        void Apply(EgoCardData data)
        {
            switch (field)
            {
                case EgoCardDataField.Piccode: data.PicCode = unchecked((uint)raw); break;
                case EgoCardDataField.Alias: data.Alias = unchecked((uint)raw); break;
                case EgoCardDataField.Setcode: data.SetCodes = [.. sets]; break;
                case EgoCardDataField.Type: data.Type = unchecked((uint)raw); break;
                case EgoCardDataField.Level: data.SignedLevel = unchecked((int)raw); break;
                case EgoCardDataField.Attribute: data.Attribute = unchecked((uint)raw); break;
                case EgoCardDataField.Race: data.Race = (EgoRace)unchecked((ulong)raw); break;
                case EgoCardDataField.Attack: data.Attack = unchecked((int)raw); break;
                case EgoCardDataField.Defense: data.Defense = unchecked((int)raw); break;
                case EgoCardDataField.Lscale: data.LScale = unchecked((uint)raw); break;
                case EgoCardDataField.Rscale: data.RScale = unchecked((uint)raw); break;
                case EgoCardDataField.LinkMarker: data.LinkMarker = unchecked((uint)raw); break;
            }
        }

        EgoEffect effect = CreateEntityEffect(c, property, reset, owner, Apply, replace: false);
        Apply(c.Data);
        if (field == EgoCardDataField.Alias)
            _callbackBinder?.RefreshCardCode(c);
        if (field == EgoCardDataField.Piccode)
            _duel.Messages.WritePictureChange(c);
        else
            _duel.Messages.WriteEntityChange(c);
        return effect;
    }

    [EgoLuaMethod("Card", "SetEntityCode", Summary = "按卡库记录和可选属性更换卡片实体，支持关联实体卡、替换效果及到期还原", Compat = EgoLuaApiCompat.Kcg | EgoLuaApiCompat.Ego, IsInstanceMethod = true)]
    public EgoEffect? CardSetEntityCode(EgoCard c, uint code, uint? alias = null, uint picCode = 0,
        object? setcode = null, uint? type = null, int? level = null, uint? attribute = null, ulong? race = null,
        int? attack = null, int? defense = null, uint? lscale = null, uint? rscale = null, uint? linkMarker = null,
        ulong? property = null, EgoResetFlags reset = EgoResetFlags.None, EgoCard? owner = null,
        bool replace = false, uint realCode = 0, uint effCode = 0, uint nameCode = 0, EgoCard? realCard = null, bool nReal = false)
    {
        if (ResolveCardData(code) is not { } data)
            return null;
        data.Alias = alias ?? data.Alias;
        data.PicCode = picCode;
        if (setcode is not null)
            data.SetCodes = NormalizeSets(setcode);
        data.Type = type ?? data.Type;
        data.SignedLevel = level ?? data.SignedLevel;
        data.Attribute = attribute ?? data.Attribute;
        data.Race = (EgoRace)(race ?? (ulong)data.Race);
        data.Attack = attack ?? data.Attack;
        data.Defense = defense ?? data.Defense;
        data.LScale = lscale ?? data.LScale;
        data.RScale = rscale ?? data.RScale;
        data.LinkMarker = linkMarker ?? data.LinkMarker;
        data.RealCode = realCode;
        data.RealAlias = realCode == 0 ? 0 : data.Alias != 0 ? data.Alias : code;
        data.EffCode = realCode == 0 ? 0 : effCode;
        data.NameCode = realCode == 0 ? 0 : nameCode;
        data.NReal = realCode != 0 && nReal;
        if (realCode != 0)
        {
            data.Ot = (uint)EgoCardScope.Anime;
            if (!nReal)
                data.Alias = realCode;
        }
        EgoEffect effect = CreateEntityEffect(c, property, reset, owner, null, replace);
        uint previousPicture = c.Data.PicCode;
        c.Data.CopyFrom(data);
        c.RealCard = realCode != 0 ? realCard : null;
        NotifyEntityChange(c, replace, previousPicture);
        return effect;
    }

    private static ushort[] NormalizeSets(object value)
    {
        IEnumerable<ushort> values = value switch
        {
            IEnumerable<ushort> ids => ids,
            IEnumerable<uint> ids => ids.Select(static id => unchecked((ushort)id)),
            _ => [unchecked((ushort)ToUInt32Unchecked(value))]
        };
        return [.. values.Where(static id => id != 0).Distinct().Order()];
    }

    private EgoEffect CreateEntityEffect(EgoCard card, ulong? property, EgoResetFlags reset, EgoCard? owner,
        Action<EgoCardData>? applyField, bool replace)
    {
        EgoEffect effect = _duel.CreateEffect(owner ?? card);
        effect.Handler = card;
        effect.Code = EgoEffectCode.SetEntity;
        effect.Type = EgoEffectType.Single;
        effect.Property = EgoEffectFlag.Uncopyable | (EgoEffectFlag)property.GetValueOrDefault();
        if (property.HasValue)
        {
            effect.SetOfficialReset(reset);
            effect.EntityChange = new EgoEntityChange(card, card.Data.Clone(), card.RealCard, applyField, replace);
            card.RegisterEffect(effect);
        }
        return effect;
    }

    internal void NotifyEntityChange(EgoCard card, bool replace, uint previousPicture)
    {
        _callbackBinder?.RefreshCardCode(card);
        if (replace)
            _duel.CopyCardEffects(card, card.Data.Code, EgoResetFlags.None, replaceExisting: true);
        _duel.Messages.WriteEntityChange(card, dataOnly: false, realCard: card.RealCard);
        if (card.Data.PicCode != 0 || previousPicture != 0)
            _duel.Messages.WritePictureChange(card);
    }
}
