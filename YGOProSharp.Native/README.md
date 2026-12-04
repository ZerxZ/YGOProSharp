# YGOProSharp.Native

`YGOProSharp.Native` 是 YGOProSharp 的原生运行时（native runtime）项目。它只负责构建、保存和打包 `ocgcore` 原生库（桌面/Android 动态库以及 WebAssembly `.wasm` / `.NET browser-wasm` 静态归档），不提供托管业务 API。

托管调用入口位于 `YGOProSharp.NativeApi`：它封装 `ocgapi.h` 的 raw binding、native handle、callback pinning 和 unsafe buffer。业务层应依赖 `YGOProSharp.Abstractions` / `YGOProSharp.NativeApi` 暴露的安全托管接口，不应直接调用 `ygopro-core`。

## 来源

- `ygopro-core`: <https://github.com/Fluorohydride/ygopro-core>
- Lua: <https://www.lua.org/>

`YGOProSharp.Native/ygopro-core` 是上游 `Fluorohydride/ygopro-core` 源码副本，也是本项目构建 `ocgcore` 的输入目录。`xmake.lua` 会把该目录下的 C++ 源码和 Lua 静态库一起编译成动态库。

## Runtime Assets

NuGet 包遵循标准 .NET native runtime asset 布局：

```text
runtimes/<rid>/native/
```

| RID | Android ABI | 原生文件 |
|---|---|---|
| `win-x64` | - | `ocgcore.dll` |
| `win-arm64` | - | `ocgcore.dll` |
| `linux-x64` | - | `libocgcore.so` |
| `linux-arm64` | - | `libocgcore.so` |
| `osx-x64` | - | `libocgcore.dylib` |
| `osx-arm64` | - | `libocgcore.dylib` |
| `android-arm64` | `arm64-v8a` | `libocgcore.so` |
| `android-x64` | `x86_64` | `libocgcore.so` |
| `browser-wasm` | - | `libocgcore.a`（`.NET browser-wasm` 静态归档，已合并 `lua-5.4.8`） |

本地构建产物会先输出到：

```text
YGOProSharp.Native/lib/<rid>/
```

打包时，`YGOProSharp.Native.csproj` 会把这些文件放入 `runtimes/<rid>/native/`，并同步附带 `build/YGOProSharp.Native.targets` 与 `buildTransitive/YGOProSharp.Native.targets`，分别供 `.NET for Android` / MAUI 自动识别 `@(AndroidNativeLibrary)`，以及供 `.NET browser-wasm` / Blazor WebAssembly 自动注入 `@(NativeFileReference)`。

浏览器 / Node.js 直接加载的 ESM 产物输出到：

```text
YGOProSharp.Native/wasm/dist/ocgcore.mjs
YGOProSharp.Native/wasm/dist/ocgcore.wasm
```

该目录不会混入 NuGet `runtimes/`，而是通过 `xmake pack-wasm` 独立打包为 `ocgcore-wasm.zip`。

## 构建与 Android 打包

本项目使用 xmake 构建 native 库。Lua 版本固定为 `5.4.8`，第一次构建时会下载到 `.deps/`。

Windows 示例：

```powershell
cd YGOProSharp.Native
xmake f -c -p windows -a x64 -m release -y
xmake build ocgcore
```

Linux arm64 示例：

```bash
cd YGOProSharp.Native
xmake f -c -p linux -a arm64 -m release -y
xmake build ocgcore
```

Android NDK 64 位交叉编译示例（默认静态链接 `c++_static`、隐藏内部 Lua 符号并启用 Android 15+ `16 KB` 页大小对齐 `-Wl,-z,max-page-size=16384`）：

```bash
cd YGOProSharp.Native
xmake f -c -p android -a arm64-v8a --ndk="$ANDROID_NDK_HOME" --ndk_sdkver=21 -m release -y
xmake build ocgcore
```

一键构建全部 64 位 Android ABI（`arm64-v8a`、`x86_64`）并打包标准 `.aar`（含 Prefab v2 C/C++ 头文件模块）与 `jniLibs` 压缩包：

