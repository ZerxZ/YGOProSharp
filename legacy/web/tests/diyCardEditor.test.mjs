import { test } from 'node:test';
import assert from 'node:assert/strict';
import { DiyStudioEditor, hasUnsavedChanges, isSaveShortcut, readEditableCard } from '../src/diy/diyCardEditor.ts';
import { generateSmartLuaTemplate, packSetcodes, unpackSetcodes, readMaskHex } from '../src/diy/ygoCardTaxonomy.ts';

const id = 100101;
const path = (pkg) => `/api/v1/diy/packages/${pkg}/cards`;
const list = (pkg) => ({ packageId: pkg, cards: [{ card: { id } }], stringsConf: { rawContent: pkg } });
const detail = (pkg, scriptContent) => ({
  detail: { packageId: pkg, card: { id, name: pkg, type: 2, setcode: 16, category: 8 }, scriptContent, hasImage: pkg === 'A' }
});

function setup() {
  const writes = [];
  const delayed = new Map();
  const editor = new DiyStudioEditor(async (url, init) => {
    if (init) writes.push({ url, ...init });
    if (delayed.has(url)) {
      const request = delayed.get(url);
      delayed.delete(url);
      return request.promise;
    }
    if (init) return { success: true };
    const pkg = url.split('/')[5];
    return url === path(pkg) ? list(pkg) : detail(pkg, pkg === 'A' ? '-- A' : null);
  });
  const delay = url => {
    const request = Promise.withResolvers();
    delayed.set(url, request);
    return request;
  };
  const open = async pkg => {
    editor.selectPackage(pkg);
    await editor.refreshCards();
    await editor.selectCard(editor.snapshot(), id);
    return editor.snapshot();
  };
  return { editor, writes, delay, open };
}

test('保存、提案和删除始终绑定打开时的来源库，卡表变更后阻止旧草稿写入', async () => {
  const { editor, writes, delay, open } = setup();
  const sourceCdb = 'z expansion.cdb';
  const loaded = delay(path('A') + '/' + id);
  loaded.resolve({ detail: { ...detail('A', '-- Lua').detail, sourceCdb, sourceCount: 2 } });
  const a = await open('A');
  assert.equal(a.draft.sourceCdb, sourceCdb);
  assert.equal(a.draft.sourceCount, 2);
  await editor.write(a, 'save');
  await editor.write(editor.snapshot(), 'proposal');
  assert.equal(JSON.parse(writes[0].body).sourceCdb, sourceCdb);
  assert.equal(JSON.parse(writes[1].body).payload.cards[0].sourceCdb, sourceCdb);
  const changed = delay(path('A'));
  changed.resolve({ ...list('A'), cards: [{ card: { id }, sourceCdb: 'cards.cdb' }] });
  await editor.refreshCards();
  await assert.rejects(editor.write(editor.snapshot(), 'save'), /来源库/);
  await assert.rejects(editor.write(editor.snapshot(), 'delete'), /来源库/);
  assert.equal(writes.length, 2);
  const refresh = delay(path('A'));
  refresh.resolve({ ...list('A'), cards: [{ card: { id }, sourceCdb }] });
  await editor.refreshCards();
  await editor.write(editor.snapshot(), 'delete');
  assert.equal(writes[2].url, path('A') + '/' + id + '?sourceCdb=z%20expansion.cdb');
});

test('同卡密切包时立即注销旧草稿、图像和脚本，迟到的列表和详情不覆盖新包', async () => {
  const { editor, writes, delay, open } = setup();
  const a = await open('A');
  editor.edit(a.revision, { lua: '-- edit' });
  assert.equal(hasUnsavedChanges(editor.snapshot(), false), true);
  const oldList = delay(path('A'));
  const oldDetail = delay(path('A') + '/' + id);
  const refresh = editor.refreshCards();
  const request = editor.selectCard(editor.snapshot(), id);
  const loading = editor.snapshot();
  assert.equal(loading.draft, null);
  await editor.write(loading, 'save');
  const b = await open('B');
  oldDetail.resolve(detail('A', '-- stale'));
  oldList.resolve(list('A'));
  await Promise.all([request, refresh]);
  editor.edit(a.revision, { lua: '-- late' });
  editor.editStrings(a.revision, 'late');
  for (const action of ['save', 'delete', 'image', 'proposal', 'strings']) await editor.write(a, action);
  assert.deepEqual(writes, []);
  assert.equal(editor.snapshot(), b);
  assert.equal(b.draft.lua, '');
  assert.equal(b.draft.hasImage, false);
  assert.equal(b.draft.card.name, 'B');
  assert.equal(b.strings, 'B');
  await editor.write(b, 'save');
  assert.equal(writes[0].url, path('B') + '/' + id);
  assert.equal(JSON.parse(writes[0].body).card.name, 'B');
});

