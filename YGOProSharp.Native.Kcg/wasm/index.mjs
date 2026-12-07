/**
 * @file YGOProSharp KCG OCGCore (knight00/ocgcore-KCG) WebAssembly (ESM) 高层封装。
 * 兼容浏览器主线程、Web Worker、Electron/WebView 与 Node.js。
 */

export const KCG_WASM_ABI_SIZES = Object.freeze({
  cardData: 56,
  player: 12,
  duelOptions: 104,
  newCardInfo: 24,
  queryInfo: 20
});

export const KcgLogType = Object.freeze({
  Error: 0,
  FromScript: 1,
  ForDebug: 2,
  Undefined: 3
});

export const KcgDuelCreationStatus = Object.freeze({
  Success: 0,
  NoOutput: 1,
  NotCreated: 2,
  NullDataReader: 3,
  NullScriptReader: 4,
  IncompatibleLuaApi: 5,
  NullRngSeed: 6
});

export const KcgDuelStatus = Object.freeze({
  End: 0,
  Awaiting: 1,
  Continue: 2
});

export const KcgLocation = Object.freeze({
  Deck: 0x01,
  Hand: 0x02,
  MZone: 0x04,
  SZone: 0x08,
  Grave: 0x10,
  Removed: 0x20,
  Extra: 0x40,
  Overlay: 0x80,
  OnField: 0x0c
});

export const KcgPosition = Object.freeze({
  FaceupAttack: 0x1,
  FacedownAttack: 0x2,
  FaceupDefense: 0x4,
  FacedownDefense: 0x8
});

export const KcgDuelFlags = Object.freeze({
  TestMode: 0x01n,
  AttackFirstTurn: 0x02n,
  Relay: 0x80n,
  TagNoSwap: 0x2000000000n,
  ModeSpeed: 0x00628000n,
  ModeRush: 0x807f28200n,
  ModeMr5: 0x0002e800n
});

const textEncoder = new TextEncoder();

export function parseKcgMessageFrames(buffer) {
  const frames = [];
  if (!buffer || buffer.byteLength === 0) return frames;
  const view = new DataView(buffer.buffer, buffer.byteOffset, buffer.byteLength);
  let offset = 0;
  while (offset + 4 <= buffer.byteLength) {
    const len = view.getUint32(offset, true);
    offset += 4;
    if (len === 0 || offset + len > buffer.byteLength) {
      break;
    }
    const raw = buffer.slice(offset, offset + len);
    frames.push({ messageType: raw[0], raw });
    offset += len;
  }
  return frames;
}

function normalizeSetCodes(rawSetCodes) {
  /** @type {number[]} */
  const codes = [];
  if (Array.isArray(rawSetCodes)) {
    for (const sc of rawSetCodes) {
      const v = sc & 0xffff;
      if (v !== 0) codes.push(v);
    }
  } else if (typeof rawSetCodes === 'bigint' || typeof rawSetCodes === 'number') {
    let packed = BigInt(rawSetCodes);
    while (packed > 0n && codes.length < 16) {
      const part = Number(packed & 0xffffn);
      if (part !== 0) codes.push(part);
      packed >>= 16n;
    }
  }
  return codes;
}

/**
 * 将 JS 卡片数据写入 wasm32 的 56 字节 KCG OCG_CardData 结构体（含 int32 level 与 uint32 ot）。
 */
