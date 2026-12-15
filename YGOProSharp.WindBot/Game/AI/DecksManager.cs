using System;
using System.Collections.Generic;
using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI
{
    public static partial class DecksManager
    {
        internal readonly record struct DeckEntry(
            string Name,
            string Deck,
            string Level,
            Func<GameAI, Duel, Executor> Factory);

        internal static readonly DeckEntry[] BuiltIns = CreateGeneratedDecks();

        public sealed record DeckCatalogItem(
            string Name,
            string File,
            string Level,
            string Kind,
            string ScriptName,
            bool AllowOverride);

        // 兼容直接调用静态 API 的宿主，服务实例自行持有注册表。
        private static DeckRegistry Registry => BotRuntime.Current.Decks;

        // 保留预热入口。生成的内置目录在首次创建注册表时只构建一次。
        public static void Init() => _ = Registry;
        public static void ConfigureLua(ILuaRuntime runtime, ILuaScriptSourceProvider scriptProvider = null,
            bool preferLuaDecks = false, bool throwOnScriptError = false) =>
            Registry.ConfigureLua(runtime, scriptProvider, preferLuaDecks, throwOnScriptError);

        public static void RegisterLuaDeck(LuaDeckDescriptor descriptor) => Registry.RegisterLuaDeck(descriptor);
        public static void RegisterLuaDecks(IEnumerable<LuaDeckDescriptor> descriptors) => Registry.RegisterLuaDecks(descriptors);
        public static bool UnregisterLuaDeck(string name) => Registry.UnregisterLuaDeck(name);
        public static void ClearLuaDecks() => Registry.ClearLuaDecks();
        public static void ResetLua() => Registry.ResetLua();
        public static bool HasLuaRuntime => Registry.HasLuaRuntime;

        public static IReadOnlyList<DeckCatalogItem> GetRegisteredDecks() => Registry.GetRegisteredDecks();
        public static IReadOnlyList<string> GetRegisteredDeckNames() => Registry.GetRegisteredDeckNames();
        public static Executor Instantiate(GameAI ai, Duel duel) => ai.Game.Runtime.Decks.Instantiate(ai, duel);
    }
}