```bash
# 自动调用 NDK 编译全部 ABI 并生成 artifacts/android/ocgcore-android.aar 与 ocgcore-android-jnilibs.zip
xmake pack-android -P YGOProSharp.Native --ndk="$ANDROID_NDK_HOME" --sdkver=21

# 若 lib/android-*/libocgcore.so 已由 CI 矩阵构建完成，可跳过编译直接打包：
xmake pack-android -P YGOProSharp.Native --skip-build -o artifacts/android
```

打包 NuGet 包（包含桌面端与 `runtimes/android-*/native/libocgcore.so`）：

```bash
dotnet pack YGOProSharp.Native/YGOProSharp.Native.csproj -c Release -o artifacts/nuget
```

### Android 产物接入方式

- **.NET for Android / MAUI / Avalonia Android**：引用 `YGOProSharp.Native`（及托管封装 `YGOProSharp.NativeApi`），`.NET SDK` 会按 `android-arm64` / `android-x64` 自动将 `libocgcore.so` 打包进 APK/AAB 的 `lib/<abi>/`；源码引用场景下 `msbuild/YGOProSharp.Native.targets` 也会自动注入 `<AndroidNativeLibrary Abi="..." />`。
- **Android Studio / Gradle（JNI 或 CMake Prefab）**：将 `ocgcore-android.aar` 放入 `app/libs/` 并在 `build.gradle.kts` 中配置 `implementation(files("libs/ocgcore-android.aar"))`；若在 C++/CMake 中直接调用 `ocgapi.h`，开启 `buildFeatures { prefab = true }` 后即可在 `CMakeLists.txt` 中 `find_package(ocgcore REQUIRED CONFIG)` 并链接 `ocgcore::ocgcore`。
- **Unity / Godot / Flutter / 纯 CMake**：可直接使用 `ocgcore-android.aar`（例如放入 Unity `Assets/Plugins/Android/`），或解压 `ocgcore-android-jnilibs.zip` 获取 `jniLibs/<abi>/libocgcore.so` 与 `include/ocgapi.h`。

## WebAssembly 构建与打包

`YGOProSharp.Native` 同时提供两套 WebAssembly 产物，均使用 **Emscripten `3.1.56`** 与原生 WebAssembly 异常展开（`-fwasm-exceptions`）构建：

- **与 .NET 10 ABI 对齐**：.NET 10 `browser-wasm` 工具链固定绑定 Emscripten `3.1.56` 并默认开启 `WasmEnableExceptionHandling=true`；`lua-5.4.8` 以 C++ 模式编译并直接走 C++ 异常展开（无 `setjmp`/`longjmp` 依赖），因此 `libocgcore.a` 可与 Blazor WebAssembly / `.NET browser-wasm` 零冲突静态链接。
- **双形态输出**：
  - `lib/browser-wasm/libocgcore.a`：合并了 `ocgcore` 与 `lua-5.4.8` 全部 `.o` 的静态归档，随 NuGet `runtimes/browser-wasm/native/libocgcore.a` 发布。
  - `wasm/dist/ocgcore.mjs` + `wasm/dist/ocgcore.wasm`：供浏览器主线程、Web Worker、Electron/WebView 与 Node.js 使用的模块化 ESM 产物，配套 [wasm/index.mjs](wasm/index.mjs) 与 [wasm/index.d.ts](wasm/index.d.ts)。

本地编译与 Node.js 冒烟测试（需提前安装并激活 Emscripten `3.1.56`）：

```bash
cd YGOProSharp.Native
xmake f -c -p wasm -a wasm32 -m release --emsdk="$EMSDK" -y
xmake build ocgcore ocgcore-wasm
node wasm/smoke-test.mjs
```

一键构建并打包 `artifacts/wasm/ocgcore-wasm.zip`（包含 `dist/ocgcore.mjs`、`dist/ocgcore.wasm`、`index.mjs`、`index.d.ts`、`package.json`、`include/*.h` 与 `browser-wasm/libocgcore.a`）：

```bash
# 编译并打包
xmake pack-wasm -P YGOProSharp.Native --emsdk="$EMSDK"

# 若 wasm/dist 与 lib/browser-wasm 已由 CI 构建完成，可跳过编译直接打包：
xmake pack-wasm -P YGOProSharp.Native --skip-build -o artifacts/wasm
```

### WebAssembly 产物接入方式

