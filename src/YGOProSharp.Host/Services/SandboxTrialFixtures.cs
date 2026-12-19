using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Scripts;
using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Host.Services;

/// <summary>
/// 沙盒实时对拍的隔离测试夹具（辅助魔陷卡、占位靶怪、最小常量脚本与只读快照覆写卡库）。
/// 保证沙盒对拍过程不修改全局只读 CardCatalogSnapshot。
/// </summary>
internal static class SandboxTrialFixtures
{
    public const uint HelperSpecialSummonSpellCode = 99000001u;
    public const uint HelperDummyMonsterCode = 99000002u;

    private const string SandboxConstantsLua = """
        LOCATION_DECK = 0x01
        LOCATION_HAND = 0x02
        LOCATION_MZONE = 0x04
        LOCATION_SZONE = 0x08
        LOCATION_GRAVE = 0x10
        POS_FACEUP_ATTACK = 0x01
        POS_FACEUP = 0x05
        TYPE_MONSTER = 0x1
        TYPE_SPELL = 0x2
        EFFECT_TYPE_SINGLE = 0x0001
        EFFECT_TYPE_ACTIVATE = 0x0010
        EFFECT_TYPE_TRIGGER_O = 0x0080
        EFFECT_FLAG_CARD_TARGET = 0x0010
        EFFECT_FLAG_DELAY = 0x10000
        EFFECT_UPDATE_ATTACK = 100
        EVENT_SUMMON_SUCCESS = 1100
        EVENT_SPSUMMON_SUCCESS = 1102
        EVENT_FREE_CHAIN = 1002
        RESET_EVENT = 0x1000
        RESET_PHASE = 0x40000000
        RESETS_STANDARD = 0x01FE0000
        PHASE_END = 0x0200
        REASON_EFFECT = 0x40
        """;

    private const string HelperSpecialSummonSpellLua = """
        c99000001 = c99000001 or {}
        local s = GetID and select(1, GetID()) or c99000001
        function s.initial_effect(c)
            local e1 = Effect.CreateEffect(c)
            e1:SetType(EFFECT_TYPE_ACTIVATE)
            e1:SetCode(EVENT_FREE_CHAIN)
            e1:SetTarget(function(e, tp, eg, ep, ev, re, r, rp, chk)
                if chk == 0 then
                    return Duel.GetLocationCount(tp, LOCATION_MZONE) > 0
                        and Duel.IsExistingMatchingCard(Card.IsType, tp, LOCATION_HAND, 0, 1, nil, TYPE_MONSTER)
                end
            end)
            e1:SetOperation(function(e, tp, eg, ep, ev, re, r, rp)
                if Duel.GetLocationCount(tp, LOCATION_MZONE) <= 0 then return end
                local g = Duel.SelectMatchingCard(tp, Card.IsType, tp, LOCATION_HAND, 0, 1, 1, nil, TYPE_MONSTER)
                if g:GetCount() > 0 then
                    Duel.SpecialSummon(g, 0, tp, tp, false, false, POS_FACEUP_ATTACK)
                end
            end)
            c:RegisterEffect(e1)
        end
        """;

    public static CardDefinition EnsureRunnableTrialCard(CardDefinition source)
    {
        if ((source.Type & OcgConstants.TypeMonster) != 0)
        {
            return source;
        }

        // 若工坊底卡为魔陷但挂载了怪兽召唤蓝图，仅在本次沙盒隔离副本中按 Lv4 效果怪兽试玩，绝不污染只读卡库
        return source with
        {
            Type = OcgConstants.TypeMonster | OcgConstants.TypeEffect,
            Level = 4,
            Attack = Math.Max(1500, source.Attack),
            Defense = Math.Max(1000, source.Defense),
        };
    }

    public static IDuelCardProvider CreateOverlayCardProvider(CardCatalogSnapshot baseCatalog, CardDefinition trialCard) =>
        new SandboxOverlayCardProvider(baseCatalog, trialCard);

    public static IDuelScriptProvider BuildScriptProvider(
        uint cardCode,
        string? compiledCardLua,
        IReadOnlyDictionary<string, byte[]>? publishedScripts = null)
    {
        var scriptMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["constant.lua"] = SandboxConstantsLua,
            ["utility.lua"] = string.Empty,
            ["procedure.lua"] = string.Empty,
            [$"c{HelperSpecialSummonSpellCode}.lua"] = HelperSpecialSummonSpellLua,
        };
        if (publishedScripts is not null)
        {
            foreach (var (path, bytes) in publishedScripts)
            {
                if (path.EndsWith(".lua", StringComparison.OrdinalIgnoreCase))
                {
                    string fileName = Path.GetFileName(path);
                    scriptMap[fileName] = System.Text.Encoding.UTF8.GetString(bytes);
                }
            }
        }

        if (compiledCardLua is not null)
        {
            scriptMap[$"c{cardCode}.lua"] = compiledCardLua;
        }

        return new CompositeScriptProvider(scriptMap);
    }

    private sealed class SandboxOverlayCardProvider(CardCatalogSnapshot baseCatalog, CardDefinition trialCard) : IDuelCardProvider
    {
        private static readonly CardDefinition HelperSpell = new()
        {
            Code = HelperSpecialSummonSpellCode,
            Type = OcgConstants.TypeSpell,
            Name = "Sandbox Special Summon Helper",
        };

        private static readonly CardDefinition HelperDummy = new()
        {
            Code = HelperDummyMonsterCode,
            Type = OcgConstants.TypeMonster | OcgConstants.TypeNormal,
            Level = 4,
            Attribute = 0x10,
            Race = 0x1UL,
            Attack = 1400,
            Defense = 1000,
            Name = "Sandbox Target Dummy",
        };

        public CardDefinition? TryGetCard(uint code)
        {
            if (code == trialCard.Code) return trialCard;
            if (code == HelperSpecialSummonSpellCode) return HelperSpell;
            if (code == HelperDummyMonsterCode) return HelperDummy;
            return baseCatalog.TryGetCard(code);
        }

        public IEnumerable<CardDefinition> EnumerateKnownCards() => baseCatalog.EnumerateKnownCards();
    }
}