export function writeKcgCardData(mod, ptr, card) {
  mod.HEAPU8.fill(0, ptr, ptr + KCG_WASM_ABI_SIZES.cardData);
  if (!card) return;

  const u32 = ptr >>> 2;
  const u64 = ptr >>> 3;

  mod.HEAPU32[u32 + 0] = (card.code ?? 0) >>> 0;
  mod.HEAPU32[u32 + 1] = (card.alias ?? 0) >>> 0;

  let setcodesPtr = 0;
  const codes = normalizeSetCodes(card.setcodes);
  if (codes.length > 0) {
    setcodesPtr = mod._malloc((codes.length + 1) * 2);
    const u16 = setcodesPtr >>> 1;
    for (let i = 0; i < codes.length; i++) {
      mod.HEAPU16[u16 + i] = codes[i];
    }
    mod.HEAPU16[u16 + codes.length] = 0;
  }

  mod.HEAPU32[u32 + 2] = setcodesPtr >>> 0;
  mod.HEAPU32[u32 + 3] = (card.type ?? 0) >>> 0;
  mod.HEAP32[u32 + 4] = (card.level ?? 0) | 0; // KCG 有符号 int32 level
  mod.HEAPU32[u32 + 5] = (card.attribute ?? 0) >>> 0;
  mod.HEAPU64[u64 + 3] = BigInt(card.race ?? 0n);
  mod.HEAP32[u32 + 8] = (card.attack ?? 0) | 0;
  mod.HEAP32[u32 + 9] = (card.defense ?? 0) | 0;
  mod.HEAPU32[u32 + 10] = (card.lscale ?? 0) >>> 0;
  mod.HEAPU32[u32 + 11] = (card.rscale ?? 0) >>> 0;
  mod.HEAPU32[u32 + 12] = (card.linkMarker ?? 0) >>> 0;
  mod.HEAPU32[u32 + 13] = (card.ot ?? 0) >>> 0; // KCG 新增尾部 uint32 ot
}

