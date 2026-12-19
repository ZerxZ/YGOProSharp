import assert from 'node:assert/strict'
import { test } from 'node:test'
import { chromium } from 'playwright-core'

// 使用本机浏览器和已构建的 dist，全程拦截网络，不占用真实席位。
async function fixture(t) {
  const browser = await chromium.launch({ channel: process.env.BROWSER_CHANNEL || 'chrome' })
  t.after(() => browser.close())
  const page = await browser.newPage({ viewport: { width: 1440, height: 900 } })
  page.setDefaultTimeout(6000)
  const errors = []
  page.on('pageerror', error => errors.push(error.message))
  t.after(() => assert.deepEqual(errors, []))
  await page.route('**/*', route => {
    const { origin, pathname } = new URL(route.request().url())
    if (origin !== 'https://m0.test') return route.abort()
    if (pathname.startsWith('/api/')) return route.fulfill({ status: 503, json: { message: '离线' } })
    return route.fulfill({ path: 'dist' + (pathname === '/' ? '/index.html' : pathname) })
  })
  await page.goto('https://m0.test/')
  const button = name => page.getByRole('button', { name, exact: true })
  const press = name => button(name).click()
  const select = async (label, name) => {
    await page.getByRole('button', { name: new RegExp(label + '$') }).click()
    await page.getByRole('option', { name, exact: true }).click()
  }
  await button('演示模式').waitFor()
  return { page, button, press, select }
}

test('离线 · 筛选、分页、观战、建房与主题', async t => {
  const { page, button, press, select } = await fixture(t)
  const rooms = page.locator('article')
  await rooms.first().waitFor()
  assert.equal(await rooms.count(), 6)
  await page.setViewportSize({ width: 390, height: 820 })
  await select('筛选对局模式', '2v2 Tag')
  await select('筛选决斗引擎', 'KCG')
  assert.equal(await rooms.count(), 1)
  await page.getByRole('searchbox').fill('zz')
  await press('清除筛选')
  await press('下一页')
  assert.match(await rooms.first().innerText(), /1018/)
  await press('上一页')
  await button('观战').first().click()
  await page.getByText('第 3 回合 · 战斗阶段 · 公开视角').waitFor()
  await press('返回大厅')
  await page.getByRole('textbox', { name: '房间名称' }).fill('M0 练习')
  await press('2v2 Tag')
  await press('Managed Ego')
  await page.getByText('允许观战', { exact: true }).click()
  assert.equal(await page.getByRole('switch', { name: '允许观战' }).isChecked(), false)
  await press('创建房间')
  await page.getByText('#1025 · 2v2 Tag · Managed Ego').waitFor()
  await press('返回大厅')
  assert.match(await rooms.first().innerText(), /M0 练习/)
  assert.equal(await page.evaluate(() => document.body.scrollWidth), 390)
  await press('切换到明亮主题')
  await page.reload()
  await button('演示模式').waitFor()
  assert.equal(await page.locator('html').getAttribute('data-theme'), 'light')
})

test('工坊 · 对象约束、技能钩子、保留底稿并送测、模拟缺帧', async t => {
  const { page, button, press, select } = await fixture(t)
  await press('制卡工坊')
  await press('增大代价数值')
  await press('OCG .lua')
  await page.getByText(/CheckLPCost\(tp,600\)/).waitFor()
  await press('添加动作')
  await select('对象', '不取对象')
  await page.getByRole('alert').waitFor()
  assert.equal(await button('送入对拍沙盒').isDisabled(), true)
  await select('对象', '对方表侧怪兽')
  await press('技能钩子 · Ego')
  await page.locator('pre').getByText(/Ego 专属/).waitFor()
  assert.equal(await button('送入对拍沙盒').isDisabled(), true)
  await press('移除技能钩子')
  await page.getByRole('searchbox').fill('焰心')
  await page.getByRole('button', { name: /焰心灵狐/ }).click()
  await page.getByText(/CheckLPCost\(tp,600\)/).waitFor()
  await press('送入对拍沙盒')
  await page.getByText('工坊草稿', { exact: true }).waitFor()
  await select('原生引擎', 'KCG')
  await press('演示对拍')
  await page.getByText('6 帧 · 1 处差异').waitFor()
  await page.getByText('仅看差异', { exact: true }).click()
  assert.equal(await page.locator('.frame-grid').count(), 2)
  await page.getByText('缺帧', { exact: true }).waitFor()
  await press('改用卡库')
  await press('演示对拍')
  await page.getByText('6 帧 · 0 处差异').waitFor()
})

