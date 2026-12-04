/**
 * @file YGOProSharp OCGCore WebAssembly (ESM) 高层封装。
 * 兼容浏览器主线程、Web Worker、Electron/WebView 与 Node.js。
 */

export const CARD_DATA_SIZE = 80;
export const PROCESSOR_END = 0x20000000;
export const PROCESSOR_WAITING = 0x10000000;

const DEFAULT_SCRATCH_BYTES = 64 * 1024;
const LOG_BUFFER_BYTES = 1024;
const RESPONSE_BUFFER_BYTES = 64;
const textEncoder = new TextEncoder();

/**
 * 将 JS 卡片数据对象按 card_data.h（80 字节）布局写入 WASM 线性内存。
 * @param {import('./index.d.ts').OcgCoreWasmModule} mod
 * @param {number} ptr
 * @param {import('./index.d.ts').OcgCardDataInput | null | undefined} card
 */
export function writeCardData(mod, ptr, card) {
  mod.HEAPU8.fill(0, ptr, ptr + CARD_DATA_SIZE);
  if (!card) return;

  const u32 = ptr >>> 2;
  const u16 = ptr >>> 1;

  mod.HEAPU32[u32 + 0] = (card.code ?? 0) >>> 0;
  mod.HEAPU32[u32 + 1] = (card.alias ?? 0) >>> 0;

  if (Array.isArray(card.setcode)) {
    const count = Math.min(16, card.setcode.length);
    for (let i = 0; i < count; i++) {
      mod.HEAPU16[u16 + 4 + i] = card.setcode[i] & 0xffff;
    }
  } else if (typeof card.setcode === 'bigint' || typeof card.setcode === 'number') {
    let packed = BigInt(card.setcode);
    let idx = 0;
    while (packed > 0n && idx < 16) {
      const part = Number(packed & 0xffffn);
      if (part !== 0) {
        mod.HEAPU16[u16 + 4 + idx] = part;
        idx++;
      }
      packed >>= 16n;
    }
  }

  mod.HEAPU32[u32 + 10] = (card.type ?? 0) >>> 0;
  mod.HEAPU32[u32 + 11] = (card.level ?? 0) >>> 0;
  mod.HEAPU32[u32 + 12] = (card.attribute ?? 0) >>> 0;
  mod.HEAPU32[u32 + 13] = (card.race ?? 0) >>> 0;
  mod.HEAP32[u32 + 14] = (card.attack ?? 0) | 0;
  mod.HEAP32[u32 + 15] = (card.defense ?? 0) | 0;
  mod.HEAPU32[u32 + 16] = (card.lscale ?? 0) >>> 0;
  mod.HEAPU32[u32 + 17] = (card.rscale ?? 0) >>> 0;
  mod.HEAPU32[u32 + 18] = (card.linkMarker ?? 0) >>> 0;
  mod.HEAPU32[u32 + 19] = (card.ruleCode ?? 0) >>> 0;
}

/**
 * 加载并初始化 OCGCore WebAssembly 运行时。
 * @param {import('./index.d.ts').CreateOcgCoreRuntimeOptions} [options]
 * @returns {Promise<import('./index.d.ts').OcgCoreWasmRuntime>}
 */
