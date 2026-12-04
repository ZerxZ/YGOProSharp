# YGOProSharp.Native.Edo

`YGOProSharp.Native.Edo` 是面向 [`edo9300/ygopro-core`](https://github.com/edo9300/ygopro-core)（EDOPro / Project Ignis v11 内核）的**独立可选原生与 WebAssembly 构建模块**，产物统一命名为 **`ocgcore_edo`**，可与原版 `YGOProSharp.Native`（`ocgcore`）在同一进程或输出目录中共存。

托管 C# FFI 封装位于 `YGOProSharp.NativeApi.Edo`（基于 `[LibraryImport("ocgcore_edo")]` 与 `[UnmanagedCallersOnly]`），支持每局独立回调、Xoshiro256 种子、64 位种族与规则位（含 Rush Duel / Speed Duel / GOAT / MR1~MR5）以及 `Duel.LoadScript("任意字符串.lua")`。

> [!WARNING]
> **AGPL-3.0-or-later 许可隔离说明**：上游 `edo9300/ygopro-core` 采用 **GNU AGPL-3.0-or-later** 许可。为保持主仓库其余 MIT 模块清晰隔离，本仓库**不提交** `edo9300/ygopro-core` C++ 源码或预编译产物（`YGOProSharp.Native.Edo/ygopro-core/` 与 `YGOProSharp.Native.Edo/lib/` 均已加入 `.gitignore`），仅在本地或 CI 按需拉取构建；如果你打包、链接或对外部署编译后的 `ocgcore_edo` 二进制，请务必遵守 AGPL-3.0-or-later 许可条款。

## 原生构建

本地编译会按需下载 Lua `5.4.8` 并克隆 `edo9300/ygopro-core`，产物输出到 `YGOProSharp.Native.Edo/lib/<rid>/`：

Windows x64 示例：

```powershell
cd YGOProSharp.Native.Edo
xmake f -c -p windows -a x64 -m release -y
xmake build ocgcore_edo
```

Linux x64 / arm64 示例：

```bash
cd YGOProSharp.Native.Edo
xmake f -c -p linux -a x64 -m release -y
xmake build ocgcore_edo
```

Android 64 位（`arm64-v8a` / `x86_64`，静态链接 `c++_static` + 16 KB 页对齐）示例：

```bash
cd YGOProSharp.Native.Edo
xmake f -c -p android -a arm64-v8a --ndk="$ANDROID_NDK_HOME" --ndk_sdkver=21 -m release -y
xmake build ocgcore_edo
```

## WebAssembly 构建与打包

使用 **Emscripten `3.1.56`** 与 `-fwasm-exceptions`（满足 `edo9300/ygopro-core` 的 `check_lua_stack_unwinding` 异常展开校验并与 .NET 10 `browser-wasm` ABI 对齐），同时产出：

- `lib/browser-wasm/libocgcore_edo.a`（供 `.NET browser-wasm` / Blazor WebAssembly 自动通过 `<NativeFileReference>` 静态链接）
- `wasm/dist/ocgcore_edo.mjs` + `wasm/dist/ocgcore_edo.wasm`（供浏览器 / Web Worker / Node.js 使用）

```bash
cd YGOProSharp.Native.Edo
xmake f -c -p wasm -a wasm32 -m release --emsdk="$EMSDK" -y
xmake build ocgcore_edo ocgcore_edo-wasm
node wasm/smoke-test.mjs

# 打包为 artifacts/wasm-edo/ocgcore-edo-wasm.zip
xmake pack-wasm -P YGOProSharp.Native.Edo --skip-build -o artifacts/wasm-edo
```

## Browser / Node.js (ESM) 调用示例

```js
import {
  EdoDuelFlags,
  EdoDuelStatus,
  EdoLocation,
  EdoPosition,
  createEdoOcgCoreRuntime
} from './wasm/index.mjs';

const runtime = await createEdoOcgCoreRuntime();
const duel = runtime.createDuel({
  seed: [1n, 2n, 3n, 4n],
  flags: EdoDuelFlags.ModeMr5,
  cardReader: (code) => cardMap.get(code) ?? null,
  scriptReader: (name) => scriptMap.get(name) ?? null, // 支持 c数字.lua 与 Duel.LoadScript("任意字符串.lua")
  logHandler: (msg, type) => console.warn(`[edo:${type}] ${msg}`)
});
```

## C# (`YGOProSharp.NativeApi.Edo`) 调用示例

```csharp
using System.Text;
using YGOProSharp.NativeApi.Edo;

var (major, minor) = EdoDuelSession.GetVersion();

using EdoDuelSession duel = EdoDuelSession.Create(new EdoDuelOptions
{
    Flags = EdoDuelFlags.ModeMr5,
    CardReader = code => cardDb.TryGetValue(code, out EdoCardData? c) ? c : null,
    ScriptReader = name => scripts.TryGetValue(name, out string? lua) ? Encoding.UTF8.GetBytes(lua) : null,
    LogHandler = (msg, type) => { /* ... */ }
});

duel.AddCard(89631139, team: 0, controller: 0, EdoLocation.Deck);
duel.Start();
EdoDuelStatus status = duel.Process();
IReadOnlyList<EdoMessageFrame> frames = duel.GetMessageFrames();
```