const side = { lp: 8000, handCount: 5, deckCount: 35, extraCount: 0, graveCount: 0, field: [] }
const board = { summary: '公开事件帧', turn: 1, phase: 'main1', activeSeat: 0,
  sides: [side, { ...side, field: [{ zone: 'M', slot: 0, faceUp: false, code: 12345678 }] }] }
const prompt = { summary: '选择目标', kind: 'select', ticket: 'ticket', min: 2, max: 2,
  options: [{ id: 'a', label: '目标甲' }, { id: 'b', label: '目标乙' }] }

test('接口夹具 · 恢复连接、订阅、错误隔离、提交蓝图与快照', async t => {
  const { page, button, press } = await fixture(t)
  let badList = false
  let snapshotId = 's1'
  let revision = 'r1'
  let checks = 0
  let conflict = true
  let deleted = false
  const queries = []
  let bound = ''
  const room = {
    id: 'my+room', players: 2, state: 'playing', capacity: 2, name: '观战测试',
    mode: 'single', engine: 'edo', allowSpectators: true,
  }
  const card = { code: 500, name: '联调样卡', type: '光', level: -1, atk: 200, def: 0, text: '效果' }
  const status = {
    version: 'fixture', snapshotId: 's1',
    engines: ['ygo', 'edo', 'kcg', 'ego'].map(id => ({ id, available: id !== 'ygo' })),
  }
  const items = ['Condition', 'Cost', 'Target', 'Component'].map((slot, i) =>
    ({ slot, name: slot, id: 'part' + i, scope: 'standard', description: 'fixture' }))
  await page.route('https://m0.test/api/**', route => {
    const req = route.request()
    const path = new URL(req.url()).pathname
    const send = (json, status = 200) => route.fulfill({ status, json })
    if (path === '/api/system/status') return send(status)
    if (path === '/api/rooms' && req.method() === 'GET') return send({ items: badList ? 'bad' : [room] })
    if (path === '/api/rooms/my%2Broom/join') {
      assert.deepEqual(req.postDataJSON(), { role: 'spectator' })
      return send({ room, role: 'spectator', streamToken: 'auth' })
    }
    if (path === '/api/rooms' && req.method() === 'POST') {
      assert.equal(req.postDataJSON().engine, 'edo')
      return send({ message: '房间状态冲突', code: 'room_busy' }, 409)
    }
    if (path === '/api/cards') {
      queries.push(new URL(req.url()).searchParams.get('cursor'))
      return send({ items: [card], nextCursor: queries.at(-1) ? null : 'old', snapshotId })
    }
    if (path === '/api/diy/copies') {
      assert.deepEqual(req.postDataJSON(), { baseSnapshotId: snapshotId })
      return send({ copyId: 'copy', revision, baseSnapshotId: snapshotId }, 201)
    }
    if (path === '/api/diy/copies/copy/cards/500') {
      assert.equal(req.method(), 'PUT')
      assert.equal(req.postDataJSON().revision, revision)
      assert.equal(req.postDataJSON().blueprint.blocks.length, 4)
      revision = 'r2'
      return send({ revision })
    }
    if (path === '/api/diy/copies/copy/archive') {
      assert.equal(req.method(), 'PUT')
      assert.match(req.postData(), /name="revision"\s+r2/)
      assert.match(req.postData(), /name="file"; filename="demo.zip"/)
      revision = 'r3'
      return send({ revision })
    }
    if (path === '/api/diy/copies/copy/preflight') {
      assert.deepEqual(req.postDataJSON(), { revision })
      if (++checks === 1) return send({ ready: false, diagnostics: [{ severity: 'error', block: null, message: '脚本校验失败' }], preflightId: null })
      return send({ ready: true, diagnostics: [], preflightId: 'p' + checks })
    }
    if (path === '/api/diy/copies/copy/publish') {
      assert.deepEqual(req.postDataJSON(), { revision, baseSnapshotId: 's1', preflightId: 'p' + checks })
      if (conflict) { conflict = false; return send({ message: '快照变化' }, 409) }
      snapshotId = 's2'
      return send({ snapshotId, previousSnapshotId: 's1' })
    }
    if (path === '/api/diy/copies/copy' && req.method() === 'DELETE') {
      deleted = true
      return route.fulfill({ status: 204 })
    }
    if (path === '/api/diy/components') return send({ version: 'd1', items })
    if (path === '/api/diy/preview') {
      const { blueprint, source, text, dictionaryVersion, cardCode } = req.postDataJSON()
      if (source !== 'blueprint') {
        assert.equal(dictionaryVersion, 'd1')
        assert.equal(cardCode, 500)
        const valid = source === 'lua' && text === 'edited'
        return send({ description: '解析结果', ers: '', lua: null,
          diagnostics: valid ? [] : [{ block: 1, severity: 'error', message: '语法不支持' }],
          blueprint: valid ? { dictionaryVersion, cardCode, blocks: [...items, items[3]].map(({ id }) => ({ id, args: { amount: null } })) } : null })
      }
      assert.equal(blueprint.blocks[3].id, 'part3')
      return send({ blueprint, ers: 'ers text', lua: 'lua text', diagnostics: [], description: '预览文本' })
    }
    if (path === '/api/sandbox/run') {
      const body = req.postDataJSON()
      assert.equal(body.native, 'edo')
      assert.equal(body.snapshotId, 's1')
      assert.equal(body.blueprint.cardCode, 500)
      return send({ frames: [{ seq: 5, native: null, ego: { event: 'MSG_START', summary: '测试摘要' }, equal: false }] })
    }
    return send({}, 404)
  })
  await page.routeWebSocket('**/ws/rooms/**', ws => {
    assert.equal(ws.url(), 'wss://m0.test/ws/rooms/my%2Broom')
    ws.onMessage(data => {
      const message = JSON.parse(data)
      assert.equal(message.type, 'bind')
      bound = message.streamToken
      ws.send(JSON.stringify({ seq: 1, type: 'board', duelId: 'd1', data: board }))
    })
  })
  await press('演示模式')
  await press('重新连接')
  await button('服务在线').waitFor()
  await press('观战')
  await page.getByText('公开事件帧').waitFor()
  assert.equal(bound, 'auth')
  assert.doesNotMatch(await page.getByRole('dialog').innerText(), /12345678|准备开局|提交应答/)
  await press('返回大厅')
  assert.equal(await button('Classic YGO').isDisabled(), true)
  await press('创建房间')
  await page.getByText('房间状态冲突').waitFor()
  await press('返回大厅')
  badList = true
  await press('刷新房间列表')
  await page.getByText(/接口格式不匹配/).waitFor()
  assert.equal(await page.locator('article').count(), 0)
  badList = false
  await press('重试')
  await button('观战').waitFor()
  await press('制卡工坊')
  await page.getByText('预览文本').waitFor()
  await press('送入对拍沙盒')
  await press('开始对拍')
  await page.getByText('测试摘要').waitFor()
  await press('制卡工坊')
  await page.setViewportSize({ width: 390, height: 820 })
  await press('编辑并反向解析')
  const ers = page.getByLabel('ers 脚本')
  await ers.fill('invalid')
  await press('反向解析')
  await page.getByText(/语法不支持/).waitFor()
  assert.equal(await ers.inputValue(), 'invalid')
  await press('OCG .lua')
  await press('编辑并反向解析')
  await page.getByLabel('lua 脚本').fill('edited')
  await press('反向解析')
  await page.getByText(/4 → 5/).waitFor()
  const pieces = page.locator('.piece')
  assert.equal(await pieces.count(), 4)
  await press('确认同步积木')
  assert.equal(await pieces.count(), 5)
  await press('撤销脚本同步')
  assert.equal(await pieces.count(), 4)
  await press('下一页')
  await page.getByText('第 2 页').waitFor()
  await press('创建工作副本')
  await press('写入卡牌草稿')
  await press('预检副本')
  await page.getByText('脚本校验失败').waitFor()
  assert.ok(await button('发布副本').isDisabled())
  await press('预检副本')
  await page.getByText('预检通过').waitFor()
  await page.getByLabel('选择工坊归档').setInputFiles({ name: 'demo.zip', mimeType: 'application/zip', buffer: Buffer.from('mock') })
  await press('上传归档')
  await page.getByText(/版本 r3/).waitFor()
  assert.ok(await button('发布副本').isDisabled())
  assert.equal(await page.evaluate(() => document.body.scrollWidth), 390)
  await press('预检副本')
  await press('发布副本')
  await page.getByText(/409.*快照变化/).waitFor()
  assert.ok(await button('发布副本').isDisabled())
  await press('预检副本')
  await press('发布副本')
  await page.getByText(/发布成功 · 新快照 s2/).waitFor()
  await page.locator('.library:visible').getByText('第 1 页').waitFor()
  assert.ok(queries.includes('old'))
  assert.equal(queries.at(-1), null)
  await press('创建工作副本')
  await press('丢弃副本')
  await page.getByText('已丢弃工作副本。').waitFor()
  assert.ok(deleted)
})

