#include <cstddef>
#include <cstdint>
#include "ocgapi.h"

#if defined(__wasm32__)
static_assert(sizeof(OCG_CardData) == 56, "Expected OCG_CardData size to be 56 bytes on wasm32");
static_assert(sizeof(OCG_Player) == 12, "Expected OCG_Player size to be 12 bytes on wasm32");
static_assert(sizeof(OCG_DuelOptions) == 104, "Expected OCG_DuelOptions size to be 104 bytes on wasm32");
static_assert(sizeof(OCG_NewCardInfo) == 24, "Expected OCG_NewCardInfo size to be 24 bytes on wasm32");
static_assert(sizeof(OCG_QueryInfo) == 20, "Expected OCG_QueryInfo size to be 20 bytes on wasm32");
#endif

extern "C" {

// 强制从 libocgcore_edo.a 拉取全部 13 个 OCG_* 符号，防止 wasm-ld 懒加载静态库时丢失导出函数
static const void* const kEdoOcgCoreWasmExportAnchors[] = {
    reinterpret_cast<const void*>(&OCG_GetVersion),
    reinterpret_cast<const void*>(&OCG_CreateDuel),
    reinterpret_cast<const void*>(&OCG_DestroyDuel),
    reinterpret_cast<const void*>(&OCG_DuelNewCard),
    reinterpret_cast<const void*>(&OCG_StartDuel),
    reinterpret_cast<const void*>(&OCG_DuelProcess),
    reinterpret_cast<const void*>(&OCG_DuelGetMessage),
    reinterpret_cast<const void*>(&OCG_DuelSetResponse),
    reinterpret_cast<const void*>(&OCG_LoadScript),
    reinterpret_cast<const void*>(&OCG_DuelQueryCount),
    reinterpret_cast<const void*>(&OCG_DuelQuery),
    reinterpret_cast<const void*>(&OCG_DuelQueryLocation),
    reinterpret_cast<const void*>(&OCG_DuelQueryField),
};

// 返回 5 个核心结构体尺寸供 JS/TS 侧校验 ABI 布局一致性
__attribute__((visibility("default")))
uint32_t ocgcore_edo_wasm_abi_sizes(uint32_t* out_sizes) {
    volatile uintptr_t acc = 0;
    for (const void* fn : kEdoOcgCoreWasmExportAnchors) {
        acc ^= reinterpret_cast<uintptr_t>(fn);
    }
    (void)acc;

    if (out_sizes) {
        out_sizes[0] = static_cast<uint32_t>(sizeof(OCG_CardData));
        out_sizes[1] = static_cast<uint32_t>(sizeof(OCG_Player));
        out_sizes[2] = static_cast<uint32_t>(sizeof(OCG_DuelOptions));
        out_sizes[3] = static_cast<uint32_t>(sizeof(OCG_NewCardInfo));
        out_sizes[4] = static_cast<uint32_t>(sizeof(OCG_QueryInfo));
    }
    return 5u;
}

}
