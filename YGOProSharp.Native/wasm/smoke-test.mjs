import assert from 'node:assert/strict';
import {
  CARD_DATA_SIZE,
  PROCESSOR_END,
  PROCESSOR_WAITING,
  createOcgCoreRuntime
} from './index.mjs';

const LOCATION_DECK = 0x01;
const POS_FACEDOWN_DEFENSE = 0x8;
const TYPE_MONSTER = 0x1;
const TYPE_NORMAL = 0x10;
const ATTRIBUTE_LIGHT = 0x10;
const RACE_DRAGON = 0x2000;
const DUEL_MASTER_RULE_5 = 5 << 16;

const scripts = new Map([
  ['./script/constant.lua', '-- minimal constant.lua for wasm smoke test\n'],
  ['./script/utility.lua', '-- minimal utility.lua for wasm smoke test\n'],
  ['./script/procedure.lua', '-- minimal procedure.lua for wasm smoke test\n'],
  [
    './script/c89631139.lua',
    'function c89631139.initial_effect(c)\nend\n'
  ],
  [
    './script/wasm_eh_check.lua',
    'local ok, err = pcall(function() error("wasm-eh-ok") end)\n' +
      'if ok or not tostring(err):find("wasm-eh-ok", 1, true) then\n' +
      '  error("unexpected pcall result")\n' +
      'end\n'
  ]
]);

const cardDb = new Map([
  [
    89631139,
    {
      code: 89631139,
      type: TYPE_MONSTER | TYPE_NORMAL,
      level: 8,
      attribute: ATTRIBUTE_LIGHT,
      race: RACE_DRAGON,
      attack: 3000,
      defense: 2500
    }
  ]
]);

const logMessages = [];

const runtime = await createOcgCoreRuntime({
  scriptReader: (name) => scripts.get(name) ?? null,
  cardReader: (code) => cardDb.get(code) ?? null,
  messageHandler: (_duel, msgType, log) => {
    logMessages.push({ msgType, log });
    return 0;
  }
});

try {
  assert.equal(runtime.cardDataSize, CARD_DATA_SIZE, 'card_data ABI size must be 80 bytes');

  const duel = runtime.createDuelV2([1, 2, 3, 4, 5, 6, 7, 8]);
  assert.ok(duel !== 0, 'createDuelV2 should return non-zero duel pointer');

  const preloadOk = runtime.preloadScript(duel, './script/wasm_eh_check.lua');
  assert.equal(preloadOk, 1, 'preloadScript with Lua pcall/error (-fwasm-exceptions) must succeed');

  runtime.setPlayerInfo(duel, 0, 8000, 5, 1);
  runtime.setPlayerInfo(duel, 1, 8000, 5, 1);

  for (let p = 0; p < 2; p++) {
    for (let i = 0; i < 40; i++) {
      runtime.newCard(duel, 89631139, p, p, LOCATION_DECK, 0, POS_FACEDOWN_DEFENSE);
    }
  }

  assert.equal(runtime.queryFieldCount(duel, 0, LOCATION_DECK), 40);
  assert.equal(runtime.queryFieldCount(duel, 1, LOCATION_DECK), 40);

  runtime.startDuel(duel, DUEL_MASTER_RULE_5);

  let status = 0;
  let totalMsgBytes = 0;
  let ticks = 0;
  for (; ticks < 32; ticks++) {
    status = runtime.process(duel);
    const msgBytes = runtime.getMessage(duel);
    totalMsgBytes += msgBytes.byteLength;
    if ((status & (PROCESSOR_WAITING | PROCESSOR_END)) !== 0) {
      break;
    }
  }
  assert.ok(totalMsgBytes > 0, 'ocgcore process() should emit initial duel messages');

  const p0Hand = runtime.queryFieldCount(duel, 0, 0x02);
  const p1Hand = runtime.queryFieldCount(duel, 1, 0x02);
  assert.equal(p0Hand, 5, 'player 0 should draw 5 opening cards');
  assert.equal(p1Hand, 5, 'player 1 should draw 5 opening cards');

  runtime.endDuel(duel);

  console.log(
    `[ocgcore-wasm smoke-test] OK: ticks=${ticks + 1}, status=0x${status.toString(16)}, msgBytes=${totalMsgBytes}, logs=${logMessages.length}`
  );
} finally {
  runtime.dispose();
}
