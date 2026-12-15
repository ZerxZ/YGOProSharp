using System;
using System.Collections.Generic;
using WindBot.Game;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace WindBot.Game.AI
{
    /// <summary>
    /// WindBot 多自然语言（i18n）规范化、系统提示、阶段/区域名称及 <see cref="HintMsg"/> 本地化中心。
    /// 原生内置 <c>zh-CN</c>、<c>zh-TW</c>、<c>ja-JP</c>、<c>en-US</c>、<c>ko-KR</c> 五语种映射与 BCP-47 主语言回退链。
    /// </summary>
    public static class WindBotLocalization
    {
        public const string ZhCn = "zh-CN";
        public const string ZhTw = "zh-TW";
        public const string JaJp = "ja-JP";
        public const string EnUs = "en-US";
        public const string KoKr = "ko-KR";

        private static readonly string[] SupportedLocalesList =
        {
            ZhCn,
            ZhTw,
            JaJp,
            EnUs,
            KoKr
        };

        public static IReadOnlyList<string> SupportedLocales => SupportedLocalesList;

        /// <summary>
        /// 将区域标识或常见别名规范化为标准 BCP-47 标签（如 <c>zh_cn</c>/<c>chs</c> -> <c>zh-CN</c>，<c>jp</c>/<c>ja</c> -> <c>ja-JP</c>，<c>kr</c>/<c>ko</c> -> <c>ko-KR</c>）。
        /// </summary>
        public static string NormalizeLocale(string locale)
        {
            if (string.IsNullOrWhiteSpace(locale))
                return null;

            string cleaned = locale.Trim().Replace('_', '-');
            return cleaned.ToLowerInvariant() switch
            {
                "zh" or "zh-cn" or "zh-hans" or "zh-sg" or "chs" or "cn" or "sc" => ZhCn,
                "zh-tw" or "zh-hk" or "zh-mo" or "zh-hant" or "cht" or "tw" or "hk" or "tc" => ZhTw,
                "ja" or "ja-jp" or "jp" or "jpn" => JaJp,
                "ko" or "ko-kr" or "kr" or "kor" => KoKr,
                "en" or "en-us" or "en-gb" or "en-au" or "eng" => EnUs,
                _ => cleaned
            };
        }

        /// <summary>
        /// 提取主语言前缀（如 <c>ja-JP</c> -> <c>ja</c>）。
        /// </summary>
        public static string GetPrimaryLanguage(string locale)
        {
            string normalized = NormalizeLocale(locale);
            if (string.IsNullOrEmpty(normalized))
                return "en";

            int dash = normalized.IndexOf('-');
            return dash > 0 ? normalized.Substring(0, dash).ToLowerInvariant() : normalized.ToLowerInvariant();
        }

        /// <summary>
        /// 生成从精确区域到主语言的候选查找序列（例如 <c>ja-JP</c> -> <c>["ja-JP", "ja"]</c>）。
        /// </summary>
        public static IReadOnlyList<string> ExpandLocaleFallbackKeys(string locale)
        {
            if (string.IsNullOrWhiteSpace(locale))
                return Array.Empty<string>();

            string raw = locale.Trim().Replace('_', '-');
            string canonical = NormalizeLocale(raw);
            string primary = GetPrimaryLanguage(canonical);

            List<string> keys = new List<string>(3);
            AddUnique(keys, canonical);
            AddUnique(keys, raw);
            AddUnique(keys, primary);
            return keys;
        }

        public static string GetFacedownMonsterName(string locale)
        {
            return ResolveLanguageBucket(locale) switch
            {
                ZhCn => "里侧表示怪兽",
                ZhTw => "裏側表示怪獸",
                JaJp => "裏側表示モンスター",
                KoKr => "뒷면 표시 몬스터",
                _ => "monster"
            };
        }

        public static string GetSorryMessage(string locale)
        {
            return ResolveLanguageBucket(locale) switch
            {
                ZhCn => "抱歉，AI 思考时发生了异常。",
                ZhTw => "抱歉，AI 思考時發生了異常。",
                JaJp => "すみません、AI処理中にエラーが発生しました。",
                KoKr => "죄송합니다. AI 처리 중 오류가 발생했습니다.",
                _ => "Sorry, an error occurs."
            };
        }

        public static string GetDeckIllegalMessage(string locale)
        {
            return ResolveLanguageBucket(locale) switch
            {
                ZhCn => "卡组校验未通过，请检查服务端与 WindBot 的卡库版本是否一致。",
                ZhTw => "牌組校驗未通過，請檢查伺服器與 WindBot 的卡庫版本是否一致。",
                JaJp => "デッキエラーが発生しました。サーバーとWindBotのカードデータベースを確認してください。",
                KoKr => "덱 오류가 발생했습니다. 서버와 WindBot의 카드 데이터베이스를 확인해 주세요.",
                _ => "Deck illegal. Please check the database of your YGOPro and WindBot."
            };
        }

        public static string FormatPhase(DuelPhase phase, string locale)
        {
            string bucket = ResolveLanguageBucket(locale);
            return phase switch
            {
                DuelPhase.Draw => Pick(bucket, "抽卡阶段", "抽牌階段", "ドローフェイズ", "드로우 페이즈", "Draw Phase"),
                DuelPhase.Standby => Pick(bucket, "准备阶段", "準備階段", "スタンバイフェイズ", "스탠바이 페이즈", "Standby Phase"),
                DuelPhase.Main1 => Pick(bucket, "主要阶段1", "主要階段1", "メインフェイズ1", "메인 페이즈 1", "Main Phase 1"),
                DuelPhase.BattleStart or DuelPhase.BattleStep or DuelPhase.Damage or DuelPhase.DamageCal or DuelPhase.Battle =>
                    Pick(bucket, "战斗阶段", "戰鬥階段", "バトルフェイズ", "배틀 페이즈", "Battle Phase"),
                DuelPhase.Main2 => Pick(bucket, "主要阶段2", "主要階段2", "メインフェイズ2", "메인 페이즈 2", "Main Phase 2"),
                DuelPhase.End => Pick(bucket, "结束阶段", "結束階段", "エンドフェイズ", "엔드 페이즈", "End Phase"),
                _ => phase.ToString()
            };
        }

        public static string FormatLocation(CardLocation location, string locale)
        {
            string bucket = ResolveLanguageBucket(locale);
            if ((location & CardLocation.Hand) != 0)
                return Pick(bucket, "手牌", "手牌", "手札", "패", "Hand");
            if ((location & CardLocation.MonsterZone) != 0)
                return Pick(bucket, "怪兽区", "怪獸區", "モンスターゾーン", "몬스터 존", "Monster Zone");
            if ((location & CardLocation.SpellZone) != 0)
                return Pick(bucket, "魔陷区", "魔陷區", "魔法＆罠ゾーン", "마법 & 함정 존", "Spell/Trap Zone");
            if ((location & CardLocation.Grave) != 0)
                return Pick(bucket, "墓地", "墓地", "墓地", "묘지", "Graveyard");
            if ((location & CardLocation.Removed) != 0)
                return Pick(bucket, "除外状态", "除外狀態", "除外状態", "제외 상태", "Banished");
            if ((location & CardLocation.Extra) != 0)
                return Pick(bucket, "额外卡组", "額外牌組", "EXデッキ", "엑스트라 덱", "Extra Deck");
            if ((location & CardLocation.Deck) != 0)
                return Pick(bucket, "卡组", "牌組", "デッキ", "덱", "Main Deck");
            return location.ToString();
        }

        public static string FormatHintMsg(int hintCode, string locale)
        {
            string bucket = ResolveLanguageBucket(locale);
            return hintCode switch
            {
                HintMsg.Select => Pick(bucket, "请选择卡片", "請選擇卡片", "カードを選択", "카드를 선택", "Select card(s)"),
                HintMsg.OperateCard => Pick(bucket, "选择要操作的卡片", "選擇要操作的卡片", "処理するカードを選択", "처리할 카드를 선택", "Select card to operate"),
                HintMsg.Release or HintMsg.Tribute => Pick(bucket, "选择要解放的卡片", "選擇要解放的卡片", "リリースするカードを選択", "릴리스할 카드를 선택", "Select card(s) to Tribute"),
                HintMsg.Destroy => Pick(bucket, "选择要破坏的卡片", "選擇要破壞的卡片", "破壊するカードを選択", "파괴할 카드를 선택", "Select card(s) to destroy"),
                HintMsg.Remove => Pick(bucket, "选择要除外的卡片", "選擇要除外的卡片", "除外するカードを選択", "제외할 카드를 선택", "Select card(s) to banish"),
                HintMsg.ToGrave => Pick(bucket, "选择送去墓地的卡片", "選擇送去墓地的卡片", "墓地へ送るカードを選択", "묘지로 보낼 카드를 선택", "Select card(s) to send to GY"),
                HintMsg.AddToHand => Pick(bucket, "选择加入手牌的卡片", "選擇加入手牌的卡片", "手札に加えるカードを選択", "패에 넣을 카드를 선택", "Select card(s) to add to hand"),
                HintMsg.ReturnToHand => Pick(bucket, "选择返回手牌的卡片", "選擇返回手牌的卡片", "手札に戻すカードを選択", "패로 되돌릴 카드를 선택", "Select card(s) to return to hand"),
                HintMsg.ToDeck => Pick(bucket, "选择返回卡组的卡片", "選擇返回牌組的卡片", "デッキに戻すカードを選択", "덱으로 되돌릴 카드를 선택", "Select card(s) to shuffle into Deck"),
                HintMsg.SpSummon => Pick(bucket, "选择特殊召唤的怪兽", "選擇特殊召喚的怪獸", "特殊召喚するモンスターを選択", "특수 소환할 몬스터를 선택", "Select monster(s) to Special Summon"),
                HintMsg.FusionMaterial => Pick(bucket, "选择融合素材", "選擇融合素材", "融合素材を選択", "융합 소재를 선택", "Select Fusion Material(s)"),
                HintMsg.SynchroMaterial => Pick(bucket, "选择同调素材", "選擇同步素材", "S素材を選択", "싱크로 소재를 선택", "Select Synchro Material(s)"),
                HintMsg.XyzMaterial => Pick(bucket, "选择超量素材", "選擇超量素材", "X素材を選択", "엑시즈 소재를 선택", "Select Xyz Material(s)"),
                HintMsg.LinkMaterial => Pick(bucket, "选择连接素材", "選擇連結素材", "L素材を選択", "링크 소재를 선택", "Select Link Material(s)"),
                HintMsg.Disable => Pick(bucket, "选择要无效效果的卡片", "選擇要無效效果的卡片", "効果を無効にするカードを選択", "효과를 무효로 할 카드를 선택", "Select card(s) to negate"),
                HintMsg.Discard => Pick(bucket, "选择要丢弃的手牌", "選擇要捨棄的手牌", "捨てる手札を選択", "버릴 패를 선택", "Select card(s) to discard"),
                HintMsg.AttackTarget => Pick(bucket, "选择攻击目标", "選擇攻擊目標", "攻撃対象を選択", "공격 대상을 선택", "Select attack target"),
                HintMsg.Target => Pick(bucket, "选择效果对象", "選擇效果對象", "対象を選択", "대상을 선택", "Select target(s)"),
                HintMsg.Effect => Pick(bucket, "选择要发动的效果", "選擇要發動的效果", "発動する効果を選択", "발동할 효과를 선택", "Select effect to activate"),
                _ => $"Hint#{hintCode}"
            };
        }

        private static string ResolveLanguageBucket(string locale)
        {
            string normalized = NormalizeLocale(locale);
            if (string.IsNullOrEmpty(normalized))
                return EnUs;

            if (string.Equals(normalized, ZhTw, StringComparison.OrdinalIgnoreCase))
                return ZhTw;
            if (normalized.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                return ZhCn;
            if (normalized.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
                return JaJp;
            if (normalized.StartsWith("ko", StringComparison.OrdinalIgnoreCase))
                return KoKr;
            return EnUs;
        }

        private static string Pick(string bucket, string zhCn, string zhTw, string jaJp, string koKr, string enUs)
        {
            return bucket switch
            {
                ZhCn => zhCn,
                ZhTw => zhTw,
                JaJp => jaJp,
                KoKr => koKr,
                _ => enUs
            };
        }

        private static void AddUnique(List<string> list, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase))
                    return;
            }

            list.Add(value);
        }
    }

    /// <summary>
    /// 注入给 Lua 卡组与 Lua 对话脚本的本地化辅助对象（<c>I18n</c>）。
    /// </summary>
    public sealed class LuaI18nHelper
    {
        private readonly GameClient _game;
        private readonly string _dialogLocale;

        public LuaI18nHelper(GameClient game) : this(game, null) { }

        internal LuaI18nHelper(GameClient game, string dialogLocale)
        {
            _game = game;
            _dialogLocale = dialogLocale;
        }

        public string Locale => WindBotLocalization.NormalizeLocale(_dialogLocale)
            ?? WindBotLocalization.NormalizeLocale(_game == null ? WindBotRuntime.Locale : _game.Locale ?? _game.Runtime.Locale)
            ?? WindBotLocalization.EnUs;

        public string CardName(int cardId)
        {
            if (_game == null)
                return CardDatabase.GetLocalizedName(cardId, Locale);
            return string.IsNullOrWhiteSpace(_dialogLocale)
                ? _game.ResolveCardName(cardId)
                : _game.ResolveCardName(cardId, null, _dialogLocale);
        }

        public string FacedownName() => WindBotLocalization.GetFacedownMonsterName(Locale);

        public string Phase(int phase) => WindBotLocalization.FormatPhase((DuelPhase)phase, Locale);

        public string Location(int location) => WindBotLocalization.FormatLocation((CardLocation)location, Locale);

        public string Hint(int hintCode) => WindBotLocalization.FormatHintMsg(hintCode, Locale);
    }
}