export async function createOcgCoreRuntime(options = {}) {
  let factory = options.moduleFactory;
  if (!factory) {
    const imported = await import('./dist/ocgcore.mjs');
    factory = imported.default;
  }

  const emOptions = { ...(options.emscriptenOptions || {}) };
  if (options.wasmBinary) {
    emOptions.wasmBinary = options.wasmBinary;
  }
  if (options.locateFile) {
    emOptions.locateFile = options.locateFile;
  }

  /** @type {import('./index.d.ts').OcgCoreWasmModule} */
  const mod = await factory(emOptions);

  const abiCardSize = mod._ocgcore_wasm_card_data_size ? mod._ocgcore_wasm_card_data_size() : CARD_DATA_SIZE;
  if (abiCardSize !== CARD_DATA_SIZE) {
    throw new Error(`OCGCore WASM card_data ABI mismatch: expected ${CARD_DATA_SIZE}, got ${abiCardSize}.`);
  }

  let disposed = false;
  let scratchPtr = mod._malloc(DEFAULT_SCRATCH_BYTES);
  let scratchCap = DEFAULT_SCRATCH_BYTES;
  let scriptPtr = mod._malloc(DEFAULT_SCRATCH_BYTES);
  let scriptCap = DEFAULT_SCRATCH_BYTES;
  let logPtr = mod._malloc(LOG_BUFFER_BYTES);
  let responsePtr = mod._malloc(RESPONSE_BUFFER_BYTES);

  let scriptReaderFn = options.scriptReader || null;
  let cardReaderFn = options.cardReader || null;
  let messageHandlerFn = options.messageHandler || null;

  const ensureNotDisposed = () => {
    if (disposed) {
      throw new Error('OcgCoreWasmRuntime has already been disposed.');
    }
  };

  const ensureScratch = (needed) => {
    if (needed <= scratchCap) return scratchPtr;
    const nextCap = Math.max(needed, scratchCap * 2);
    mod._free(scratchPtr);
    scratchPtr = mod._malloc(nextCap);
    scratchCap = nextCap;
    return scratchPtr;
  };

  const ensureScriptBuffer = (needed) => {
    if (needed <= scriptCap) return scriptPtr;
    const nextCap = Math.max(needed, scriptCap * 2);
    mod._free(scriptPtr);
    scriptPtr = mod._malloc(nextCap);
    scriptCap = nextCap;
    return scriptPtr;
  };

  const scriptReaderPtr = mod.addFunction((namePtr, lenPtr) => {
    if (!scriptReaderFn) {
      mod.HEAP32[lenPtr >>> 2] = 0;
      return 0;
    }
    const scriptName = mod.UTF8ToString(namePtr);
    const raw = scriptReaderFn(scriptName);
    if (!raw) {
      mod.HEAP32[lenPtr >>> 2] = 0;
      return 0;
    }
    const bytes = typeof raw === 'string' ? textEncoder.encode(raw) : raw;
    if (bytes.byteLength === 0) {
      mod.HEAP32[lenPtr >>> 2] = 0;
      return 0;
    }
    const buf = ensureScriptBuffer(bytes.byteLength);
    mod.HEAPU8.set(bytes, buf);
    mod.HEAP32[lenPtr >>> 2] = bytes.byteLength;
    return buf;
  }, 'iii');

  const cardReaderPtr = mod.addFunction((code, dataPtr) => {
    const card = cardReaderFn ? cardReaderFn(code >>> 0) : null;
    writeCardData(mod, dataPtr, card);
    return 0;
  }, 'iii');

  const messageHandlerPtr = mod.addFunction((duel, msgType) => {
    if (!messageHandlerFn) return 0;
    const log = runtime.getLogMessage(duel);
    return (messageHandlerFn(duel, msgType >>> 0, log) ?? 0) >>> 0;
  }, 'iii');

  mod._set_script_reader(scriptReaderPtr);
  mod._set_card_reader(cardReaderPtr);
  mod._set_message_handler(messageHandlerPtr);

  const runtime = {
    module: mod,
    cardDataSize: abiCardSize,

    setScriptReader(fn) {
      ensureNotDisposed();
      scriptReaderFn = fn || null;
    },

    setCardReader(fn) {
      ensureNotDisposed();
      cardReaderFn = fn || null;
    },

    setMessageHandler(fn) {
      ensureNotDisposed();
      messageHandlerFn = fn || null;
    },

    createDuel(seed) {
      ensureNotDisposed();
      return mod._create_duel(seed >>> 0);
    },

    createDuelV2(seedSequence) {
      ensureNotDisposed();
      if (!seedSequence || seedSequence.length < 8) {
        throw new Error('createDuelV2 requires at least 8 uint32 seeds.');
      }
      const ptr = mod._malloc(32);
      try {
        const base = ptr >>> 2;
        for (let i = 0; i < 8; i++) {
          mod.HEAPU32[base + i] = seedSequence[i] >>> 0;
        }
        return mod._create_duel_v2(ptr);
      } finally {
        mod._free(ptr);
      }
    },

    startDuel(duel, optionsFlags) {
      ensureNotDisposed();
      mod._start_duel(duel, optionsFlags >>> 0);
    },

    endDuel(duel) {
      ensureNotDisposed();
      mod._end_duel(duel);
    },

    setPlayerInfo(duel, playerId, lp, startCount, drawCount) {
      ensureNotDisposed();
      mod._set_player_info(duel, playerId | 0, lp | 0, startCount | 0, drawCount | 0);
    },

    newCard(duel, code, owner, playerId, location, sequence, position) {
      ensureNotDisposed();
      mod._new_card(
        duel,
        code >>> 0,
        owner & 0xff,
        playerId & 0xff,
        location & 0xff,
        sequence & 0xff,
        position & 0xff
      );
    },

    newTagCard(duel, code, owner, location) {
      ensureNotDisposed();
      mod._new_tag_card(duel, code >>> 0, owner & 0xff, location & 0xff);
    },

    process(duel) {
      ensureNotDisposed();
      return mod._process(duel) >>> 0;
    },

    getMessage(duel, maxBytes = DEFAULT_SCRATCH_BYTES) {
      ensureNotDisposed();
      const buf = ensureScratch(maxBytes);
      const len = mod._get_message(duel, buf);
      if (len <= 0) return new Uint8Array(0);
      return mod.HEAPU8.slice(buf, buf + len);
    },

    getLogMessage(duel) {
      ensureNotDisposed();
      mod.HEAPU8.fill(0, logPtr, logPtr + LOG_BUFFER_BYTES);
      mod._get_log_message(duel, logPtr);
      return mod.UTF8ToString(logPtr);
    },

    queryCard(duel, playerId, location, sequence, queryFlag, useCache = false, maxBytes = DEFAULT_SCRATCH_BYTES) {
      ensureNotDisposed();
      const buf = ensureScratch(maxBytes);
      const len = mod._query_card(
        duel,
        playerId & 0xff,
        location & 0xff,
        sequence & 0xff,
        queryFlag >>> 0,
        buf,
        useCache ? 1 : 0
      );
      if (len <= 0) return new Uint8Array(0);
      return mod.HEAPU8.slice(buf, buf + len);
    },

    queryFieldCount(duel, playerId, location) {
      ensureNotDisposed();
      return mod._query_field_count(duel, playerId & 0xff, location & 0xff);
    },

    queryFieldCard(duel, playerId, location, queryFlag, useCache = false, maxBytes = DEFAULT_SCRATCH_BYTES) {
      ensureNotDisposed();
      const buf = ensureScratch(maxBytes);
      const len = mod._query_field_card(
        duel,
        playerId & 0xff,
        location & 0xff,
        queryFlag >>> 0,
        buf,
        useCache ? 1 : 0
      );
      if (len <= 0) return new Uint8Array(0);
      return mod.HEAPU8.slice(buf, buf + len);
    },

    queryFieldInfo(duel, maxBytes = 4096) {
      ensureNotDisposed();
      const buf = ensureScratch(maxBytes);
      const len = mod._query_field_info(duel, buf);
      if (len <= 0) return new Uint8Array(0);
      return mod.HEAPU8.slice(buf, buf + len);
    },

    setResponseInt(duel, value) {
      ensureNotDisposed();
      mod._set_responsei(duel, value | 0);
    },

    setResponseBytes(duel, data) {
      ensureNotDisposed();
      mod.HEAPU8.fill(0, responsePtr, responsePtr + RESPONSE_BUFFER_BYTES);
      if (data && data.byteLength > 0) {
        const len = Math.min(data.byteLength, RESPONSE_BUFFER_BYTES);
        mod.HEAPU8.set(data.subarray(0, len), responsePtr);
      }
      mod._set_responseb(duel, responsePtr);
    },

    preloadScript(duel, scriptName) {
      ensureNotDisposed();
      const byteLen = mod.lengthBytesUTF8(scriptName) + 1;
      const ptr = mod._malloc(byteLen);
      try {
        mod.stringToUTF8(scriptName, ptr, byteLen);
        return mod._preload_script(duel, ptr);
      } finally {
        mod._free(ptr);
      }
    },

    dispose() {
      if (disposed) return;
      disposed = true;
      scriptReaderFn = null;
      cardReaderFn = null;
      messageHandlerFn = null;
      mod._set_script_reader(0);
      mod._set_card_reader(0);
      mod._set_message_handler(0);
      mod.removeFunction(scriptReaderPtr);
      mod.removeFunction(cardReaderPtr);
      mod.removeFunction(messageHandlerPtr);
      mod._free(scratchPtr);
      mod._free(scriptPtr);
      mod._free(logPtr);
      mod._free(responsePtr);
    }
  };

  return runtime;
}