test('同包同卡重复打开也区分请求版本，失败后不可写，切回原包不会复用旧快捷键', async () => {
  const { editor, writes, delay, open } = setup();
  const a = await open('A');
  const stale = delay(path('A') + '/' + id);
  const pending = editor.selectCard(a, id);
  await editor.selectCard(editor.snapshot(), id);
  stale.resolve(detail('A', '-- delayed'));
  await pending;
  assert.equal(editor.snapshot().draft.lua, '-- A');
  const mismatch = delay(path('A') + '/' + id);
  const failed = editor.selectCard(editor.snapshot(), id);
  mismatch.resolve(detail('B'));
  await assert.rejects(failed, /不匹配/);
  assert.equal(editor.snapshot().draft, null);
  await editor.write(editor.snapshot(), 'delete');
  await open('B');
  await open('A');
  for (const event of [{ ctrlKey: true, key: 's' }, { metaKey: true, key: 'S' }]) {
    assert.ok(isSaveShortcut(event));
    await editor.write(a, 'save', { autoReload: true });
  }
  assert.ok(!isSaveShortcut({ key: 's' }));
  assert.ok(!isSaveShortcut({ ctrlKey: true, shiftKey: true, key: 's' }));
  assert.deepEqual(writes, []);
});

test('保存中不能再删卡或二次提交，删除后旧按钮及快捷键无法复活原卡', async () => {
  const { editor, writes, delay, open } = setup();
  const b = await open('B');
  const save = delay(path('B') + '/' + id);
  const saving = editor.write(b, 'save');
  editor.selectPackage('A');
  await editor.write(editor.snapshot(), 'delete');
  await editor.write(editor.snapshot(), 'save');
  assert.equal(editor.snapshot().packageId, 'B');
  assert.equal(writes.length, 1);
  save.resolve({ success: true });
  await saving;
  const saved = editor.snapshot();
  await editor.write(saved, 'delete');
  assert.equal(editor.snapshot().draft, null);
  await editor.write(saved, 'save');
  await editor.write(editor.snapshot(), 'save');
  assert.deepEqual(writes.map(r => [r.method, r.url]), [['PUT', path('B') + '/' + id], ['DELETE', path('B') + '/' + id]]);
});

test('原卡不可改密，新卡不可删除或覆盖已有卡，失败保存保留可重试的草稿', async () => {
  const { editor, writes, delay, open } = setup();
  const b = await open('B');
  editor.edit(b.revision, { card: { ...b.draft.card, id: id + 1 } });
  assert.equal(editor.snapshot().draft.card.id, id);
  editor.newCard(b, b.draft.card, '');
  await assert.rejects(editor.write(editor.snapshot(), 'save'), /已有记录/);
  editor.edit(editor.snapshot().revision, { card: { ...b.draft.card, id: 0 } });
  await assert.rejects(editor.write(editor.snapshot(), 'save'), /正整数/);
  editor.edit(editor.snapshot().revision, { card: { ...b.draft.card, id: id + 1 } });
  await editor.write(editor.snapshot(), 'delete');
  assert.equal(writes.length, 0);
  const failed = delay(path('B') + '/' + (id + 1));
  const saving = editor.write(editor.snapshot(), 'save');
  failed.reject(new Error('offline'));
  await assert.rejects(saving, /offline/);
  assert.equal(editor.snapshot().pending, null);
  assert.ok(hasUnsavedChanges(editor.snapshot(), false));
  await editor.write(editor.snapshot(), 'save');
  assert.ok(!hasUnsavedChanges(editor.snapshot(), false));
  assert.equal(editor.snapshot().draft.original.id, id + 1);
});

