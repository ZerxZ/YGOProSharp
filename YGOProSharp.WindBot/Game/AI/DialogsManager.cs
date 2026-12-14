using System;
using System.Collections.Generic;
using WindBot.Game.AI.Lua;
using YGOProSharp.Abstractions.Scripting;

namespace WindBot.Game.AI
{
    /// <summary>
    /// WindBot Lua 对话管理器（与 <see cref="DecksManager"/> 对齐）。
    /// 负责装配泛用 <see cref="ILuaRuntime"/>、对话脚本源码提供者与静态注册的 <see cref="LuaDialogDescriptor"/>。
    /// </summary>
    public static class DialogsManager
    {
        private static DialogRegistry Registry => BotRuntime.Current.Dialogs;

        public static void ConfigureLua(ILuaRuntime runtime, ILuaScriptSourceProvider scriptProvider = null,
            bool preferLuaDialogs = false, bool throwOnScriptError = false) =>
            Registry.ConfigureLua(runtime, scriptProvider, preferLuaDialogs, throwOnScriptError);

        public static void RegisterLuaDialog(LuaDialogDescriptor descriptor) => Registry.RegisterLuaDialog(descriptor);
        public static void RegisterLuaDialogs(IEnumerable<LuaDialogDescriptor> descriptors) => Registry.RegisterLuaDialogs(descriptors);
        public static bool UnregisterLuaDialog(string name) => Registry.UnregisterLuaDialog(name);
        public static void ClearLuaDialogs() => Registry.ClearLuaDialogs();
        public static void ResetLua() => Registry.ResetLua();
        public static bool HasLuaRuntime => Registry.HasLuaRuntime;
        public static IReadOnlyList<LuaDialogDescriptor> GetRegisteredLuaDialogs() => Registry.GetRegisteredLuaDialogs();
    }
}
