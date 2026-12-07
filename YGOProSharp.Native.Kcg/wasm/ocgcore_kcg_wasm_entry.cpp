#include <cstddef>
#include <cstdint>
#include "ocgapi.h"

extern "C" {
void* OCG_KcgCreateCardsData();
void OCG_KcgCardsDataAddCard(
    void* cards_data,
    uint32_t code,
    uint32_t type,
    uint32_t attribute,
    uint32_t ot,
    const uint16_t* setcodes,
    uint32_t setcodes_len,
    uint64_t race);
void OCG_KcgClearCardsData(void* cards_data);
void OCG_KcgDestroyCardsData(void* cards_data);
}

#if defined(__wasm32__)
static_assert(sizeof(OCG_CardData) == 56, "Expected KCG OCG_CardData size to be 56 bytes on wasm32");
static_assert(sizeof(OCG_Player) == 12, "Expected KCG OCG_Player size to be 12 bytes on wasm32");
static_assert(sizeof(OCG_DuelOptions) == 104, "Expected KCG OCG_DuelOptions size to be 104 bytes on wasm32");
static_assert(sizeof(OCG_NewCardInfo) == 24, "Expected KCG OCG_NewCardInfo size to be 24 bytes on wasm32");
static_assert(sizeof(OCG_QueryInfo) == 20, "Expected KCG OCG_QueryInfo size to be 20 bytes on wasm32");
#endif

extern "C" {

// 强制从 libocgcore_kcg.a 拉取全部 OCG_* 与 KCG 扩展符号，防止 wasm-ld 懒加载静态库时丢失导出函数
static const void* const kKcgOcgCoreWasmExportAnchors[] = {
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
    reinterpret_cast<const void*>(&OCG_KcgCreateCardsData),
    reinterpret_cast<const void*>(&OCG_KcgCardsDataAddCard),
    reinterpret_cast<const void*>(&OCG_KcgClearCardsData),
    reinterpret_cast<const void*>(&OCG_KcgDestroyCardsData),
};

// 返回 5 个核心结构体尺寸供 JS/TS 侧校验 ABI 布局一致性
__attribute__((visibility("default")))
uint32_t ocgcore_kcg_wasm_abi_sizes(uint32_t* out_sizes) {
    volatile uintptr_t acc = 0;
    for (const void* fn : kKcgOcgCoreWasmExportAnchors) {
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