- **浏览器 / Web Worker / Node.js（ESM + TypeScript）**：

```js
import { createOcgCoreRuntime } from './index.mjs';

const runtime = await createOcgCoreRuntime({
  scriptReader: (name) => scriptMap.get(name) ?? null,
  cardReader: (code) => cardMap.get(code) ?? null,
  messageHandler: (_duel, msgType, log) => {
    console.warn(`[ocgcore:${msgType}] ${log}`);
    return 0;
  }
});

const duel = runtime.createDuelV2([1, 2, 3, 4, 5, 6, 7, 8]);
// ... setPlayerInfo / newCard / startDuel / process / getMessage ...
runtime.endDuel(duel);
runtime.dispose();
```

- **`.NET browser-wasm` / Blazor WebAssembly**：安装 `wasm-tools` workload 并引用 `YGOProSharp.Native`（及 `YGOProSharp.NativeApi`）后，`msbuild/YGOProSharp.Native.targets` 会在 `RuntimeIdentifier == browser-wasm` 或 `TargetPlatformIdentifier == browser` 时自动把 `libocgcore.a` 注入为 `<NativeFileReference>`，与 `OcgCoreImports` 的 `[LibraryImport("ocgcore")]` 静态链接。如需关闭自动注入，可在项目属性中设置 `<YGOProSharpEmbedWasmNativeFromTargets>false</YGOProSharpEmbedWasmNativeFromTargets>`。

> 注意：`ocgcore` 是构建 target，不是 xmake task。若直接执行 `xmake ocgcore` 遇到 `invalid task: ocgcore`，请改用 `xmake build ocgcore` 或 `xmake b ocgcore`。

## ygopro-core 架构

`ygopro-core` 是 OCG/YGOPro 对局规则引擎。它本身不负责网络、房间、卡组校验、数据库文件扫描或客户端协议；这些职责由 YGOProSharp 的 Core / Protocol / Server / NativeApi 层承担。native core 只维护单局 duel 状态，执行 Lua 卡片脚本，并通过 `MSG_*` 消息把状态变化和玩家选择请求交给托管层处理。

```mermaid
flowchart TD
    Host["Managed Host / Server"]
    NativeApi["YGOProSharp.NativeApi"]
    OcgApi["ocgapi.h / ocgapi.cpp"]
    Duel["duel"]
    Field["field + processor"]
    Interpreter["interpreter"]
    LuaScripts["Lua scripts"]
    CardCallback["card_reader callback"]
    ScriptCallback["script_reader callback"]
    MessageCallback["message_handler callback"]
    CardDb["Card database provider"]
    ScriptProvider["Script provider"]

    Host --> NativeApi
    NativeApi --> OcgApi
    OcgApi --> Duel
    Duel --> Field
    Duel --> Interpreter
    Field --> Duel
    Interpreter --> LuaScripts
    Interpreter --> ScriptCallback
    Duel --> CardCallback
    CardCallback --> CardDb
    ScriptCallback --> ScriptProvider
    Interpreter --> MessageCallback
    MessageCallback --> Host
```

主要模块：

| 模块 | 职责 |
|---|---|
| `ocgapi.h` / `ocgapi.cpp` | C ABI 导出层。注册 `script_reader`、`card_reader`、`message_handler`，创建/销毁 duel，推进对局，查询场面，收发玩家响应。 |
| `duel.*` | 单局对局容器。持有 `interpreter`、`field`、随机数生成器、消息缓冲区，以及 card/group/effect 对象集合。 |
| `field.*` | 场地和双方玩家状态。保存生命值、手牌、主卡组、额外卡组、墓地、除外区、怪兽区、魔陷区、连锁和阶段等运行时状态。 |
| `processor.cpp` | 对局状态机。按 `PROCESSOR_*` 单元推进回合、阶段、连锁、召唤、战斗、伤害和玩家选择流程。 |
| `playerop.cpp` | 玩家操作请求与响应校验，例如选择卡、选择连锁、选择位置、宣言种族/属性/卡名等。 |
| `operations.cpp` | 具体规则动作，例如抽卡、移动、破坏、送墓、除外、召唤、特殊召唤、伤害和恢复。 |
| `card.*` / `card_data.h` | 卡片运行时对象和原始数据结构。`card_data` 与托管层 `OcgCardData` 对齐。 |
| `effect.*` / `effectset.h` | 效果对象、效果集合、发动条件、计数限制、reset 逻辑和目标关系。 |
| `group.*` | Lua 和规则流程中使用的卡片集合。 |
| `interpreter.*` | Lua 运行时封装。加载全局脚本和卡片脚本，注册 card/group/effect/duel/debug 库，调用 Lua condition/cost/target/operation。 |
| `libcard.cpp` / `libduel.cpp` / `libeffect.cpp` / `libgroup.cpp` / `libdebug.cpp` | 暴露给 Lua 卡片脚本的 C API。脚本通过这些函数读写 duel、card、effect、group 状态。 |
| `common.h` / `buffer.h` / `mtrandom.h` / `sort.h` | 常量、消息编号、buffer 编码、随机数和排序工具。 |