export async function createKcgOcgCoreRuntime(options = {}) {
  let factory = options.moduleFactory;
  if (!factory) {
    const imported = await import('./dist/ocgcore_kcg.mjs');
    factory = imported.default;
  }

  const emOptions = { ...(options.emscriptenOptions || {}) };
  if (options.wasmBinary) {
    emOptions.wasmBinary = options.wasmBinary;
  }
  if (options.locateFile) {
    emOptions.locateFile = options.locateFile;
  }

  const mod = await factory(emOptions);

  if (mod._ocgcore_kcg_wasm_abi_sizes) {
    const sizesPtr = mod._malloc(20);
    try {
      mod._ocgcore_kcg_wasm_abi_sizes(sizesPtr);
      const base = sizesPtr >>> 2;
      const got = {
        cardData: mod.HEAPU32[base + 0],
        player: mod.HEAPU32[base + 1],
        duelOptions: mod.HEAPU32[base + 2],
        newCardInfo: mod.HEAPU32[base + 3],
        queryInfo: mod.HEAPU32[base + 4]
      };
      for (const [k, expected] of Object.entries(KCG_WASM_ABI_SIZES)) {
        if (got[k] !== expected) {
          throw new Error(`KCG OCGCore WASM ABI mismatch for ${k}: expected ${expected}, got ${got[k]}.`);
        }
      }
    } finally {
      mod._free(sizesPtr);
    }
  }

  let disposed = false;
  let nextContextId = 1;
  const duelContexts = new Map();

  const ensureNotDisposed = () => {
    if (disposed) {
      throw new Error('KcgOcgCoreWasmRuntime has already been disposed.');
    }
  };

  const loadScriptBytesIntoDuel = (duelPtr, name, raw) => {
    const bytes = typeof raw === 'string' ? textEncoder.encode(raw) : raw;
    if (!bytes || bytes.byteLength === 0) {
      return false;
    }
    const nameLen = mod.lengthBytesUTF8(name) + 1;
    const namePtr = mod._malloc(nameLen);
    const bufPtr = mod._malloc(bytes.byteLength);
    try {
      mod.stringToUTF8(name, namePtr, nameLen);
      mod.HEAPU8.set(bytes, bufPtr);
      return mod._OCG_LoadScript(duelPtr, bufPtr, bytes.byteLength >>> 0, namePtr) !== 0;
    } finally {
      mod._free(bufPtr);
      mod._free(namePtr);
    }
  };

  const cardReaderPtr = mod.addFunction((payload, code, dataPtr) => {
    const ctx = duelContexts.get(payload);
    const card = ctx && ctx.cardReader ? ctx.cardReader(code >>> 0) : null;
    writeKcgCardData(mod, dataPtr, card);
  }, 'viii');

  const cardReaderDonePtr = mod.addFunction((_payload, dataPtr) => {
    const setcodesPtr = mod.HEAPU32[(dataPtr >>> 2) + 2];
    if (setcodesPtr !== 0) {
      mod._free(setcodesPtr);
      mod.HEAPU32[(dataPtr >>> 2) + 2] = 0;
    }
  }, 'vii');

  const scriptReaderPtr = mod.addFunction((payload, duelPtr, namePtr) => {
    const ctx = duelContexts.get(payload);
    if (!ctx || !ctx.scriptReader) return 0;
    const scriptName = mod.UTF8ToString(namePtr);
    const raw = ctx.scriptReader(scriptName);
    if (!raw) return 0;
    return loadScriptBytesIntoDuel(duelPtr, scriptName, raw) ? 1 : 0;
  }, 'iiii');

  const logHandlerPtr = mod.addFunction((payload, strPtr, logType) => {
    const ctx = duelContexts.get(payload);
    if (!ctx || !ctx.logHandler) return;
    const text = strPtr ? mod.UTF8ToString(strPtr) : '';
    ctx.logHandler(text, logType | 0);
  }, 'viii');

  const getVersion = () => {
    ensureNotDisposed();
    const ptr = mod._malloc(8);
    try {
      mod._OCG_GetVersion(ptr, ptr + 4);
      const base = ptr >>> 2;
      return { major: mod.HEAP32[base], minor: mod.HEAP32[base + 1] };
    } finally {
      mod._free(ptr);
    }
  };

  const createDuel = (duelOptions) => {
    ensureNotDisposed();
    if (!duelOptions || typeof duelOptions.cardReader !== 'function') {
      throw new Error('createDuel requires a cardReader callback.');
    }
    if (typeof duelOptions.scriptReader !== 'function') {
      throw new Error('createDuel requires a scriptReader callback.');
    }

    const seed = duelOptions.seed ?? [1n, 2n, 3n, 4n];
    if (seed.length !== 4) {
      throw new Error('KCG OCG_DuelOptions.seed must contain exactly 4 uint64 values.');
    }
    const seedBig = seed.map((s) => BigInt(s));
    if (seedBig.every((s) => s === 0n)) {
      throw new Error('KCG OCG_DuelOptions.seed cannot be all zeros.');
    }

    const contextId = nextContextId++;
    duelContexts.set(contextId, {
      cardReader: duelOptions.cardReader,
      scriptReader: duelOptions.scriptReader,
      logHandler: duelOptions.logHandler || null
    });

    const cardsDataPtr = mod._OCG_KcgCreateCardsData();
    if (Array.isArray(duelOptions.randomCardPool)) {
      for (const card of duelOptions.randomCardPool) {
        if (!card) continue;
        const codes = normalizeSetCodes(card.setcodes);
        let scPtr = 0;
        if (codes.length > 0) {
          scPtr = mod._malloc(codes.length * 2);
          const u16 = scPtr >>> 1;
          for (let i = 0; i < codes.length; i++) {
            mod.HEAPU16[u16 + i] = codes[i];
          }
        }
        try {
          mod._OCG_KcgCardsDataAddCard(
            cardsDataPtr,
            (card.code ?? 0) >>> 0,
            (card.type ?? 0) >>> 0,
            (card.attribute ?? 0) >>> 0,
            (card.ot ?? 0) >>> 0,
            scPtr,
            codes.length >>> 0,
            BigInt(card.race ?? 0n)
          );
        } finally {
          if (scPtr !== 0) mod._free(scPtr);
        }
      }
    }

    const outDuelPtr = mod._malloc(4);
    const optPtr = mod._malloc(KCG_WASM_ABI_SIZES.duelOptions);
    let duelPtr = 0;

    try {
      mod.HEAPU32[outDuelPtr >>> 2] = 0;
      mod.HEAPU8.fill(0, optPtr, optPtr + KCG_WASM_ABI_SIZES.duelOptions);

      const u64 = optPtr >>> 3;
      const u32 = optPtr >>> 2;

      mod.HEAPU64[u64 + 0] = seedBig[0];
      mod.HEAPU64[u64 + 1] = seedBig[1];
      mod.HEAPU64[u64 + 2] = seedBig[2];
      mod.HEAPU64[u64 + 3] = seedBig[3];
      mod.HEAPU64[u64 + 4] = BigInt(duelOptions.flags ?? KcgDuelFlags.ModeMr5);

      const t1 = duelOptions.team1 || {};
      mod.HEAPU32[u32 + 10] = (t1.startingLP ?? 8000) >>> 0;
      mod.HEAPU32[u32 + 11] = (t1.startingDrawCount ?? 5) >>> 0;
      mod.HEAPU32[u32 + 12] = (t1.drawCountPerTurn ?? 1) >>> 0;

      const t2 = duelOptions.team2 || {};
      mod.HEAPU32[u32 + 13] = (t2.startingLP ?? 8000) >>> 0;
      mod.HEAPU32[u32 + 14] = (t2.startingDrawCount ?? 5) >>> 0;
      mod.HEAPU32[u32 + 15] = (t2.drawCountPerTurn ?? 1) >>> 0;

      mod.HEAPU32[u32 + 16] = cardReaderPtr >>> 0;
      mod.HEAPU32[u32 + 17] = contextId >>> 0;
      mod.HEAPU32[u32 + 18] = scriptReaderPtr >>> 0;
      mod.HEAPU32[u32 + 19] = contextId >>> 0;
      mod.HEAPU32[u32 + 20] = logHandlerPtr >>> 0;
      mod.HEAPU32[u32 + 21] = contextId >>> 0;
      mod.HEAPU32[u32 + 22] = cardReaderDonePtr >>> 0;
      mod.HEAPU32[u32 + 23] = contextId >>> 0;
      mod.HEAPU32[u32 + 24] = cardsDataPtr >>> 0; // KCG payload5 (cards_data)
      mod.HEAPU8[optPtr + 100] = duelOptions.enableUnsafeLibraries ? 1 : 0;

      const status = mod._OCG_CreateDuel(outDuelPtr, optPtr);
      duelPtr = mod.HEAPU32[outDuelPtr >>> 2];

      if (status !== KcgDuelCreationStatus.Success || duelPtr === 0) {
        duelContexts.delete(contextId);
        mod._OCG_KcgDestroyCardsData(cardsDataPtr);
        throw new Error(`OCG_CreateDuel failed with status=${status}.`);
      }
    } finally {
      mod._free(optPtr);
      mod._free(outDuelPtr);
    }

    let duelDisposed = false;
    const ensureDuelAlive = () => {
      ensureNotDisposed();
      if (duelDisposed) {
        throw new Error('KcgDuelHandle has already been disposed.');
      }
    };

    const readOwnedLengthBuffer = (fn) => {
      const lenPtr = mod._malloc(4);
      try {
        mod.HEAPU32[lenPtr >>> 2] = 0;
        const dataPtr = fn(lenPtr);
        const len = mod.HEAPU32[lenPtr >>> 2];
        if (!dataPtr || len === 0) return new Uint8Array(0);
        return mod.HEAPU8.slice(dataPtr, dataPtr + len);
      } finally {
        mod._free(lenPtr);
      }
    };

    return {
      pointer: duelPtr,

      newCard(info) {
        ensureDuelAlive();
        const ptr = mod._malloc(KCG_WASM_ABI_SIZES.newCardInfo);
        try {
          mod.HEAPU8.fill(0, ptr, ptr + KCG_WASM_ABI_SIZES.newCardInfo);
          const u32 = ptr >>> 2;
          mod.HEAPU8[ptr + 0] = (info.team ?? 0) & 0xff;
          mod.HEAPU8[ptr + 1] = (info.duelist ?? 0) & 0xff;
          mod.HEAPU32[u32 + 1] = (info.code ?? 0) >>> 0;
          mod.HEAPU8[ptr + 8] = (info.controller ?? info.team ?? 0) & 0xff;
          mod.HEAPU32[u32 + 3] = (info.location ?? KcgLocation.Deck) >>> 0;
          mod.HEAPU32[u32 + 4] = (info.sequence ?? 0) >>> 0;
          mod.HEAPU32[u32 + 5] = (info.position ?? KcgPosition.FacedownDefense) >>> 0;
          mod._OCG_DuelNewCard(duelPtr, ptr);
        } finally {
          mod._free(ptr);
        }
      },

      startDuel() {
        ensureDuelAlive();
        mod._OCG_StartDuel(duelPtr);
      },

      process() {
        ensureDuelAlive();
        return mod._OCG_DuelProcess(duelPtr) | 0;
      },

      getMessage() {
        ensureDuelAlive();
        return readOwnedLengthBuffer((lenPtr) => mod._OCG_DuelGetMessage(duelPtr, lenPtr));
      },

      getMessageFrames() {
        return parseKcgMessageFrames(this.getMessage());
      },

      setResponse(bytes) {
        ensureDuelAlive();
        if (!bytes || bytes.byteLength === 0) {
          mod._OCG_DuelSetResponse(duelPtr, 0, 0);
          return;
        }
        const ptr = mod._malloc(bytes.byteLength);
        try {
          mod.HEAPU8.set(bytes, ptr);
          mod._OCG_DuelSetResponse(duelPtr, ptr, bytes.byteLength >>> 0);
        } finally {
          mod._free(ptr);
        }
      },

      setResponseInt32(value) {
        const buf = new Uint8Array(4);
        new DataView(buf.buffer).setInt32(0, value | 0, true);
        this.setResponse(buf);
      },

      loadScript(name, source) {
        ensureDuelAlive();
        return loadScriptBytesIntoDuel(duelPtr, name, source);
      },

      queryCount(team, location) {
        ensureDuelAlive();
        return mod._OCG_DuelQueryCount(duelPtr, team & 0xff, location >>> 0) >>> 0;
      },

      queryCard(info) {
        ensureDuelAlive();
        const qPtr = mod._malloc(KCG_WASM_ABI_SIZES.queryInfo);
        try {
          mod.HEAPU8.fill(0, qPtr, qPtr + KCG_WASM_ABI_SIZES.queryInfo);
          const u32 = qPtr >>> 2;
          mod.HEAPU32[u32 + 0] = (info.flags ?? 0) >>> 0;
          mod.HEAPU8[qPtr + 4] = (info.controller ?? 0) & 0xff;
          mod.HEAPU32[u32 + 2] = (info.location ?? 0) >>> 0;
          mod.HEAPU32[u32 + 3] = (info.sequence ?? 0) >>> 0;
          mod.HEAPU32[u32 + 4] = (info.overlaySequence ?? 0) >>> 0;
          return readOwnedLengthBuffer((lenPtr) => mod._OCG_DuelQuery(duelPtr, lenPtr, qPtr));
        } finally {
          mod._free(qPtr);
        }
      },

      queryLocation(info) {
        ensureDuelAlive();
        const qPtr = mod._malloc(KCG_WASM_ABI_SIZES.queryInfo);
        try {
          mod.HEAPU8.fill(0, qPtr, qPtr + KCG_WASM_ABI_SIZES.queryInfo);
          const u32 = qPtr >>> 2;
          mod.HEAPU32[u32 + 0] = (info.flags ?? 0) >>> 0;
          mod.HEAPU8[qPtr + 4] = (info.controller ?? 0) & 0xff;
          mod.HEAPU32[u32 + 2] = (info.location ?? 0) >>> 0;
          mod.HEAPU32[u32 + 3] = (info.sequence ?? 0) >>> 0;
          mod.HEAPU32[u32 + 4] = (info.overlaySequence ?? 0) >>> 0;
          return readOwnedLengthBuffer((lenPtr) => mod._OCG_DuelQueryLocation(duelPtr, lenPtr, qPtr));
        } finally {
          mod._free(qPtr);
        }
      },

      queryField() {
        ensureDuelAlive();
        return readOwnedLengthBuffer((lenPtr) => mod._OCG_DuelQueryField(duelPtr, lenPtr));
      },

      dispose() {
        if (duelDisposed) return;
        duelDisposed = true;
        mod._OCG_KcgClearCardsData(cardsDataPtr);
        mod._OCG_DestroyDuel(duelPtr);
        duelContexts.delete(contextId);
      }
    };
  };

  return {
    module: mod,
    getVersion,
    createDuel,
    dispose() {
      if (disposed) return;
      disposed = true;
      duelContexts.clear();
      mod.removeFunction(cardReaderPtr);
      mod.removeFunction(cardReaderDonePtr);
      mod.removeFunction(scriptReaderPtr);
      mod.removeFunction(logHandlerPtr);
    }
  };
}