test('实时桌 · 绑定、人机、准备、多选、错误重试、单选与终局', async t => {
  const { page, button, press } = await fixture(t)
  const room = { id: 'r', name: '练习房', mode: 'single', engine: 'ego', players: 1,
    capacity: 2, state: 'waiting', allowSpectators: true }
  const seats = [{ seatIndex: 0, playerName: '玩家', isReady: false, isBot: false }]
  let emit
  let seq = 0
  let answers = 0
  const lobby = () => emit('room', { room, seats, score: [0, 0], summary: '等待准备中' })
  await page.route('https://m0.test/api/**', route => {
    const req = route.request()
    const path = new URL(req.url()).pathname
    const send = json => route.fulfill({ json })
    if (path === '/api/system/status') return send({ version: 'test', snapshotId: 's1',
      engines: ['ygo', 'edo', 'kcg', 'ego'].map(id => ({ id, available: id === 'ego', reason: null })) })
    if (path === '/api/rooms') return send(req.method() === 'GET' ? { items: [] }
      : { room, role: 'player', streamToken: 'token' })
    assert.equal(path, '/api/rooms/r/bot')
    assert.deepEqual(req.postDataJSON(), { name: 'EgoBot-Alpha' })
    seats.push({ seatIndex: 1, playerName: 'EgoBot-Alpha', isReady: true, isBot: true })
    room.players++
    return send({ room })
  })
  await page.routeWebSocket('**/ws/rooms/r', ws => {
    emit = (type, data) => ws.send(JSON.stringify({ type, data, duelId: 'd1', seq: ++seq }))
    ws.onMessage(raw => {
      const msg = JSON.parse(raw)
      if (!seq) {
        assert.deepEqual(msg, { type: 'bind', streamToken: 'token' })
        return lobby()
      }
      if (msg.type === 'ready') {
        assert.deepEqual(msg, { type: 'ready' })
        if (room.players === 1) return lobby()
        room.state = 'playing'
        lobby()
        emit('board', board)
        emit('prompt', { ...prompt, expiresAt: new Date(Date.now() + 60000).toISOString() })
        return
      }
      const single = ++answers === 3
      assert.deepEqual(msg, { type: 'answer', duelId: 'd1', seq, ticket: single ? 'next' : 'ticket',
        optionIds: single ? ['b'] : ['a', 'b'] })
      if (answers === 1) emit('error', { code: 'retry', summary: '重试应答' })
      else if (!single) emit('prompt', { ...prompt, ticket: 'next', min: 1, max: 1,
        expiresAt: new Date(Date.now() + 60000).toISOString() })
      else emit('end', { summary: '终局', winnerSide: 0, reason: 1, score: [1, 0] })
    })
  })
  await press('演示模式')
  await press('重新连接')
  await button('服务在线').waitFor()
  await page.setViewportSize({ width: 390, height: 820 })
  await press('创建房间')
  await press('准备开局')
  await button('已提交准备').waitFor()
  await press('添加人机')
  await page.getByText(/人机已加入/).waitFor()
  await press('准备开局')
  await press('目标甲')
  assert.ok(await button('提交应答').isDisabled())
  await press('目标乙')
  await press('提交应答')
  await page.getByText(/重试应答/).waitFor()
  await press('提交应答')
  await page.getByText(/选择 1 项/).waitFor()
  await press('目标甲')
  await press('目标乙')
  await press('提交应答')
  await page.getByText('比分 1 : 0').waitFor()
  assert.equal(await button('提交应答').count(), 0)
  assert.equal(await page.evaluate(() => document.body.scrollWidth), 390)
})