## 对局调用流程

```mermaid
sequenceDiagram
    participant Managed as NativeApi / Server
    participant Ocg as ocgapi.cpp
    participant D as duel
    participant F as field / processor
    participant L as interpreter / Lua

    Managed->>Ocg: set_script_reader / set_card_reader / set_message_handler
    Managed->>Ocg: create_duel_v2(seed[8])
    Ocg->>D: new duel
    D->>L: create interpreter
    D->>F: create field
    Managed->>Ocg: set_player_info
    Managed->>Ocg: new_card / new_tag_card
    Managed->>Ocg: start_duel(options)
    Ocg->>F: push PROCESSOR_TURN
    loop duel loop
        Managed->>Ocg: process()
        Ocg->>F: field::process()
        F->>L: call Lua callbacks
        F->>D: write MSG_* to message_buffer
        Ocg-->>Managed: PROCESSOR_* state
        Managed->>Ocg: get_message()
        Managed->>Ocg: set_responsei / set_responseb
    end
    Managed->>Ocg: query_card / query_field_card / query_field_info
    Managed->>Ocg: end_duel()
    Ocg->>D: delete duel and owned objects
```

流程说明：

1. 托管层先注册 `set_script_reader`、`set_card_reader`、`set_message_handler`。
2. 默认通过 `create_duel_v2(seed[8])` 创建 duel，初始化 `interpreter` 和 `field`。
3. 通过 `set_player_info` 设置 LP、初手、抽卡数，再用 `new_card` / `new_tag_card` 装载卡组。
4. `start_duel(options)` 开局，core 抽初手并压入 `PROCESSOR_TURN`。
5. 托管层循环调用 `process()`，core 推进 `field::process()` 并把 `MSG_*` 写入 `duel::message_buffer`。
6. 当 core 需要玩家响应时，托管层读取 `get_message()`，向客户端请求选择，再用 `set_responsei()` / `set_responseb()` 回填。
7. 需要场面快照时，托管层通过 `query_card()`、`query_field_card()`、`query_field_info()` 查询。
8. 对局结束时必须调用 `end_duel()`，释放 native duel 管理的 card/group/effect/field/interpreter。

## Lua API 类型文档

`lua-api/` 目录提供给 LuaLS / EmmyLua 使用的卡片脚本 API 描述，并通过 Xmake 本地 task 生成：

- [lua-api/README.md](lua-api/README.md)：使用方式、调用约定和维护规则。
- [lua-api/ygopro-core.lua](lua-api/ygopro-core.lua)：完整 `Card` / `Effect` / `Group` / `Duel` / `Debug` 类型声明。
- [lua-api/API-COVERAGE.md](lua-api/API-COVERAGE.md)：每个 API 对应的 C++ 入口和签名状态。
- [lua-api/examples](lua-api/examples)：最小脚本调用示例。

重新生成：

```powershell
xmake gen-lua-api -P YGOProSharp.Native
xmake gen-lua-api -P YGOProSharp.Native --check
```

这些文件只用于开发体验，不会被 `ocgcore` runtime 加载。

## CI 产物

CI 会按 RID 构建 `ocgcore`，并上传当前平台的 native 文件。发布 NuGet 包时，`YGOProSharp.Native` 作为 runtime assets 包被 CLI / Server 侧项目引用，保证运行输出目录里能拿到当前 RID 的 `ocgcore` 文件。
