# YGOProSharp.Native.Kcg (`ocgcore_kcg`)

> **许可证说明（AGPL-3.0-or-later）**
> 本模块在构建期克隆并编译 [`knight00/ocgcore-KCG`](https://github.com/knight00/ocgcore-KCG)（基于 `edo9300/ygopro-core` 的 KCG / DIY 扩展版），与本仓库整体一致，均遵循 **GNU Affero General Public License v3.0 or later (`AGPL-3.0-or-later`)**（详见根目录 [`COPYING`](../COPYING) 与 [`LICENSE`](../LICENSE)）。

## 特性概览

- **三核同进程并存**：产出动态库/静态库统一命名为 `ocgcore_kcg`（`ocgcore_kcg.dll` / `libocgcore_kcg.so` / `libocgcore_kcg.dylib` / `libocgcore_kcg.a` / `ocgcore_kcg.mjs` + `.wasm`），可与 `YGOProSharp.Native` (`ocgcore`) 和 `YGOProSharp.Native.Edo` (`ocgcore_edo`) 在同一进程内并存运行。
- **完整支持 KCG / DIY C ABI 扩展**：
  - `OCG_CardData` 支持有符号 `int32_t level`（黑暗同调等负数等级）与尾部 `uint32_t ot`。
  - 支持 `ATTRIBUTE_HADES (0x80)`、`DUEL_TAG_NOSWAP (0x2000000000)`、`MSG_CHANGE (200)`、`MSG_PICCHANGE (201)` 等 KCG 扩展常量。
  - 内置 `shim/ocgcore_kcg_ext.cpp` 跨 C ABI 管理 `OCG_DuelOptions::payload5`（`cards_data` 随机卡池字典），同时保证 `Duel.GetRandomGroup` 可用且 `OCG_DestroyDuel` 零空指针崩溃与零内存泄漏。
- **C++ 模式编译 Lua 5.4.8**：严格满足 `check_lua_stack_unwinding` 栈展开校验；在 WebAssembly 下默认启用 `-fwasm-exceptions`。

## 本地构建

```bash
cd YGOProSharp.Native.Kcg

# 桌面端原生动态库 (win-x64 / linux-x64 / osx-arm64 等)
xmake f -m release -y
xmake build ocgcore_kcg

# Android 64-bit (arm64-v8a / x86_64)
xmake pack-android

# WebAssembly (ESM + .NET browser-wasm libocgcore_kcg.a)
xmake f -p wasm -a wasm32 -m release -y
xmake build ocgcore_kcg ocgcore_kcg-wasm
node wasm/smoke-test.mjs
xmake pack-wasm --skip-build
```

托管 C# P/Invoke 与多局安全封装见 [`YGOProSharp.NativeApi.Kcg`](../YGOProSharp.NativeApi.Kcg)。
