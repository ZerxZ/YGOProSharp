using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace YGOProSharp.Core
{
    public class Banlist
    {
        // O(1) 数量索引，避免卡组校验时对 4 个 List 做线性 Contains 扫描。
        private readonly Dictionary<int, int> _quantities = new();

        public IList<int> BannedIds { get; private set; }
        public IList<int> LimitedIds { get; private set; }
        public IList<int> SemiLimitedIds { get; private set; }
        public IList<int> UnlimitedIds { get; private set; }
        public bool WhitelistOnly { get; private set; }
        public uint Hash { get; private set; }
        public string Name { get; }

        public Banlist(string name = "")
        {
            Name = name;
            BannedIds = new List<int>();
            LimitedIds = new List<int>();
            SemiLimitedIds = new List<int>();
            UnlimitedIds = new List<int>();
            WhitelistOnly = false;
            Hash = 0x7dfcee6a;
        }

        /// <summary>
        /// 异画卡卡密偏移阈值（参考 EDOPro <c>CARD_ARTWORK_VERSIONS_OFFSET</c> 约定：<c>|id - alias| &lt; 10</c> 视为纯异画版本）。
        /// </summary>
        public const int ArtworkVersionOffset = 10;

        public static bool IsArtworkVariant(int cardId, int alias) =>
            alias > 0 && Math.Abs(cardId - alias) < ArtworkVersionOffset;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetQuantity(int cardId)
        {
            if (_quantities.TryGetValue(cardId, out int quantity))
                return quantity;

            return WhitelistOnly ? 0 : 3;
        }

        /// <summary>
        /// 按卡密与别名查询最大可投入数量：
        /// 在 <see cref="WhitelistOnly"/>（<c>$whitelist</c>）模式下，仅当 <paramref name="alias"/> 属于同卡异画区间
        /// （<see cref="IsArtworkVariant"/>）时才继承别名配额，防止“规则上视为同名”的其他卡绕过白名单。
        /// </summary>
        public int GetQuantity(int cardId, int alias)
        {
            if (_quantities.TryGetValue(cardId, out int direct))
                return direct;

            if (alias > 0 && (!WhitelistOnly || IsArtworkVariant(cardId, alias)))
            {
                if (_quantities.TryGetValue(alias, out int aliasQuantity))
                    return aliasQuantity;
            }

            return WhitelistOnly ? 0 : 3;
        }

        public void EnableWhitelistMode()
        {
            if (WhitelistOnly)
                return;
            WhitelistOnly = true;
            Hash ^= 0x0f0f0f0f;
        }

        public void Add(int cardId, int quantity)
        {
            if (quantity < 0 || quantity > 3)
                return;
            switch (quantity)
            {
                case 0:
                    BannedIds.Add(cardId);
                    break;
                case 1:
                    LimitedIds.Add(cardId);
                    break;
                case 2:
                    SemiLimitedIds.Add(cardId);
                    break;
                case 3:
                    UnlimitedIds.Add(cardId);
                    break;
            }
            // 与原 GetQuantity 优先级一致（Banned < Limited < SemiLimited < Unlimited）。
            if (!_quantities.TryGetValue(cardId, out int existing) || quantity < existing)
                _quantities[cardId] = quantity;

            uint code = (uint)cardId;
            Hash = Hash ^ ((code << 18) | (code >> 14)) ^ ((code << (27 + quantity)) | (code >> (5 - quantity)));
        }
    }
}
