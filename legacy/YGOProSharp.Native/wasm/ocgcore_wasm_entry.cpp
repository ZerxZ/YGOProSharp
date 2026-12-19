#include <cstddef>
#include <cstdint>
#include "ocgapi.h"
#include "card_data.h"

static_assert(sizeof(card_data) == 80, "Expected card_data size to be 80 bytes on wasm32");

extern "C" {

// 强制从 libocgcore.a 静态库拉取全部 21 个 ocgapi.h 符号，避免 wasm-ld 懒加载静态归档时丢弃 EXPORTED_FUNCTIONS 目标
static const void* const kOcgCoreWasmExportAnchors[] = {
    reinterpret_cast<const void*>(&set_script_reader),
    reinterpret_cast<const void*>(&set_card_reader),
    reinterpret_cast<const void*>(&set_message_handler),
    reinterpret_cast<const void*>(&create_duel),
    reinterpret_cast<const void*>(&create_duel_v2),
    reinterpret_cast<const void*>(&start_duel),
    reinterpret_cast<const void*>(&end_duel),
    reinterpret_cast<const void*>(&set_player_info),
    reinterpret_cast<const void*>(&get_log_message),
    reinterpret_cast<const void*>(&get_message),
    reinterpret_cast<const void*>(&process),
    reinterpret_cast<const void*>(&new_card),
    reinterpret_cast<const void*>(&new_tag_card),
    reinterpret_cast<const void*>(&query_card),
    reinterpret_cast<const void*>(&query_field_count),
    reinterpret_cast<const void*>(&query_field_card),
    reinterpret_cast<const void*>(&query_field_info),
    reinterpret_cast<const void*>(&set_responsei),
    reinterpret_cast<const void*>(&set_responseb),
    reinterpret_cast<const void*>(&preload_script),
    reinterpret_cast<const void*>(&default_script_reader),
};

// 返回 card_data 结构体字节大小（80），供 JS/TS 侧校验 ABI 布局一致性
OCGCORE_API uint32_t ocgcore_wasm_card_data_size() {
    volatile uintptr_t anchor_acc = 0;
    for (const void* fn : kOcgCoreWasmExportAnchors) {
        anchor_acc ^= reinterpret_cast<uintptr_t>(fn);
    }
    (void)anchor_acc;
    return static_cast<uint32_t>(sizeof(card_data));
}

}
