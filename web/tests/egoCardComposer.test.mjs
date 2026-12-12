import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  ACTION_CATALOG,
  COMPOSER_TEMPLATES,
  CONDITION_CATALOG,
  COST_CATALOG,
  TRIGGER_CATALOG,
  compileComposerOutputs,
  createComposerAction,
  createDefaultComposerDoc,
  switchComposerEntity
} from '../src/diy/egoCardComposer.ts';

const card = { id: 99001234, ...COMPOSER_TEMPLATES.find((p) => p.doc.entityKind === 'card').cardPatch };
const skill = COMPOSER_TEMPLATES.find((p) => p.doc.entityKind === 'skill');

test('组合器的模板和触发器只面向卡牌与技能，各类导出均不携带已移除的字段', () => {
  const kinds = new Set(['card', 'skill']);
  assert.deepEqual(new Set(COMPOSER_TEMPLATES.map((p) => p.doc.entityKind)), kinds);
  assert.deepEqual(new Set(TRIGGER_CATALOG.flatMap((t) => t.forKinds)), kinds);
  assert.ok(!ACTION_CATALOG.some((a) => a.kind === 'apply_stamp'));
  for (const { doc, cardPatch } of COMPOSER_TEMPLATES) {
    const outputs = compileComposerOutputs({ ...card, ...cardPatch }, doc);
    const blueprint = JSON.parse(outputs.composerJson);
    assert.equal(blueprint.entityKind, doc.entityKind);
    assert.deepEqual(blueprint.slots, doc.slots);
    assert.ok(outputs.ercSource.startsWith('// 保存路径: ' + outputs.ercPath + '\n'));
    for (const source of Object.values(outputs)) {
      assert.doesNotMatch(String(source), /relic|stamp|everyNTriggers|set_every_n|肉鸽|刻印|圣遗物/i);
    }
  }
});

