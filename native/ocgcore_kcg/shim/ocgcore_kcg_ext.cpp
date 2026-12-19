/*
 * YGOProSharp KCG (knight00/ocgcore-KCG) C ABI Bridge for OCG_DuelOptions::payload5 (cards_data)
 *
 * SPDX-License-Identifier: AGPL-3.0-or-later
 */
#include <cstdint>
#include <unordered_map>
#include <vector>
#include "ocgapi.h"

namespace {

using KcgCardsDataMap = std::unordered_map<uint32_t, std::vector<void*>*>;

void free_card_entry(std::vector<void*>* entry) {
    if (!entry) {
        return;
    }
    if (entry->size() > 0 && entry->at(0)) {
        delete static_cast<std::vector<uint32_t>*>(entry->at(0));
    }
    if (entry->size() > 1 && entry->at(1)) {
        delete static_cast<std::vector<uint16_t>*>(entry->at(1));
    }
    if (entry->size() > 2 && entry->at(2)) {
        delete static_cast<std::vector<uint64_t>*>(entry->at(2));
    }
    delete entry;
}

} // namespace

#if defined(_WIN32)
#define KCG_EXT_API extern "C" __declspec(dllexport)
#else
#define KCG_EXT_API extern "C" __attribute__((visibility("default")))
#endif

KCG_EXT_API void* OCG_KcgCreateCardsData() {
    return new KcgCardsDataMap();
}

KCG_EXT_API void OCG_KcgCardsDataAddCard(
    void* cards_data,
    uint32_t code,
    uint32_t type,
    uint32_t attribute,
    uint32_t ot,
    const uint16_t* setcodes,
    uint32_t setcodes_len,
    uint64_t race) {
    if (!cards_data) {
        return;
    }
    auto* map = static_cast<KcgCardsDataMap*>(cards_data);
    auto existing = map->find(code);
    if (existing != map->end()) {
        free_card_entry(existing->second);
        map->erase(existing);
    }

    auto* meta32 = new std::vector<uint32_t>{ code, type, attribute, ot };
    auto* scVec = new std::vector<uint16_t>();
    if (setcodes && setcodes_len > 0) {
        scVec->assign(setcodes, setcodes + setcodes_len);
    }
    auto* race64 = new std::vector<uint64_t>{ race };

    auto* tupleVec = new std::vector<void*>{ meta32, scVec, race64 };
    map->emplace(code, tupleVec);
}

KCG_EXT_API void OCG_KcgClearCardsData(void* cards_data) {
    if (!cards_data) {
        return;
    }
    auto* map = static_cast<KcgCardsDataMap*>(cards_data);
    for (auto& kv : *map) {
        free_card_entry(kv.second);
    }
    map->clear();
}

KCG_EXT_API void OCG_KcgDestroyCardsData(void* cards_data) {
    if (!cards_data) {
        return;
    }
    OCG_KcgClearCardsData(cards_data);
    delete static_cast<KcgCardsDataMap*>(cards_data);
}