test('无脚本时只改名不生成模板，有脚本时未改发 null、主动删除发空串', async () => {
  const { editor, writes, open } = setup();
  const b = await open('B');
  editor.edit(b.revision, { card: { ...b.draft.card, name: 'new name' } });
  assert.ok(isSaveShortcut({ ctrlKey: true, key: 's' }));
  await editor.write(editor.snapshot(), 'save', { autoReload: true });
  assert.equal(JSON.parse(writes.at(-1).body).luaScript, null);
  editor.edit(b.revision, { lua: generateSmartLuaTemplate(b.draft.card) });
  await editor.write(editor.snapshot(), 'save');
  assert.match(JSON.parse(writes.at(-1).body).luaScript, /Duel\.Draw/);
  const a = await open('A');
  await editor.write(a, 'proposal');
  assert.equal(JSON.parse(writes.at(-1).body).payload.cards[0].luaScript, null);
  editor.edit(a.revision, { lua: '' });
  await editor.write(editor.snapshot(), 'save');
  assert.equal(JSON.parse(writes.at(-1).body).luaScript, '');
});

test('同包重新导入清空草稿并使旧配置写入失效，新建卡片仍可保存脚本与上传卡图', async () => {
  const { editor, writes, open } = setup();
  const a = await open('A');
  editor.editStrings(a.revision, 'changed');
  assert.ok(hasUnsavedChanges(editor.snapshot(), true));
  const old = editor.snapshot();
  await editor.replacePackage(old, async () => 'A');
  await editor.refreshCards();
  editor.editStrings(old.revision, 'stale');
  assert.equal(editor.snapshot().strings, 'A');
  assert.equal(editor.snapshot().draft, null);
  await editor.write(old, 'strings');
  await editor.write(editor.snapshot(), 'save');
  assert.deepEqual(writes, []);
  const card = { ...a.draft.card, id: id + 1 };
  const lua = generateSmartLuaTemplate(card);
  editor.newCard(editor.snapshot(), card, lua);
  const file = new File(['png'], 'art.png', { type: 'image/png' });
  await editor.write(editor.snapshot(), 'image', { image: file });
  assert.equal(writes[0].url, path('A') + '/100102/image');
  assert.equal(editor.snapshot().draft.hasImage, true);
  await editor.write(editor.snapshot(), 'save');
  assert.equal(JSON.parse(writes[1].body).luaScript, lua);
  assert.equal(editor.snapshot().cards.at(-1).card.id, id + 1);
});

test('完整 JSON 读改写保留两个 64 位字段，包括最高位和超过安全整数的末位', async () => {
  const { editor, writes, delay, open } = setup();
  for (const [a, b] of [[0x1001100210031001n, 16n], [-9223372036854775807n, 9223372036854775807n], [9223372036854775807n, -9223372036854775808n]]) {
    const hex = v => '0x' + BigInt.asUintN(64, v).toString(16);
    const payload = JSON.parse(`{"id":${id},"name":"test","type":2,"setcode":${a},"setcodeHex":"${hex(a)}","category":${b},"categoryHex":"${hex(b)}"}`);
    const waiting = delay(path('B') + '/' + id);
    waiting.resolve({ detail: { ...detail('B', null).detail, card: payload } });
    const state = await open('B');
    editor.edit(state.revision, { card: { ...state.draft.card, name: 'renamed' } });
    for (const op of ['proposal', 'save']) {
      await editor.write(editor.snapshot(), op);
      const body = JSON.parse(writes.at(-1).body);
      const card = body.card ?? body.payload.cards[0].card;
      assert.equal(card.name, 'renamed');
      assert.equal(card.setcodeHex, hex(a));
      assert.equal(card.categoryHex, hex(b));
      assert.ok(!Object.hasOwn(card, 'setcode') && !Object.hasOwn(card, 'category'));
    }
  }
});

test('拒绝损失精度的旧数字和非法位字段，空系列槽不移动后续字段', async () => {
  assert.equal(readMaskHex(null, '-9223372036854775807'), '0x8000000000000001');
  assert.equal(readMaskHex(null, -1), '0xffffffffffffffff');
  assert.equal(readMaskHex(null, 16), '0x10');
  assert.throws(() => readEditableCard({ setcode: 0x1001100210031001 }), /无损/);
  for (const raw of ['0x-8000000000000000', '0x', 'g', '', '0x10000000000000000'])
    assert.throws(() => readMaskHex(raw, 16), /十六进制/);
  assert.equal(packSetcodes(unpackSetcodes('0xf000000010010000')), '0xf000000010010000');
  assert.equal(packSetcodes(['1', '', '', '8000']), '0x8000000000000001');
  assert.throws(() => packSetcodes(['10000']), /十六进制/);
  const { editor, writes, open } = setup();
  const a = await open('A');
  editor.edit(a.revision, { card: { ...a.draft.card, categoryHex: '0xZ' } });
  await assert.rejects(editor.write(editor.snapshot(), 'save'), /十六进制/);
  assert.deepEqual(writes, []);
});