test('标准卡的两段效果保留 EraScript、EDOPro 和 YGOPro 各自的注册方式', () => {
  const out = compileComposerOutputs(card, createDefaultComposerDoc());
  assert.equal(out.ercPath, 'ego/data/c99001234.erc');
  assert.match(out.ercSource, /set_script\("cards\/c99001234\.ers"\)/);
  assert.match(out.ersSource, /export function initial_effect\(c: Card\)/);
  assert.match(out.edoLuaSource, /local s,id=GetID\(\)\nfunction s\.initial_effect\(c\)/);
  assert.match(out.ygoLuaSource, /function c99001234\.initial_effect\(c\)/);
  for (const source of [out.ersSource, out.edoLuaSource, out.ygoLuaSource]) {
    assert.match(source, /EVENT_SPSUMMON_SUCCESS/);
    assert.match(source, /EVENT_CHAINING/);
    assert.match(source, /Duel\.Draw\(/);
    assert.match(source, /Duel\.NegateActivation\(/);
  }
});

test('技能保留开场动作、印卡和两种速度，主动次数不受开场次数影响', () => {
  const doc = structuredClone(skill.doc);
  const compile = () => compileComposerOutputs({ ...card, ...skill.cardPatch }, doc);
  const first = compile();
  assert.equal(first.ercPath, 'ego/skills/ego_skill_destiny_conjure.erc');
  assert.match(first.ercSource, /set_speed\("rule"\)/);
  assert.match(first.ercSource, /set_max_uses_per_duel\(1\)/);
  assert.match(first.synthesizedDesc, /决斗开始时.*回复1000基本分/);
  assert.match(first.synthesizedDesc, /印制1张「青眼白龙」/);
  for (const source of [first.ersSource, first.edoLuaSource, first.ygoLuaSource]) {
    assert.match(source, /Duel\.CreateToken\(tp,\s*89631139\)/);
  }
  doc.skillSpeed = 'chain';
  const active = doc.slots.find((s) => s.trigger === 'skill_main');
  active.oncePerDuel = false;
  assert.match(compile().ercSource, /set_max_uses_per_turn\(1\)\s+set_max_uses_per_duel\(0\)/);
  active.hardOncePerTurn = false;
  const unlimited = compile();
  assert.match(unlimited.ercSource, /set_speed\("chain"\)/);
  assert.match(unlimited.ercSource, /set_max_uses_per_turn\(0\)\s+set_max_uses_per_duel\(0\)/);
});

test('切换实体更新所有效果槽，保留动作并避免重复点击重置已选时机', () => {
  const original = createDefaultComposerDoc();
  const changed = switchComposerEntity(original, 'skill');
  assert.equal(switchComposerEntity(original, 'card'), original);
  assert.deepEqual(changed.slots, original.slots.map((slot) => ({ ...slot, trigger: 'skill_main' })));
  const reverted = switchComposerEntity(changed, 'card');
  assert.ok(reverted.slots.every((slot) => slot.trigger === 'on_spsummon'));
  assert.doesNotThrow(() => compileComposerOutputs(card, changed));
  assert.doesNotThrow(() => compileComposerOutputs(card, reverted));
  assert.deepEqual(original, createDefaultComposerDoc());
});

test('旧实体、旧时机和失效动作不能降级为普通卡效果', () => {
  for (const entityKind of ['relic', 'stamp']) {
    const doc = { ...createDefaultComposerDoc(), entityKind };
    assert.throws(() => compileComposerOutputs(card, doc), /仅支持标准卡牌和技能/);
  }
  const invalidTrigger = createDefaultComposerDoc();
  invalidTrigger.slots[1].trigger = 'turn_end';
  assert.throws(() => compileComposerOutputs(card, invalidTrigger), /不支持的触发时机/);
  const invalidAction = structuredClone(skill.doc);
  invalidAction.slots[1].actions.push({ kind: 'apply_stamp', amount: 500, player: 'self' });
  assert.throws(() => compileComposerOutputs(card, invalidAction), /不支持的条件、代价或动作/);
  assert.throws(() => createComposerAction('missing'), /不支持的制卡动作/);
  for (const list of ['conditions', 'costs', 'actions']) {
    const doc = createDefaultComposerDoc();
    doc.slots[0][list].push({ kind: 'missing', amount: 1, player: 'self' });
    assert.throws(() => compileComposerOutputs(card, doc), /不支持的条件、代价或动作/);
  }
});

test('切换动作只沿用积木标识，检索和特召不附带印卡卡号，弹回只选对方场上', () => {
  const original = createComposerAction('conjure_card');
  assert.equal(original.cardCode, 89631139);
  const summon = createComposerAction('spsummon_zone', original.id);
  const search = createComposerAction('search_deck', original.id);
  assert.equal(summon.id, original.id);
  assert.equal(summon.zone, 'grave');
  assert.equal(summon.cardCode, undefined);
  assert.equal(search.cardCode, undefined);
  assert.equal(createComposerAction('bounce_cards').zone, 'onfield');
  assert.equal(createComposerAction('send_self_grave').flag, true);
});

test('当前可选条件、代价和动作均能编译，双方抽卡、回复或伤害会依次作用于两人', () => {
  const doc = createDefaultComposerDoc();
  const slot = doc.slots[0];
  slot.conditions = CONDITION_CATALOG.map(({ kind, defaultAmount: amount }) => ({ kind, amount, player: 'self' }));
  slot.costs = COST_CATALOG.map(({ kind }) => createComposerAction(kind));
  slot.actions = ACTION_CATALOG.map(({ kind }) => createComposerAction(kind));
  for (const action of slot.actions) {
    if (['draw', 'damage', 'recover'].includes(action.kind)) action.player = 'both';
  }
  const out = compileComposerOutputs(card, doc);
  assert.deepEqual(JSON.parse(out.composerJson).slots[0], slot);
  for (const source of [out.ersSource, out.edoLuaSource, out.ygoLuaSource]) {
    for (const method of ['Draw', 'Damage', 'Recover']) {
      assert.ok(source.includes('Duel.' + method + '(tp,'));
      assert.ok(source.includes('Duel.' + method + '(1-tp,'));
    }
  }
});
