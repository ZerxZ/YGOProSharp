import type { Blueprint, Dictionary, Preview, Result, Trial } from './contracts'

const lp = { min: 100, max: 2000, step: 100, initial: 500 }

export const dictionary: Dictionary = {
  version: 'demo-1',
  items: [
    { slot: 'Condition', id: 'summon', name: '通常召唤成功时', scope: 'standard', description: '这张卡通常召唤成功时，可以发动。' },
    { slot: 'Condition', id: 'special', name: '特殊召唤成功时', scope: 'standard', description: '这张卡特殊召唤成功时，可以发动。' },
    { slot: 'Cost', id: 'pay', name: '支付基本分', scope: 'standard', description: '支付 {amount} LP。', amount: lp },
    { slot: 'Cost', id: 'free', name: '无需代价', scope: 'standard', description: '' },
    { slot: 'Target', id: 'ally', name: '己方表侧怪兽', scope: 'standard', description: '以自己场上 1 只表侧表示怪兽为对象。' },
    { slot: 'Target', id: 'enemy', name: '对方表侧怪兽', scope: 'standard', description: '以对方场上 1 只表侧表示怪兽为对象。' },
    { slot: 'Target', id: 'none', name: '不取对象', scope: 'standard', description: '' },
    { slot: 'Component', id: 'boost', name: '提升攻击力', scope: 'standard', description: '对象的攻击力直到回合结束时上升 {amount}。', amount: { ...lp, initial: 800 } },
    { slot: 'Component', id: 'destroy', name: '破坏对象', scope: 'standard', description: '破坏那只怪兽。' },
    { slot: 'Component', id: 'draw', name: '从卡组抽卡', scope: 'standard', description: '自己抽 {amount} 张卡。', amount: { min: 1, max: 3, step: 1, initial: 1 } },
    { slot: 'Component', id: 'recover', name: '回复基本分', scope: 'standard', description: '自己回复 {amount} LP。', amount: lp },
    { slot: 'Hook', id: 'charge', name: '积累技能能量', scope: 'ego', description: '结算成功后，己方技能能量增加 1。' },
  ],
}

export function preview({ cardCode, blocks }: Blueprint): Preview {
  const has = (id: string) => blocks.some(b => b.id === id)
  const diagnostics: Preview['diagnostics'] = []
  const actions = blocks.filter(b => ['draw', 'boost', 'destroy', 'recover'].includes(b.id))
  if (has('none') === (has('boost') || has('destroy'))) {
    diagnostics.push({ severity: 'error', block: 2, message: has('none')
      ? '提升攻击力或破坏效果需要选定怪兽。' : '当前动作不使用对象，请将对象设为「不取对象」。' })
  }
  if (actions.some((a, i) => a.id === 'destroy' && actions.slice(i + 1).some(b => ['boost', 'destroy'].includes(b.id)))) {
    diagnostics.push({ severity: 'error', block: null, message: '破坏后不能再次操作同一对象，请调整动作顺序。' })
  }
  const description = blocks.map(b => dictionary.items.find(e => e.id === b.id)?.description
    .replace('{amount}', String(b.args.amount))).join('')
  const ers = [`card ${cardCode}`, ...blocks.map(b => `  ${b.id} ${b.args.amount ?? ''}`.trimEnd()), 'end'].join('\n')
  const lua = ['-- 演示片段，未编译', 'local s,id=GetID()', 'function s.initial_effect(c)',
    '  local e=Effect.CreateEffect(c)', '  e:SetType(EFFECT_TYPE_SINGLE+EFFECT_TYPE_TRIGGER_O)',
    has('special') ? '  e:SetCode(EVENT_SPSUMMON_SUCCESS)' : '  e:SetCode(EVENT_SUMMON_SUCCESS)']
  if (has('pay')) {
    const cost = blocks.find(b => b.id === 'pay')?.args.amount
    lua.push('  e:SetCost(function(e,tp,eg,ep,ev,re,r,rp,chk)',
      `    if chk==0 then return Duel.CheckLPCost(tp,${cost}) end`, `    Duel.PayLPCost(tp,${cost})`, '  end)')
  }
  if (!has('none')) {
    const range = has('ally') ? 'LOCATION_MZONE,0' : '0,LOCATION_MZONE'
    lua.push('  e:SetProperty(EFFECT_FLAG_CARD_TARGET)', '  e:SetTarget(function(e,tp,eg,ep,ev,re,r,rp,chk)',
      `    if chk==0 then return Duel.IsExistingTarget(Card.IsFaceup,tp,${range},1,nil) end`,
      `    Duel.SelectTarget(tp,Card.IsFaceup,tp,${range},1,1,nil)`, '  end)')
  }
  lua.push('  e:SetOperation(function(e,tp)')
  if (!has('none')) lua.push('    local tc=Duel.GetFirstTarget()')
  for (const { id, args } of actions) {
    if (id === 'boost') lua.push('    if tc and tc:IsRelateToEffect(e) and tc:IsFaceup() then',
      '      local a=Effect.CreateEffect(e:GetHandler())', '      a:SetType(EFFECT_TYPE_SINGLE)',
      '      a:SetCode(EFFECT_UPDATE_ATTACK)', `      a:SetValue(${args.amount})`,
      '      a:SetReset(RESET_EVENT+RESETS_STANDARD+RESET_PHASE+PHASE_END)', '      tc:RegisterEffect(a)', '    end')
    if (id === 'destroy') lua.push('    if tc and tc:IsRelateToEffect(e) then Duel.Destroy(tc,REASON_EFFECT) end')
    if (id === 'draw') lua.push(`    Duel.Draw(tp,${args.amount},REASON_EFFECT)`)
    if (id === 'recover') lua.push(`    Duel.Recover(tp,${args.amount},REASON_EFFECT)`)
  }
  lua.push('  end)', '  c:RegisterEffect(e)', 'end')
  return { ers, lua: has('charge') || diagnostics.length ? null : lua.join('\n'), description, diagnostics }
}

export function sampleRun({ native, blueprint, cardCode }: Trial): Result {
  const special = blueprint?.blocks.some(b => b.id === 'special')
  const events = [
    { event: 'MSG_START', summary: '第 1 回合 · 主要阶段 1' },
    { event: special ? 'MSG_SPSUMMONED' : 'MSG_SUMMONED', summary: `卡片 #${cardCode} 登场` },
    { event: 'MSG_CHAINING', summary: '宣言发动效果 · 连锁 1' },
    { event: 'MSG_CHAINED', summary: '确认入链' },
    { event: 'MSG_CHAIN_SOLVED', summary: blueprint ? preview(blueprint).description : '效果处理完毕' },
    { event: 'MSG_CHAIN_END', summary: '连锁结束' },
  ]
  return { frames: events.map((frame, i) => {
    const mismatch = native === 'kcg' && i === 4
    return { seq: i + 1, native: frame, ego: mismatch ? null : frame, equal: !mismatch }
  }) }
}
