using System;
using YGOProSharp.Protocol;

namespace WindBot
{
    public class WindBotInfo
    {
        /// <summary>可选的本地评分策略。未启用或没有建议时走原卡组执行器。</summary>
        public WindBotPlayer Strategy { get; set; }
        /// <summary>设置后只观察战术建议。实际出牌完全由原卡组执行器决定。</summary>
        public Action<BotSuggestion> StrategyPreview { get; set; }
        /// <summary>按大厅席位授权的可选单局顾问，默认关闭。预览与 Tag 对局不启用。</summary>
        public BotAdvisor Advisor { get; set; }
        internal bool IsLocalDuel { get; private set; }

        // 手动推进没有后台发送循环。复制配置以免修改宿主的聊天设置。
        internal WindBotInfo ForManualPump()
        {
            var copy = (WindBotInfo)MemberwiseClone();
            copy.ChatIntervalMilliseconds ??= 0;
            copy.DuelStartChatDelayMilliseconds ??= 0;
            return copy;
        }

        internal WindBotInfo ForLocalDuel(int version)
        {
            var copy = ForManualPump();
            copy.IsLocalDuel = true;
            copy.Name = string.IsNullOrWhiteSpace(Name) ? "WindBot" : Name;
            copy.Version = version;
            copy.HostInfo = string.Empty;
            return copy;
        }

        public string Name { get; set; }
        public string Deck { get; set; }
        public string DeckFile { get; set; }

        /// <summary>提供内存卡组后跳过文件查找，Deck 仍用于选择执行器。</summary>
        public YGOProSharp.Core.YdkDeckData DeckData { get; set; }
        public string Dialog { get; set; }

        /// <summary>
        /// 可选的 Bot 级本地化区域标识（如 <c>zh-CN</c>、<c>zh-TW</c>、<c>en-US</c>）。
        /// 未指定时自动回退到 <see cref="WindBotRuntime.Locale"/>。
        /// </summary>
        public string Locale { get; set; }

        public string Host { get; set; }
        public int Port { get; set; }
        public string HostInfo { get; set; }
        /// <summary>
        /// 外部服务端支持 30 单元 CTOS_JOIN_GAME 时可启用。内存直连自动启用，短房名始终按旧格式发送。
        /// </summary>
        public bool ExtendedJoinGame { get; set; }
        public int Version { get; set; }
        public int Hand { get; set; }
        public bool Debug { get; set; }
        public bool Chat { get; set; }

        /// <summary>
        /// 可选的 Bot 级连续聊天最小间隔（毫秒）。未指定（<c>null</c>）时跟随 <see cref="WindBotRuntime.ChatIntervalMilliseconds"/>；设为 <c>0</c> 表示立即发送不节流。
        /// </summary>
        public int? ChatIntervalMilliseconds { get; set; }

        /// <summary>
        /// 可选的开局（<c>GameMessage.Start</c>）首条聊天延迟（毫秒），用于等待客户端完成对局场景加载后再推送首回合台词。未指定时跟随 <see cref="WindBotRuntime.DuelStartChatDelayMilliseconds"/>。
        /// </summary>
        public int? DuelStartChatDelayMilliseconds { get; set; }

        /// <summary>
        /// 可选的待发送聊天队列上限（超出时丢弃最旧消息，防止长连招积压过久）。未指定时跟随 <see cref="WindBotRuntime.MaxQueuedChatMessages"/>。
        /// </summary>
        public int? MaxQueuedChatMessages { get; set; }

        /// <summary>
        /// 是否启用 WebSocket 传输。当 <see cref="Host"/> 本身以 <c>ws://</c> 或 <c>wss://</c> 开头时会自动启用。
        /// </summary>
        public bool UseWebSocket { get; set; }

        /// <summary>
        /// 配合 <see cref="UseWebSocket"/> 使用：true 表示使用 <c>wss://</c>，false 表示 <c>ws://</c>。
        /// </summary>
        public bool WebSocketUseWss { get; set; }

        /// <summary>
        /// 配合 <see cref="UseWebSocket"/> 使用的可选 WebSocket 路径（例如 <c>/ws</c>）。
        /// </summary>
        public string WebSocketPath { get; set; }

        /// <summary>
        /// WebSocket 分帧模式：默认 <see cref="WebSocketFramingMode.LengthPrefixed"/>（2 字节长度头），
        /// 也支持 <see cref="WebSocketFramingMode.MessagePerPacket"/>（单条 WS Binary 消息即单包）。
        /// </summary>
        public WebSocketFramingMode WebSocketFramingMode { get; set; }

        public WindBotInfo()
        {
            Name = "WindBot";
            Deck = null;
            DeckFile = null;
            Dialog = "default";
            Locale = null;
            Host = "127.0.0.1";
            Port = 7911;
            HostInfo = "";
            Version = 0x1362;
            Hand = 0;
            Debug = false;
            Chat = true;
            UseWebSocket = false;
            WebSocketUseWss = false;
            WebSocketPath = null;
            WebSocketFramingMode = WebSocketFramingMode.LengthPrefixed;
        }
    }
}

