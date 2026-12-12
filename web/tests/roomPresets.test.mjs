import { test } from 'node:test';
import assert from 'node:assert/strict';
import { PRESETS, presetForm } from '../src/roomPresets.ts';

const preset = id => PRESETS.find(item => item.id === id);

test('大厅四个快捷入口使用对应赛制、基本分和组卡方式', () => {
  for (const [id, mode, lp, random] of [
    ['std_1v1', 0, 8000, 'None'],
    ['match_bo3', 1, 8000, 'None'],
    ['tag_2v2', 2, 16000, 'None'],
    ['rd_box', 0, 8000, 'PresetRandom']
  ]) {
    const form = presetForm(preset(id), false);
    assert.deepEqual([form.mode, form.startLp, form.randomDeckMode], [mode, lp, random]);
    assert.equal(form.noCheckDeck, id === 'rd_box');
  }
});

test('从 DIY 切换至双打恢复默认卡池和禁限表，保留房间名称与昵称', () => {
  const draft = presetForm(preset('diy_fun'), true);
  draft.roomName = '练习房';
  draft.aiPlayerNames[0] = '星辰';
  draft.customRulePrefix = 'DIY';
  const tag = presetForm(preset('tag_2v2'), true, draft);
  assert.deepEqual(tag, { ...presetForm(preset('tag_2v2'), true), roomName: '练习房', aiPlayerNames: ['星辰', '', '', ''] });
  assert.equal(tag.region, 0);
  assert.equal(tag.banlistChoice, 'default');
  assert.equal(tag.noCheckDeck, false);
});

test('AI 模板遵循令牌权限，普通房间不沿用签发选项', () => {
  const ai = preset('ai_cricket_2v2');
  assert.equal(presetForm(ai, false).issuePlayerTokens, false);
  const form = presetForm(ai, true);
  assert.equal(form.aiTokenCount, 4);
  assert.equal(form.issuePlayerTokens, true);
  assert.equal(presetForm(preset('std_1v1'), true, form).issuePlayerTokens, false);
});
