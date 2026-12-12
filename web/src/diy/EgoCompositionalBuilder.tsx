import React, { useEffect, useMemo, useState } from 'react';
import { Button, Chip, Surface, Tabs } from '@heroui/react';
import {
  Blocks,
  Check,
  Copy,
  Flame,
  Layers,
  Plus,
  ShieldAlert,
  Sparkles,
  Trash2,
  Wand2,
  Zap
} from 'lucide-react';
import { CodeMirrorEditor } from '../components/CodeMirrorEditor';
import {
  ACTION_CATALOG,
  compileComposerOutputs,
  COMPOSER_TEMPLATES,
  CONDITION_CATALOG,
  COST_CATALOG,
  EgoComposerActionSpec,
  EgoComposerConditionSpec,
  EgoComposerDocumentState,
  EgoComposerEntityKind,
  EgoComposerSlotSpec,
  EgoComposerStampSpec,
  EgoTargetPlayerMode,
  EgoVisualOverlayMeta,
  KEYWORD_OPTIONS,
  nextComposerUid,
  TRIGGER_CATALOG
} from './egoCardComposer';
import { EditableDiyCard } from './ygoCardTaxonomy';

type CodeViewTab = 'ers' | 'erc' | 'edo_lua' | 'ygo_lua' | 'json';

export interface EgoCompositionalBuilderProps {
  card: EditableDiyCard;
  doc: EgoComposerDocumentState;
  onChangeCard: (next: EditableDiyCard) => void;
  onChangeDoc: (next: EgoComposerDocumentState) => void;
  onSyncLuaScript?: (luaCode: string) => void;
  onOverlayChange?: (overlay: EgoVisualOverlayMeta) => void;
  accent?: 'indigo' | 'emerald';
  notify?: (msg: string, kind?: 'ok' | 'err') => void;
}

