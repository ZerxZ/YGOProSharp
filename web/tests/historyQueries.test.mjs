import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  clampProposalOffset, fetchReplayPage, proposalPageSize, proposalPath, watchPage
} from '../src/historyQueries.ts';

test('待审与全部提案分别请求，末页审完后可退回有效页', () => {
  const pending = new URL(proposalPath(true, proposalPageSize), 'http://localhost');
  assert.equal(pending.pathname, '/api/v1/diy/proposals');
  assert.equal(pending.searchParams.get('status'), 'pending');
  assert.equal(pending.searchParams.get('offset'), String(proposalPageSize));
  assert.equal(pending.searchParams.get('limit'), String(proposalPageSize));
  const all = new URL(proposalPath(false, 200), 'http://localhost');
  assert.equal(all.searchParams.has('status'), false);
  assert.equal(all.searchParams.get('offset'), '200');
  assert.equal(clampProposalOffset(200, 201), 200);
  assert.equal(clampProposalOffset(200, 200), 200 - proposalPageSize);
  assert.equal(clampProposalOffset(200, 0), 0);
});

test('按战报游标翻页和选手名查询可以读取第 31 条，保留数字昵称和特殊字符', async t => {
  const history = Array.from({ length: 31 }, (_, i) => ({ id: 31 - i, player: i === 30 ? '蓝 #&+' : '123' }));
  t.mock.method(globalThis, 'fetch', async path => {
    const url = new URL(path, 'http://localhost');
    assert.equal(url.pathname, '/api/portal/replays');
    const player = url.searchParams.get('player');
    const before = Number(url.searchParams.get('beforeId') ?? Infinity);
    const limit = Number(url.searchParams.get('limit'));
    const matches = history.filter(r => (!player || r.player === player) && r.id < before);
    return Response.json({
      replays: matches.slice(0, limit),
      nextBeforeId: matches.length > limit ? matches[limit - 1].id : undefined
    });
  });
  const first = await fetchReplayPage('');
  assert.equal(first.replays.length, 30);
  assert.equal(first.nextBeforeId, 2);
  const second = await fetchReplayPage('', first.nextBeforeId);
  assert.deepEqual(second.replays, [history[30]]);
  assert.equal(second.nextBeforeId, undefined);
  assert.deepEqual((await fetchReplayPage(' 蓝 #&+ ')).replays, second.replays);
  assert.deepEqual((await fetchReplayPage('123', 2)).replays, []);
});

test('完整的战报口令按编号直查详情，找不到记录与服务不可用分开处理', async t => {
  const detail = { duelId: 1, replayCode: 'R#1', players: [{ playerName: 'Alice' }] };
  t.mock.method(globalThis, 'fetch', async path => {
    if (path === '/api/portal/replays/1/detail') return Response.json(detail);
    if (path === '/api/portal/replays/2/detail') return Response.json({}, { status: 404 });
    return Response.json({}, { status: 503 });
  });
  const first = await fetchReplayPage(' r#1 ');
  assert.deepEqual(first.detail, detail);
  assert.deepEqual(first.replays, [{ ...detail, id: 1 }]);
  assert.deepEqual((await fetchReplayPage('R#2')).replays, []);
  await assert.rejects(fetchReplayPage('R#3'), { status: 503 });
});

test('切换筛选时取消旧请求，晚到的成功和错误都不会覆盖新结果', async () => {
  const old = Promise.withResolvers();
  const stale = Promise.withResolvers();
  const seen = [];
  const accept = value => seen.push(value);
  const fail = err => seen.push(err.message);
  let oldSignal;
  const stop = watchPage(signal => { oldSignal = signal; return old.promise; }, accept, fail);
  stop();
  assert.equal(oldSignal.aborted, true);
  const stopStale = watchPage(() => stale.promise, accept, fail);
  stopStale();
  watchPage(async () => 'current', accept, fail);
  old.resolve('old');
  stale.reject(new Error('stale'));
  await Promise.allSettled([old.promise, stale.promise]);
  assert.deepEqual(seen, ['current']);
});
