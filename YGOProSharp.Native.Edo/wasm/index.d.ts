export declare const EDO_WASM_ABI_SIZES: Readonly<{
  cardData: 56;
  player: 12;
  duelOptions: 104;
  newCardInfo: 24;
  queryInfo: 20;
}>;

export declare const EdoLogType: Readonly<{
  Error: 0;
  FromScript: 1;
  ForDebug: 2;
  Undefined: 3;
}>;

export declare const EdoDuelCreationStatus: Readonly<{
  Success: 0;
  NoOutput: 1;
  NotCreated: 2;
  NullDataReader: 3;
  NullScriptReader: 4;
  IncompatibleLuaApi: 5;
  NullRngSeed: 6;
}>;

export declare const EdoDuelStatus: Readonly<{
  End: 0;
  Awaiting: 1;
  Continue: 2;
}>;

export declare const EdoLocation: Readonly<{
  Deck: 0x01;
  Hand: 0x02;
  MZone: 0x04;
  SZone: 0x08;
  Grave: 0x10;
  Removed: 0x20;
  Extra: 0x40;
  Overlay: 0x80;
  OnField: 0x0c;
}>;

export declare const EdoPosition: Readonly<{
  FaceupAttack: 0x1;
  FacedownAttack: 0x2;
  FaceupDefense: 0x4;
  FacedownDefense: 0x8;
}>;

export declare const EdoDuelFlags: Readonly<{
  TestMode: bigint;
  AttackFirstTurn: bigint;
  Relay: bigint;
  ModeSpeed: bigint;
  ModeRush: bigint;
  ModeMr5: bigint;
}>;

export interface EdoCardDataInput {
  code: number;
  alias?: number;
  setcodes?: readonly number[] | bigint | number;
  type: number;
  level?: number;
  attribute?: number;
  race?: bigint | number;
  attack?: number;
  defense?: number;
  lscale?: number;
  rscale?: number;
  linkMarker?: number;
}

export interface EdoPlayerOptionsInput {
  startingLP?: number;
  startingDrawCount?: number;
  drawCountPerTurn?: number;
}

export interface EdoDuelOptionsInput {
  seed?: readonly [bigint | number, bigint | number, bigint | number, bigint | number];
  flags?: bigint | number;
  team1?: EdoPlayerOptionsInput;
  team2?: EdoPlayerOptionsInput;
  cardReader: (code: number) => EdoCardDataInput | null | undefined;
  scriptReader: (scriptName: string) => Uint8Array | string | null | undefined;
  logHandler?: (message: string, logType: number) => void;
  enableUnsafeLibraries?: boolean;
}

export interface EdoNewCardInfoInput {
  team: number;
  duelist?: number;
  code: number;
  controller?: number;
  location: number;
  sequence?: number;
  position?: number;
}

export interface EdoQueryInfoInput {
  flags: number;
  controller: number;
  location: number;
  sequence?: number;
  overlaySequence?: number;
}

export interface EdoMessageFrame {
  messageType: number;
  raw: Uint8Array;
}

export interface EdoOcgCoreWasmModule {
  HEAPU8: Uint8Array;
  HEAPU16: Uint16Array;
  HEAPU32: Uint32Array;
  HEAP32: Int32Array;
  HEAPU64: BigUint64Array;
  addFunction(fn: (...args: number[]) => number | void, sig: string): number;
  removeFunction(ptr: number): void;
  UTF8ToString(ptr: number): string;
  stringToUTF8(str: string, outPtr: number, maxBytesToWrite: number): void;
  lengthBytesUTF8(str: string): number;
  _malloc(size: number): number;
  _free(ptr: number): void;
  _ocgcore_edo_wasm_abi_sizes?(outSizesPtr: number): number;
  _OCG_GetVersion(majorPtr: number, minorPtr: number): void;
  _OCG_CreateDuel(outDuelPtr: number, optionsPtr: number): number;
  _OCG_DestroyDuel(duel: number): void;
  _OCG_DuelNewCard(duel: number, infoPtr: number): void;
  _OCG_StartDuel(duel: number): void;
  _OCG_DuelProcess(duel: number): number;
  _OCG_DuelGetMessage(duel: number, lengthPtr: number): number;
  _OCG_DuelSetResponse(duel: number, bufferPtr: number, length: number): void;
  _OCG_LoadScript(duel: number, bufferPtr: number, length: number, namePtr: number): number;
  _OCG_DuelQueryCount(duel: number, team: number, location: number): number;
  _OCG_DuelQuery(duel: number, lengthPtr: number, infoPtr: number): number;
  _OCG_DuelQueryLocation(duel: number, lengthPtr: number, infoPtr: number): number;
  _OCG_DuelQueryField(duel: number, lengthPtr: number): number;
}

export type EdoOcgCoreWasmModuleFactory = (
  moduleArg?: Record<string, unknown>
) => Promise<EdoOcgCoreWasmModule>;

export interface CreateEdoOcgCoreRuntimeOptions {
  moduleFactory?: EdoOcgCoreWasmModuleFactory;
  wasmBinary?: ArrayBuffer | Uint8Array;
  locateFile?: (path: string, scriptDirectory: string) => string;
  emscriptenOptions?: Record<string, unknown>;
}

export interface EdoDuelHandle {
  readonly pointer: number;
  newCard(info: EdoNewCardInfoInput): void;
  startDuel(): void;
  process(): number;
  getMessage(): Uint8Array;
  getMessageFrames(): EdoMessageFrame[];
  setResponse(bytes: Uint8Array): void;
  setResponseInt32(value: number): void;
  loadScript(name: string, source: Uint8Array | string): boolean;
  queryCount(team: number, location: number): number;
  queryCard(info: EdoQueryInfoInput): Uint8Array;
  queryLocation(info: EdoQueryInfoInput): Uint8Array;
  queryField(): Uint8Array;
  dispose(): void;
}

export interface EdoOcgCoreWasmRuntime {
  readonly module: EdoOcgCoreWasmModule;
  getVersion(): { major: number; minor: number };
  createDuel(options: EdoDuelOptionsInput): EdoDuelHandle;
  dispose(): void;
}

export declare function parseEdoMessageFrames(buffer: Uint8Array): EdoMessageFrame[];

export declare function writeEdoCardData(
  mod: EdoOcgCoreWasmModule,
  ptr: number,
  card: EdoCardDataInput | null | undefined
): void;

export declare function createEdoOcgCoreRuntime(
  options?: CreateEdoOcgCoreRuntimeOptions
): Promise<EdoOcgCoreWasmRuntime>;
