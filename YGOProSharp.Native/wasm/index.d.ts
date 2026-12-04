export declare const CARD_DATA_SIZE: 80;
export declare const PROCESSOR_END: 0x20000000;
export declare const PROCESSOR_WAITING: 0x10000000;

export interface OcgCardDataInput {
  code: number;
  alias?: number;
  /** 支持最多 16 个 16-bit setcode 数组，或直接传入 cards.cdb 中的 64-bit 打包 setcode */
  setcode?: number[] | bigint | number;
  type: number;
  level?: number;
  attribute?: number;
  race?: number;
  attack?: number;
  defense?: number;
  lscale?: number;
  rscale?: number;
  linkMarker?: number;
  ruleCode?: number;
}

export interface OcgCoreWasmModule {
  HEAPU8: Uint8Array;
  HEAPU16: Uint16Array;
  HEAPU32: Uint32Array;
  HEAP32: Int32Array;
  addFunction(func: (...args: number[]) => number, sig: string): number;
  removeFunction(ptr: number): void;
  UTF8ToString(ptr: number): string;
  stringToUTF8(str: string, outPtr: number, maxBytesToWrite: number): void;
  lengthBytesUTF8(str: string): number;
  _malloc(bytes: number): number;
  _free(ptr: number): void;
  _ocgcore_wasm_card_data_size(): number;
  _set_script_reader(fnPtr: number): void;
  _set_card_reader(fnPtr: number): void;
  _set_message_handler(fnPtr: number): void;
  _create_duel(seed: number): number;
  _create_duel_v2(seedPtr: number): number;
  _start_duel(duel: number, options: number): void;
  _end_duel(duel: number): void;
  _set_player_info(duel: number, playerId: number, lp: number, startCount: number, drawCount: number): void;
  _get_log_message(duel: number, bufPtr: number): void;
  _get_message(duel: number, bufPtr: number): number;
  _process(duel: number): number;
  _new_card(
    duel: number,
    code: number,
    owner: number,
    playerId: number,
    location: number,
    sequence: number,
    position: number
  ): void;
  _new_tag_card(duel: number, code: number, owner: number, location: number): void;
  _query_card(
    duel: number,
    playerId: number,
    location: number,
    sequence: number,
    queryFlag: number,
    bufPtr: number,
    useCache: number
  ): number;
  _query_field_count(duel: number, playerId: number, location: number): number;
  _query_field_card(
    duel: number,
    playerId: number,
    location: number,
    queryFlag: number,
    bufPtr: number,
    useCache: number
  ): number;
  _query_field_info(duel: number, bufPtr: number): number;
  _set_responsei(duel: number, value: number): void;
  _set_responseb(duel: number, bufPtr: number): void;
  _preload_script(duel: number, scriptNamePtr: number): number;
  _default_script_reader(scriptNamePtr: number, lenPtr: number): number;
}

export type OcgCoreModuleFactory = (options?: Record<string, unknown>) => Promise<OcgCoreWasmModule>;

export type ScriptReaderCallback = (scriptName: string) => Uint8Array | string | null | undefined;
export type CardReaderCallback = (code: number) => OcgCardDataInput | null | undefined;
export type MessageHandlerCallback = (duel: number, msgType: number, logMessage: string) => number | void;

export interface CreateOcgCoreRuntimeOptions {
  /** 自定义 Emscripten 工厂函数（默认动态导入 `./dist/ocgcore.mjs`） */
  moduleFactory?: OcgCoreModuleFactory;
  /** 预加载的 `ocgcore.wasm` 二进制内容（适用于离线或自定义打包场景） */
  wasmBinary?: ArrayBuffer | Uint8Array;
  /** 自定义 Emscripten `locateFile` 回调，用于指定 `ocgcore.wasm` 的 URL / 路径 */
  locateFile?: (path: string, scriptDirectory: string) => string;
  /** 透传给 Emscripten 工厂的额外配置 */
  emscriptenOptions?: Record<string, unknown>;
  scriptReader?: ScriptReaderCallback;
  cardReader?: CardReaderCallback;
  messageHandler?: MessageHandlerCallback;
}

export interface OcgCoreWasmRuntime {
  readonly module: OcgCoreWasmModule;
  readonly cardDataSize: number;
  setScriptReader(fn: ScriptReaderCallback | null): void;
  setCardReader(fn: CardReaderCallback | null): void;
  setMessageHandler(fn: MessageHandlerCallback | null): void;
  createDuel(seed: number): number;
  createDuelV2(seedSequence: ArrayLike<number>): number;
  startDuel(duel: number, optionsFlags: number): void;
  endDuel(duel: number): void;
  setPlayerInfo(duel: number, playerId: number, lp: number, startCount: number, drawCount: number): void;
  newCard(
    duel: number,
    code: number,
    owner: number,
    playerId: number,
    location: number,
    sequence: number,
    position: number
  ): void;
  newTagCard(duel: number, code: number, owner: number, location: number): void;
  process(duel: number): number;
  getMessage(duel: number, maxBytes?: number): Uint8Array;
  getLogMessage(duel: number): string;
  queryCard(
    duel: number,
    playerId: number,
    location: number,
    sequence: number,
    queryFlag: number,
    useCache?: boolean,
    maxBytes?: number
  ): Uint8Array;
  queryFieldCount(duel: number, playerId: number, location: number): number;
  queryFieldCard(
    duel: number,
    playerId: number,
    location: number,
    queryFlag: number,
    useCache?: boolean,
    maxBytes?: number
  ): Uint8Array;
  queryFieldInfo(duel: number, maxBytes?: number): Uint8Array;
  setResponseInt(duel: number, value: number): void;
  setResponseBytes(duel: number, data: Uint8Array): void;
  preloadScript(duel: number, scriptName: string): number;
  dispose(): void;
}

export declare function writeCardData(
  mod: OcgCoreWasmModule,
  ptr: number,
  card: OcgCardDataInput | null | undefined
): void;

export declare function createOcgCoreRuntime(options?: CreateOcgCoreRuntimeOptions): Promise<OcgCoreWasmRuntime>;