export function EgoCompositionalBuilder({
  card,
  doc,
  onChangeCard,
  onChangeDoc,
  onSyncLuaScript,
  onOverlayChange,
  accent = 'indigo',
  notify
}: EgoCompositionalBuilderProps) {
  const [autoSync, setAutoSync] = useState(true);
  const [codeTab, setCodeTab] = useState<CodeViewTab>('ers');
  const [copiedCode, setCopiedCode] = useState(false);

  const compiled = useMemo(() => compileComposerOutputs(card, doc), [card, doc]);

  useEffect(() => {
    onOverlayChange?.({
      entityKind: doc.entityKind,
      skillSpeed: doc.skillSpeed,
      character: doc.character,
      relicRarity: doc.relicRarity,
      stamps: doc.stamps
    });
  }, [doc.entityKind, doc.skillSpeed, doc.character, doc.relicRarity, doc.stamps, onOverlayChange]);

  const applyCompiledToCardAndLua = (
    targetCard: EditableDiyCard,
    targetDoc: EgoComposerDocumentState,
    toast?: string
  ) => {
    const out = compileComposerOutputs(targetCard, targetDoc);
    onChangeCard({
      ...targetCard,
      desc: out.synthesizedDesc,
      strings: out.hintStrings.length > 0 ? out.hintStrings : targetCard.strings
    });
    onSyncLuaScript?.(out.edoLuaSource);
    if (toast && notify) notify(toast);
  };

  const commitDoc = (nextDoc: EgoComposerDocumentState, nextCard: EditableDiyCard = card) => {
    onChangeDoc(nextDoc);
    if (autoSync) {
      applyCompiledToCardAndLua(nextCard, nextDoc);
    } else if (nextCard !== card) {
      onChangeCard(nextCard);
    }
  };

  const switchEntityKind = (entityKind: EgoComposerEntityKind) => {
    const defaultTrigger =
      entityKind === 'skill' ? 'skill_main' : entityKind === 'relic' ? 'turn_end' : 'on_spsummon';
    const nextSlots =
      doc.slots.length > 0
        ? doc.slots.map((s, idx) => (idx === 0 ? { ...s, trigger: defaultTrigger } : s))
        : [
            {
              id: nextComposerUid('slot'),
              trigger: defaultTrigger,
              hardOncePerTurn: true,
              oncePerDuel: entityKind === 'skill',
              everyNTriggers: 1,
              conditions: [],
              costs: [],
              actions: [{ id: nextComposerUid('act'), kind: 'draw' as const, amount: 1, player: 'self' as const }]
            }
          ];
    commitDoc({ ...doc, entityKind, slots: nextSlots });
  };

  const applyPresetTemplate = (presetId: string) => {
    const preset = COMPOSER_TEMPLATES.find((p) => p.id === presetId);
    if (!preset) return;
    const clonedDoc: EgoComposerDocumentState = JSON.parse(JSON.stringify(preset.doc));
    const mergedCard: EditableDiyCard = {
      ...card,
      ...preset.cardPatch
    };
    onChangeDoc(clonedDoc);
    applyCompiledToCardAndLua(mergedCard, clonedDoc, `已载入组合模板：${preset.title}`);
  };

  const updateSlot = (slotIdx: number, patch: Partial<EgoComposerSlotSpec>) => {
    const nextSlots = doc.slots.map((s, i) => (i === slotIdx ? { ...s, ...patch } : s));
    commitDoc({ ...doc, slots: nextSlots });
  };

  const addSlot = () => {
    const defaultTrigger =
      doc.entityKind === 'skill' ? 'skill_main' : doc.entityKind === 'relic' ? 'turn_end' : 'ignition_mzone';
    const nextSlot: EgoComposerSlotSpec = {
      id: nextComposerUid('slot'),
      trigger: defaultTrigger,
      hardOncePerTurn: true,
      oncePerDuel: false,
      everyNTriggers: 1,
      conditions: [],
      costs: [],
      actions: [{ id: nextComposerUid('act'), kind: 'draw', amount: 1, player: 'self' }]
    };
    commitDoc({ ...doc, slots: [...doc.slots, nextSlot] });
  };

  const removeSlot = (slotIdx: number) => {
    const nextSlots = doc.slots.filter((_, i) => i !== slotIdx);
    commitDoc({ ...doc, slots: nextSlots });
  };

  const addCondition = (slotIdx: number, kind: EgoComposerConditionSpec['kind'] = 'opp_monsters') => {
    const meta = CONDITION_CATALOG.find((c) => c.kind === kind) || CONDITION_CATALOG[0];
    const cond: EgoComposerConditionSpec = {
      id: nextComposerUid('cond'),
      kind,
      amount: meta.defaultAmount,
      player: 'self',
      zone: 'mzone'
    };
    const slot = doc.slots[slotIdx];
    updateSlot(slotIdx, { conditions: [...slot.conditions, cond] });
  };

  const addCost = (slotIdx: number, kind: EgoComposerActionSpec['kind'] = 'pay_lp') => {
    const meta = COST_CATALOG.find((c) => c.kind === kind) || COST_CATALOG[0];
    const cost: EgoComposerActionSpec = {
      id: nextComposerUid('cost'),
      kind,
      amount: meta.defaultAmount,
      player: 'self'
    };
    const slot = doc.slots[slotIdx];
    updateSlot(slotIdx, { costs: [...slot.costs, cost] });
  };

  const addAction = (slotIdx: number, kind: EgoComposerActionSpec['kind'] = 'draw') => {
    const meta = ACTION_CATALOG.find((a) => a.kind === kind) || ACTION_CATALOG[0];
    const act: EgoComposerActionSpec = {
      id: nextComposerUid('act'),
      kind,
      amount: meta.defaultAmount,
      player: kind === 'damage' ? 'opponent' : 'self',
      zone: kind === 'spsummon_zone' ? 'grave' : 'hand',
      cardCode: 89631139,
      cardName: '青眼白龙',
      keyword: 'pierce',
      flag: kind === 'negate_chain'
    };
    const slot = doc.slots[slotIdx];
    updateSlot(slotIdx, { actions: [...slot.actions, act] });
  };

  const addStamp = () => {
    const nextStamp: EgoComposerStampSpec = {
      id: nextComposerUid('stamp'),
      key: `stamp:upgrade_${doc.stamps.length + 1}`,
      name: doc.stamps.length === 0 ? '狂战刻印' : '星界祝福',
      badge: doc.stamps.length === 0 ? '🔥 ATK+500' : '⚡ 贯通',
      attackDelta: 500,
      defenseDelta: 0,
      levelDelta: 0,
      keywords: ['pierce']
    };
    commitDoc({ ...doc, stamps: [...doc.stamps, nextStamp] });
  };

  const updateStamp = (idx: number, patch: Partial<EgoComposerStampSpec>) => {
    const next = doc.stamps.map((st, i) => (i === idx ? { ...st, ...patch } : st));
    commitDoc({ ...doc, stamps: next });
  };

  const toggleStampKeyword = (idx: number, kw: string) => {
    const st = doc.stamps[idx];
    const exists = st.keywords.includes(kw);
    const nextKw = exists ? st.keywords.filter((x) => x !== kw) : [...st.keywords, kw];
    updateStamp(idx, { keywords: nextKw });
  };

  const activeCodeText =
    codeTab === 'ers'
      ? compiled.ersSource
      : codeTab === 'erc'
        ? compiled.ercSource
        : codeTab === 'edo_lua'
          ? compiled.edoLuaSource
          : codeTab === 'ygo_lua'
            ? compiled.ygoLuaSource
            : compiled.composerJson;

  const activeCodeTitle =
    codeTab === 'ers'
      ? `ego/cards/c${card.id}.ers (独立 EraScript 空间)`
      : codeTab === 'erc'
        ? `ego/${doc.entityKind === 'skill' ? 'skills' : doc.entityKind === 'relic' ? 'relics' : 'data'}/${doc.key.replace(/[^a-zA-Z0-9_-]/g, '_')}.erc`
        : codeTab === 'edo_lua'
          ? `script/c${card.id}.lua (EDOPro 兼容导出)`
          : codeTab === 'ygo_lua'
            ? `script/c${card.id}.lua (YGOPro 兼容导出)`
            : `ego/blueprints/c${card.id}.composer.json`;

  const inputCls = `min-w-0 max-w-full input-modern ${accent === 'emerald' ? '' : 'input-modern-indigo'}`;

  return (
    <div className="space-y-4 text-xs">
      {/* 1. 顶部实体形态切换（卡牌 / 技能 / 肉鸽圣遗物）+ 实时同步开关 */}
      <Surface variant="secondary" className="rounded-xl p-3.5 space-y-3 border border-border">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2">
            <Blocks className="w-4 h-4 text-amber-400" />
            <span className="font-bold text-foreground">EgoOcg 效果组合</span>
            <Chip size="sm" variant="soft" color="accent" className="h-5 px-2 text-[10px]">
              多端编译
            </Chip>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => setAutoSync((v) => !v)}
              className={`px-2.5 py-1 rounded-lg border text-[11px] font-medium cursor-pointer transition ${
                autoSync
                  ? 'bg-emerald-500/20 border-emerald-400/60 text-emerald-200'
                  : 'bg-background border-border text-muted'
              }`}
            >
              {autoSync ? '✓ 实时同步卡面与脚本' : '手动同步模式'}
            </button>
            {!autoSync && (
              <Button
                size="sm"
                variant="primary"
                className="h-7 px-2.5 text-[11px]"
                onPress={() => applyCompiledToCardAndLua(card, doc, '已将积木组合同步至卡面文本与 Lua 沙盒')}
              >
                <Wand2 className="w-3 h-3" /> 立即同步
              </Button>
            )}
          </div>
        </div>

        {/* 三大机制形态按钮组 */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-2">
          {(
            [
              {
                k: 'card' as const,
                title: '标准卡牌 + 肉鸽刻印',
                sub: '怪兽 / 魔法 / 陷阱 / 实例刻印',
                icon: <Layers className="w-3.5 h-3.5 text-amber-300" />,
                activeCls: 'border-amber-400/70 bg-amber-500/15 text-foreground'
              },
              {
                k: 'skill' as const,
                title: '专属技能 (Skill)',
                sub: '规则四速不入连锁 / 开局钩子',
                icon: <Zap className="w-3.5 h-3.5 text-cyan-300" />,
                activeCls: 'border-cyan-400/70 bg-cyan-500/15 text-foreground'
              },
              {
                k: 'relic' as const,
                title: '肉鸽圣遗物 (Relic)',
                sub: '场外全局事件监听 / 累计触发',
                icon: <Flame className="w-3.5 h-3.5 text-orange-300" />,
                activeCls: 'border-orange-400/70 bg-orange-500/15 text-foreground'
              }
            ]
          ).map((item) => {
            const active = doc.entityKind === item.k;
            return (
              <button
                key={item.k}
                type="button"
                onClick={() => switchEntityKind(item.k)}
                className={`p-2.5 rounded-xl border text-left transition cursor-pointer ${
                  active ? `${item.activeCls} shadow-xs` : 'bg-background/70 border-border text-muted hover:text-foreground'
                }`}
              >
                <div className="flex items-center gap-1.5 font-bold text-xs">
                  {item.icon}
                  <span className="truncate">{item.title}</span>
                </div>
                <div className="text-[10px] opacity-75 mt-0.5 truncate">{item.sub}</div>
              </button>
            );
          })}
        </div>

        {/* 命名空间键 & 技能/圣遗物专属头信息 */}
        <div className="grid grid-cols-1 sm:grid-cols-12 gap-2 pt-1">
          <div className="sm:col-span-5">
            <label className="block text-[10px] text-muted mb-1">Ego 唯一标识</label>
            <input
              value={doc.key}
              onChange={(e) => commitDoc({ ...doc, key: e.target.value })}
              placeholder="如 ego:starlight_dragon"
              className={`w-full px-2.5 py-1.5 font-mono text-xs ${inputCls}`}
            />
          </div>

          {doc.entityKind === 'skill' && (
            <>
              <div className="sm:col-span-4">
                <label className="block text-[10px] text-cyan-300 mb-1">技能响应速度</label>
                <select
                  value={doc.skillSpeed}
                  onChange={(e) => commitDoc({ ...doc, skillSpeed: e.target.value as 'rule' | 'chain' })}
                  className={`w-full px-2.5 py-1.5 text-xs ${inputCls}`}
                >
                  <option value="rule">⚡ 规则四速（不入连锁·不可被康）</option>
                  <option value="chain">🔗 标准入连锁（允许对方连锁）</option>
                </select>
              </div>
              <div className="sm:col-span-3">
                <label className="block text-[10px] text-cyan-300 mb-1">归属角色名</label>
                <input
                  value={doc.character}
                  onChange={(e) => commitDoc({ ...doc, character: e.target.value })}
                  placeholder="如 海马濑人"
                  className={`w-full px-2.5 py-1.5 text-xs ${inputCls}`}
                />
              </div>
            </>
          )}

          {doc.entityKind === 'relic' && (
            <div className="sm:col-span-7">
              <label className="block text-[10px] text-amber-300 mb-1">肉鸽圣遗物稀有度</label>
              <select
                value={doc.relicRarity}
                onChange={(e) =>
                  commitDoc({ ...doc, relicRarity: e.target.value as EgoComposerDocumentState['relicRarity'] })
                }
                className={`w-full px-2.5 py-1.5 text-xs ${inputCls}`}
              >
                <option value="common">COMMON · 普通遗物</option>
                <option value="rare">RARE · 稀有遗物</option>
                <option value="epic">EPIC · 史诗遗物</option>
                <option value="legendary">LEGENDARY · 传说圣遗物</option>
              </select>
            </div>
          )}

          {doc.entityKind === 'card' && (
            <div className="sm:col-span-7 flex items-end">
              <div className="w-full px-2.5 py-1.5 rounded-lg bg-background/60 border border-border text-[11px] text-muted flex items-center justify-between">
                <span>
                  隔离路径: <code className="text-amber-300 font-mono">ego/cards/c{card.id}.ers</code>
                </span>
                <span className="text-emerald-400 font-mono">零 script/*.lua 污染</span>
              </div>
            </div>
          )}
        </div>

        {/* 一键模板画廊 */}
        <div className="flex flex-wrap items-center gap-1.5 pt-1 border-t border-separator">
          <span className="text-[10px] text-muted shrink-0">示例：</span>
          {COMPOSER_TEMPLATES.map((tpl) => (
            <button
              key={tpl.id}
              type="button"
              onClick={() => applyPresetTemplate(tpl.id)}
              className="px-2 py-1 rounded-lg bg-background hover:bg-surface-tertiary border border-border text-[11px] text-foreground cursor-pointer transition flex items-center gap-1"
            >
              <Sparkles className="w-3 h-3 text-amber-400" />
              <span>{tpl.title}</span>
            </button>
          ))}
        </div>
      </Surface>

      {/* 2. 效果积木流水线画布（When -> If -> Cost -> Do） */}
      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <span className="font-bold text-foreground">
            效果列表 ({doc.slots.length} 个效果槽)
          </span>
          <Button size="sm" variant="secondary" className="h-7 px-2.5 text-xs" onPress={addSlot}>
            <Plus className="w-3.5 h-3.5" /> 新增效果槽 (② / ③)
          </Button>
        </div>

        {doc.slots.map((slot, sIdx) => {
          const allowedTriggers = TRIGGER_CATALOG.filter((t) => t.forKinds.includes(doc.entityKind));
          return (
            <Surface
              key={slot.id}
              variant="secondary"
              className="rounded-xl p-3.5 space-y-3 border border-border"
            >
              {/* 槽位顶栏：序号 + 触发时机 + HOPT/决斗1次/累计次数 */}
              <div className="flex flex-wrap items-center justify-between gap-2 pb-2 border-b border-separator">
                <div className="flex items-center gap-2 basis-full sm:flex-1 min-w-0 sm:min-w-[220px]">
                  <span className="w-6 h-6 rounded-full bg-amber-500/20 border border-amber-400/50 text-amber-200 font-black flex items-center justify-center shrink-0">
                    {sIdx + 1}
                  </span>
                  <select
                    value={slot.trigger}
                    onChange={(e) => updateSlot(sIdx, { trigger: e.target.value })}
                    className={`flex-1 px-2.5 py-1.5 font-semibold text-xs ${inputCls}`}
                  >
                    {allowedTriggers.map((tr) => (
                      <option key={tr.value} value={tr.value}>
                        触发 · {tr.label}
                      </option>
                    ))}
                  </select>
                </div>

                <div className="flex items-center gap-1.5">
                  {doc.entityKind === 'relic' && (
                    <div className="flex items-center gap-1 bg-background px-2 py-1 rounded-lg border border-border">
                      <span className="text-[10px] text-muted">每累计</span>
                      <input
                        type="number"
                        min={1}
                        max={20}
                        value={slot.everyNTriggers}
                        onChange={(e) => updateSlot(sIdx, { everyNTriggers: Math.max(1, Number(e.target.value) || 1) })}
                        className="w-10 text-center font-mono font-bold bg-transparent text-amber-300"
                      />
                      <span className="text-[10px] text-muted">次</span>
                    </div>
                  )}

                  <button
                    type="button"
                    onClick={() => updateSlot(sIdx, { hardOncePerTurn: !slot.hardOncePerTurn })}
                    className={`px-2 py-1 rounded-lg border text-[10px] font-semibold cursor-pointer ${
                      slot.hardOncePerTurn
                        ? 'bg-indigo-500/25 border-indigo-400/60 text-indigo-200'
                        : 'bg-background border-border text-muted'
                    }`}
                  >
                    卡名1回合1次
                  </button>

                  <button
                    type="button"
                    onClick={() => updateSlot(sIdx, { oncePerDuel: !slot.oncePerDuel })}
                    className={`px-2 py-1 rounded-lg border text-[10px] font-semibold cursor-pointer ${
                      slot.oncePerDuel
                        ? 'bg-rose-500/25 border-rose-400/60 text-danger'
                        : 'bg-background border-border text-muted'
                    }`}
                  >
                    决斗中1次
                  </button>

                  {doc.slots.length > 1 && (
                    <button
                      type="button"
                      onClick={() => removeSlot(sIdx)}
                      className="p-1.5 rounded-lg bg-background hover:bg-rose-500/20 border border-border text-rose-400 cursor-pointer"
                      title="移除此效果槽"
                    >
                      <Trash2 className="w-3.5 h-3.5" />
                    </button>
                  )}
                </div>
              </div>

              {/* 条件门控组 (If) */}
              <div className="space-y-1.5">
                <div className="flex items-center justify-between">
                  <span className="text-[11px] font-semibold text-sky-300">① 发动条件门控 (If · 可选多条 AND)</span>
                  <button
                    type="button"
                    onClick={() => addCondition(sIdx)}
                    className="px-2 py-0.5 rounded-md bg-sky-500/15 hover:bg-sky-500/25 border border-sky-400/40 text-[10px] text-accent cursor-pointer"
                  >
                    + 添加条件积木
                  </button>
                </div>

                {slot.conditions.map((cond, cIdx) => (
                  <div
                    key={cond.id}
                    className="flex flex-wrap items-center gap-1.5 p-2 rounded-lg bg-sky-950/25 border border-sky-500/30"
                  >
                    <select
                      value={cond.kind}
                      onChange={(e) => {
                        const kind = e.target.value as EgoComposerConditionSpec['kind'];
                        const meta = CONDITION_CATALOG.find((x) => x.kind === kind);
                        const next = slot.conditions.map((item, i) =>
                          i === cIdx ? { ...item, kind, amount: meta ? meta.defaultAmount : item.amount } : item
                        );
                        updateSlot(sIdx, { conditions: next });
                      }}
                      className={`px-2 py-1 text-xs ${inputCls}`}
                    >
                      {CONDITION_CATALOG.map((opt) => (
                        <option key={opt.kind} value={opt.kind}>
                          {opt.label}
                        </option>
                      ))}
                    </select>

                    {cond.kind === 'has_card' && (
                      <>
                        <select
                          value={cond.player}
                          onChange={(e) => {
                            const next = slot.conditions.map((item, i) =>
                              i === cIdx ? { ...item, player: e.target.value as EgoTargetPlayerMode } : item
                            );
                            updateSlot(sIdx, { conditions: next });
                          }}
                          className={`px-2 py-1 text-xs ${inputCls}`}
                        >
                          <option value="self">自己</option>
                          <option value="opponent">对方</option>
                        </select>
                        <select
                          value={cond.zone || 'grave'}
                          onChange={(e) => {
                            const next = slot.conditions.map((item, i) =>
                              i === cIdx ? { ...item, zone: e.target.value } : item
                            );
                            updateSlot(sIdx, { conditions: next });
                          }}
                          className={`px-2 py-1 text-xs ${inputCls}`}
                        >
                          <option value="mzone">怪兽区</option>
                          <option value="szone">魔陷区</option>
                          <option value="grave">墓地</option>
                          <option value="hand">手卡</option>
                          <option value="removed">除外区</option>
                        </select>
                      </>
                    )}

                    {cond.kind !== 'empty_field' && cond.kind !== 'opp_chaining' && (
                      <input
                        type="number"
                        value={cond.amount}
                        onChange={(e) => {
                          const next = slot.conditions.map((item, i) =>
                            i === cIdx ? { ...item, amount: Number(e.target.value) || 0 } : item
                          );
                          updateSlot(sIdx, { conditions: next });
                        }}
                        className={`w-20 px-2 py-1 font-mono font-bold text-xs ${inputCls}`}
                      />
                    )}

                    <button
                      type="button"
                      onClick={() =>
                        updateSlot(sIdx, { conditions: slot.conditions.filter((_, i) => i !== cIdx) })
                      }
                      className="ml-auto px-1.5 py-0.5 rounded text-rose-300 hover:bg-rose-500/20 cursor-pointer"
                    >
                      ×
                    </button>
                  </div>
                ))}
              </div>

              {/* 发动代价组 (Cost) */}
              {doc.entityKind !== 'relic' && slot.trigger !== 'skill_opening' && (
                <div className="space-y-1.5">
                  <div className="flex items-center justify-between">
                    <span className="text-[11px] font-semibold text-amber-300">② 发动代价 (Cost · 先支付再入连锁)</span>
                    <button
                      type="button"
                      onClick={() => addCost(sIdx)}
                      className="px-2 py-0.5 rounded-md bg-amber-500/15 hover:bg-amber-500/25 border border-amber-400/40 text-[10px] text-amber-200 cursor-pointer"
                    >
                      + 添加代价积木
                    </button>
                  </div>

                  {slot.costs.map((cost, cIdx) => (
                    <div
                      key={cost.id}
                      className="flex flex-wrap items-center gap-1.5 p-2 rounded-lg bg-amber-950/25 border border-amber-500/30"
                    >
                      <select
                        value={cost.kind}
                        onChange={(e) => {
                          const kind = e.target.value as EgoComposerActionSpec['kind'];
                          const meta = COST_CATALOG.find((x) => x.kind === kind);
                          const next = slot.costs.map((item, i) =>
                            i === cIdx ? { ...item, kind, amount: meta ? meta.defaultAmount : item.amount } : item
                          );
                          updateSlot(sIdx, { costs: next });
                        }}
                        className={`px-2 py-1 text-xs ${inputCls}`}
                      >
                        {COST_CATALOG.map((opt) => (
                          <option key={opt.kind} value={opt.kind}>
                            {opt.label}
                          </option>
                        ))}
                      </select>

                      {cost.kind !== 'send_self_grave' && (
                        <input
                          type="number"
                          value={cost.amount}
                          onChange={(e) => {
                            const next = slot.costs.map((item, i) =>
                              i === cIdx ? { ...item, amount: Number(e.target.value) || 0 } : item
                            );
                            updateSlot(sIdx, { costs: next });
                          }}
                          className={`w-24 px-2 py-1 font-mono font-bold text-xs ${inputCls}`}
                        />
                      )}

                      <button
                        type="button"
                        onClick={() => updateSlot(sIdx, { costs: slot.costs.filter((_, i) => i !== cIdx) })}
                        className="ml-auto px-1.5 py-0.5 rounded text-rose-300 hover:bg-rose-500/20 cursor-pointer"
                      >
                        ×
                      </button>
                    </div>
                  ))}
                </div>
              )}

              {/* 结算动作链 (Do -> 那之后) */}
              <div className="space-y-1.5">
                <div className="flex items-center justify-between">
                  <span className="text-[11px] font-semibold text-emerald-300">
                    ③ 结算动作流水线 (Do · 按顺序自动串联「那之后」)
                  </span>
                  <button
                    type="button"
                    onClick={() => addAction(sIdx)}
                    className="px-2 py-0.5 rounded-md bg-emerald-500/15 hover:bg-emerald-500/25 border border-emerald-400/40 text-[10px] text-emerald-200 cursor-pointer"
                  >
                    + 添加效果动作积木
                  </button>
                </div>

                {slot.actions.map((act, aIdx) => (
                  <div
                    key={act.id}
                    className="flex flex-wrap items-center gap-1.5 p-2 rounded-lg bg-emerald-500/5 border border-emerald-500/30"
                  >
                    <span className="text-[10px] font-mono text-emerald-300 px-1">#{aIdx + 1}</span>
                    <select
                      value={act.kind}
                      onChange={(e) => {
                        const kind = e.target.value as EgoComposerActionSpec['kind'];
                        const meta = ACTION_CATALOG.find((x) => x.kind === kind);
                        const next = slot.actions.map((item, i) =>
                          i === aIdx
                            ? {
                                ...item,
                                kind,
                                amount: meta ? meta.defaultAmount : item.amount,
                                player: kind === 'damage' ? 'opponent' : item.player
                              }
                            : item
                        );
                        updateSlot(sIdx, { actions: next });
                      }}
                      className={`px-2 py-1 text-xs font-medium ${inputCls}`}
                    >
                      {ACTION_CATALOG.map((opt) => (
                        <option key={opt.kind} value={opt.kind}>
                          {opt.badge ? `★[${opt.badge}] ` : ''}
                          {opt.label}
                        </option>
                      ))}
                    </select>

                    {(act.kind === 'draw' || act.kind === 'damage' || act.kind === 'recover') && (
                      <select
                        value={act.player}
                        onChange={(e) => {
                          const next = slot.actions.map((item, i) =>
                            i === aIdx ? { ...item, player: e.target.value as EgoTargetPlayerMode } : item
                          );
                          updateSlot(sIdx, { actions: next });
                        }}
                        className={`px-2 py-1 text-xs ${inputCls}`}
                      >
                        <option value="self">自己</option>
                        <option value="opponent">对方</option>
                        <option value="both">双方</option>
                      </select>
                    )}

                    {(act.kind === 'spsummon_zone' || act.kind === 'conjure_card' || act.kind === 'apply_stamp') && (
                      <select
                        value={act.zone || 'hand'}
                        onChange={(e) => {
                          const next = slot.actions.map((item, i) =>
                            i === aIdx ? { ...item, zone: e.target.value } : item
                          );
                          updateSlot(sIdx, { actions: next });
                        }}
                        className={`px-2 py-1 text-xs ${inputCls}`}
                      >
                        <option value="hand">手卡</option>
                        <option value="grave">墓地</option>
                        <option value="mzone">怪兽区</option>
                        <option value="deck">卡组</option>
                        <option value="extra">额外卡组</option>
                      </select>
                    )}

                    {act.kind === 'grant_keyword' && (
                      <select
                        value={act.keyword || 'pierce'}
                        onChange={(e) => {
                          const next = slot.actions.map((item, i) =>
                            i === aIdx ? { ...item, keyword: e.target.value } : item
                          );
                          updateSlot(sIdx, { actions: next });
                        }}
                        className={`px-2 py-1 text-xs ${inputCls}`}
                      >
                        {KEYWORD_OPTIONS.map((kw) => (
                          <option key={kw.value} value={kw.value}>
                            {kw.label}
                          </option>
                        ))}
                      </select>
                    )}

                    {act.kind === 'conjure_card' && (
                      <>
                        <input
                          type="number"
                          value={act.cardCode || 89631139}
                          onChange={(e) => {
                            const next = slot.actions.map((item, i) =>
                              i === aIdx ? { ...item, cardCode: Number(e.target.value) || 0 } : item
                            );
                            updateSlot(sIdx, { actions: next });
                          }}
                          placeholder="卡密"
                          className={`w-24 px-2 py-1 font-mono text-xs ${inputCls}`}
                        />
                        <input
                          value={act.cardName || ''}
                          onChange={(e) => {
                            const next = slot.actions.map((item, i) =>
                              i === aIdx ? { ...item, cardName: e.target.value } : item
                            );
                            updateSlot(sIdx, { actions: next });
                          }}
                          placeholder="印制卡名"
                          className={`w-24 px-2 py-1 text-xs ${inputCls}`}
                        />
                      </>
                    )}

                    {act.kind !== 'negate_chain' && act.kind !== 'grant_keyword' && act.kind !== 'conjure_card' && (
                      <input
                        type="number"
                        value={act.amount}
                        onChange={(e) => {
                          const next = slot.actions.map((item, i) =>
                            i === aIdx ? { ...item, amount: Number(e.target.value) || 0 } : item
                          );
                          updateSlot(sIdx, { actions: next });
                        }}
                        className={`w-20 px-2 py-1 font-mono font-bold text-xs ${inputCls}`}
                      />
                    )}

                    {(act.kind === 'negate_chain' || act.kind === 'boost_atk' || act.kind === 'boost_def') && (
                      <label className="flex items-center gap-1 text-[10px] text-foreground cursor-pointer">
                        <input
                          type="checkbox"
                          checked={Boolean(act.flag)}
                          onChange={(e) => {
                            const next = slot.actions.map((item, i) =>
                              i === aIdx ? { ...item, flag: e.target.checked } : item
                            );
                            updateSlot(sIdx, { actions: next });
                          }}
                        />
                        <span>{act.kind === 'negate_chain' ? '并破坏' : '永续常驻'}</span>
                      </label>
                    )}

                    <button
                      type="button"
                      onClick={() => updateSlot(sIdx, { actions: slot.actions.filter((_, i) => i !== aIdx) })}
                      className="ml-auto px-1.5 py-0.5 rounded text-rose-300 hover:bg-rose-500/20 cursor-pointer"
                    >
                      ×
                    </button>
                  </div>
                ))}
              </div>
            </Surface>
          );
        })}
      </div>

      {/* 3. 单卡肉鸽改造印记槽（仅标准卡牌模式显示，演示实例级隔离强化） */}
      {doc.entityKind === 'card' && (
        <Surface variant="secondary" className="rounded-xl p-3.5 space-y-2.5 border border-border">
          <div className="flex items-center justify-between">
            <div>
              <span className="font-bold text-amber-300 flex items-center gap-1.5">
                <Flame className="w-3.5 h-3.5" /> 肉鸽单卡改造印记 (Instance Stamps)
              </span>
              <p className="text-[10px] text-muted">
                加盖在单张实体卡上的永久强化词条，实时渲染在左侧卡图徽章上，决斗内绝不污染其它同名卡副本
              </p>
            </div>
            <Button size="sm" variant="secondary" className="h-7 px-2.5 text-xs" onPress={addStamp}>
              <Plus className="w-3.5 h-3.5" /> 加盖肉鸽印记
            </Button>
          </div>

          {doc.stamps.map((st, idx) => (
            <div
              key={st.id}
              className="p-2.5 rounded-xl bg-amber-950/20 border border-amber-400/35 space-y-2"
            >
              <div className="grid grid-cols-2 sm:grid-cols-12 gap-2 items-center">
                <div className="sm:col-span-3">
                  <label className="block text-[10px] text-muted">印记名称</label>
                  <input
                    value={st.name}
                    onChange={(e) => updateStamp(idx, { name: e.target.value, badge: `🔥 ${e.target.value}` })}
                    className={`w-full px-2 py-1 text-xs font-semibold ${inputCls}`}
                  />
                </div>
                <div className="sm:col-span-3">
                  <label className="block text-[10px] text-muted">ATK 增幅</label>
                  <input
                    type="number"
                    step={100}
                    value={st.attackDelta}
                    onChange={(e) => updateStamp(idx, { attackDelta: Number(e.target.value) || 0 })}
                    className={`w-full px-2 py-1 font-mono text-xs ${inputCls}`}
                  />
                </div>
                <div className="sm:col-span-3">
                  <label className="block text-[10px] text-muted">DEF 增幅</label>
                  <input
                    type="number"
                    step={100}
                    value={st.defenseDelta}
                    onChange={(e) => updateStamp(idx, { defenseDelta: Number(e.target.value) || 0 })}
                    className={`w-full px-2 py-1 font-mono text-xs ${inputCls}`}
                  />
                </div>
                <div className="sm:col-span-2">
                  <label className="block text-[10px] text-muted">星级变化</label>
                  <input
                    type="number"
                    min={-6}
                    max={6}
                    value={st.levelDelta}
                    onChange={(e) => updateStamp(idx, { levelDelta: Number(e.target.value) || 0 })}
                    className={`w-full px-2 py-1 font-mono text-xs ${inputCls}`}
                  />
                </div>
                <div className="sm:col-span-1 flex justify-end pt-3">
                  <button
                    type="button"
                    onClick={() => commitDoc({ ...doc, stamps: doc.stamps.filter((_, i) => i !== idx) })}
                    className="p-1 rounded text-rose-400 hover:bg-rose-500/20 cursor-pointer"
                  >
                    <Trash2 className="w-3.5 h-3.5" />
                  </button>
                </div>
              </div>

              <div className="flex flex-wrap items-center gap-1.5">
                <span className="text-[10px] text-muted">附加常驻词条：</span>
                {KEYWORD_OPTIONS.map((kw) => {
                  const on = st.keywords.includes(kw.value);
                  return (
                    <button
                      key={kw.value}
                      type="button"
                      onClick={() => toggleStampKeyword(idx, kw.value)}
                      className={`px-2 py-0.5 rounded-md border text-[10px] cursor-pointer transition ${
                        on
                          ? 'bg-amber-500/25 border-amber-300 text-foreground font-semibold'
                          : 'bg-background border-border text-muted'
                      }`}
                    >
                      {kw.label}
                    </button>
                  );
                })}
              </div>
            </div>
          ))}
        </Surface>
      )}

      {/* 4. 多目标同源产物实时预览（ego/.ers · ego/.erc · EDOPro Lua · YGOPro Lua · JSON） */}
      <Surface variant="secondary" className="rounded-xl p-3.5 space-y-2.5 border border-border">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <Tabs
            selectedKey={codeTab}
            onSelectionChange={(k) => setCodeTab(String(k) as CodeViewTab)}
            className="min-w-0 max-w-full"
          >
            <Tabs.ListContainer className="overflow-x-auto">
              <Tabs.List aria-label="多端同源编译产物切换">
                <Tabs.Tab id="ers" className="text-[11px] px-2.5">
                  EraScript
                  <Tabs.Indicator />
                </Tabs.Tab>
                <Tabs.Tab id="erc" className="text-[11px] px-2.5">
                  ERC 配置
                  <Tabs.Indicator />
                </Tabs.Tab>
                <Tabs.Tab id="edo_lua" className="text-[11px] px-2.5">
                  EDOPro Lua
                  <Tabs.Indicator />
                </Tabs.Tab>
                <Tabs.Tab id="ygo_lua" className="text-[11px] px-2.5">
                  YGOPro Lua
                  <Tabs.Indicator />
                </Tabs.Tab>
                <Tabs.Tab id="json" className="text-[11px] px-2.5">
                  蓝图 JSON
                  <Tabs.Indicator />
                </Tabs.Tab>
              </Tabs.List>
            </Tabs.ListContainer>
          </Tabs>

          <Button
            size="sm"
            variant="secondary"
            className="h-7 px-2.5 text-[11px]"
            onPress={() => {
              navigator.clipboard?.writeText(activeCodeText);
              setCopiedCode(true);
              setTimeout(() => setCopiedCode(false), 1200);
            }}
          >
            {copiedCode ? <Check className="w-3 h-3 text-emerald-400" /> : <Copy className="w-3 h-3" />}
            <span>{copiedCode ? '已复制' : '复制当前源码'}</span>
          </Button>
        </div>

        {(doc.entityKind === 'skill' || doc.entityKind === 'relic' || doc.stamps.length > 0) &&
          (codeTab === 'edo_lua' || codeTab === 'ygo_lua') && (
            <div className="px-2.5 py-1.5 rounded-lg bg-amber-500/10 border border-amber-400/30 text-[11px] text-amber-200 flex items-center gap-1.5">
              <ShieldAlert className="w-3.5 h-3.5 shrink-0" />
              <span>
                提示：EgoOcg 原生支持规则四速技能、印卡与单卡实例肉鸽刻印；导出到传统 EDOPro/YGOPro Lua 时会自动生成最接近的兼容降级注释与 Token 代码。
              </span>
            </div>
          )}

        <CodeMirrorEditor
          value={activeCodeText}
          onChange={() => {}}
          readOnly={true}
          language={codeTab === 'edo_lua' || codeTab === 'ygo_lua' ? 'lua' : 'conf'}
          accent={accent}
          title={activeCodeTitle}
          minHeight="190px"
          maxHeight="280px"
          compact
        />
      </Surface>
    </div>
  );
}
