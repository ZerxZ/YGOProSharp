import assert from 'node:assert/strict';
import {
  KcgDuelFlags,
  KcgDuelStatus,
  KcgLocation,
  KcgPosition,
  createKcgOcgCoreRuntime
} from './index.mjs';

const TYPE_MONSTER = 0x1;
const TYPE_EFFECT = 0x20;
const ATTRIBUTE_HADES = 0x80;
const RACE_YOKAI = 0x4000000000000000n;

const scripts = new Map([
  [
    'kcg_string_helper.lua',
    'KCG_STRING_HELPER_LOADED = true\n' +
      'local ok, err = pcall(function() error("kcg-wasm-eh-ok") end)\n' +
      'if ok or not tostring(err):find("kcg-wasm-eh-ok", 1, true) then\n' +
      '  error("unexpected pcall result")\n' +
      'end\n'
  ],
  [
    'c89631139.lua',
    'Duel.LoadScript("kcg_string_helper.lua")\n' +
      'function c89631139.initial_effect(c)\n' +
      '  if not KCG_STRING_HELPER_LOADED then error("helper script not loaded") end\n' +
      'end\n'
  ]
]);

const cardDb = new Map([
  [
    89631139,
    {
      code: 89631139,
      setcodes: [0xdd],
      type: TYPE_MONSTER | TYPE_EFFECT,
      level: -8,
      attribute: ATTRIBUTE_HADES,
      race: RACE_YOKAI,
      attack: 3000,
      defense: 2500,
      ot: 0x05
    }
  ]
]);

const logs = [];
const runtime = await createKcgOcgCoreRuntime();

try {
  const version = runtime.getVersion();
  assert.ok(version.major >= 11, `Expected KCG OCGCore major version >= 11, got ${version.major}.${version.minor}`);

  const duel = runtime.createDuel({
    seed: [0x1111111111111111n, 0x2222222222222222n, 0x3333333333333333n, 0x4444444444444444n],
    flags: KcgDuelFlags.ModeMr5,
    team1: { startingLP: 8000, startingDrawCount: 5, drawCountPerTurn: 1 },
    team2: { startingLP: 8000, startingDrawCount: 5, drawCountPerTurn: 1 },
    cardReader: (code) => cardDb.get(code) ?? null,
    scriptReader: (name) => scripts.get(name) ?? null,
    logHandler: (msg, logType) => logs.push({ msg, logType }),
    randomCardPool: [...cardDb.values()],
    enableUnsafeLibraries: false
  });

  try {
    for (let team = 0; team < 2; team++) {
      for (let i = 0; i < 40; i++) {
        duel.newCard({
          team,
          duelist: 0,
          code: 89631139,
          controller: team,
          location: KcgLocation.Deck,
          sequence: 0,
          position: KcgPosition.FacedownDefense
        });
      }
    }

    assert.equal(duel.queryCount(0, KcgLocation.Deck), 40);
    assert.equal(duel.queryCount(1, KcgLocation.Deck), 40);

    duel.startDuel();

    let status = KcgDuelStatus.Continue;
    let totalFrames = 0;
    let ticks = 0;
    for (; ticks < 32; ticks++) {
      status = duel.process();
      const frames = duel.getMessageFrames();
      totalFrames += frames.length;
      if (status !== KcgDuelStatus.Continue) {
        break;
      }
    }

    assert.ok(totalFrames > 0, 'KCG OCG_DuelProcess should emit message frames');
    assert.equal(duel.queryCount(0, KcgLocation.Hand), 5, 'team 0 should draw 5 opening cards');
    assert.equal(duel.queryCount(1, KcgLocation.Hand), 5, 'team 1 should draw 5 opening cards');
    assert.ok(duel.queryField().byteLength > 0, 'OCG_DuelQueryField should return non-empty field snapshot');
    assert.equal(logs.length, 0, `Unexpected KCG OCGCore errors: ${JSON.stringify(logs)}`);

    console.log(
      `[ocgcore_kcg-wasm smoke-test] OK: v${version.major}.${version.minor}, ticks=${ticks + 1}, status=${status}, frames=${totalFrames}`
    );
  } finally {
    duel.dispose();
  }
} finally {
  runtime.dispose();
}
