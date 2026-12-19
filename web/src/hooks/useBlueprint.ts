import { useCallback, useMemo, useState } from 'react'
import type { Api, Block, Blueprint, Dictionary, Entry, Slot } from '../api/contracts'
import { useResource } from './useResource'

function initialBlock(entry: Entry): Block {
  return { id: entry.id, args: entry.amount ? { amount: entry.amount.initial } : {} }
}

export function useBlueprint(api: Api, dictionary: Dictionary, cardCode: number) {
  const choices = (slot: Slot) => dictionary.items.filter(entry => entry.slot === slot)
  const [blocks, setBlocks] = useState<Block[]>(() =>
    (['Condition', 'Cost', 'Target', 'Component'] as const).map(slot => initialBlock(choices(slot)[0]!)))
  const entries = blocks.map(block => dictionary.items.find(e => e.id === block.id)!)
  const managed = entries.some(e => e.scope === 'ego')
  const hasHook = entries.some(e => e.slot === 'Hook')
  const actions = entries.filter(e => e.slot === 'Component').length
  const blueprint = useMemo<Blueprint>(() => ({
    cardCode, blocks, dictionaryVersion: dictionary.version,
  }), [cardCode, blocks, dictionary.version])
  const load = useCallback(() => api.preview(blueprint), [api, blueprint])
  const preview = useResource(load, 180)

  return {
    setBlocks, entries, choices, blocks, managed, blueprint, hasHook, actions, preview,
    add(slot: 'Component' | 'Hook') {
      const entry = choices(slot)[0]
      if (!entry || (slot === 'Hook' ? hasHook : actions >= 4)) return
      const next = [...blocks]
      next.splice(hasHook ? -1 : blocks.length, 0, initialBlock(entry))
      setBlocks(next)
    },
    replace(index: number, entry: Entry) {
      setBlocks(blocks.map((b, i) => i === index ? initialBlock(entry) : b))
    },
    adjust(index: number, amount: number) {
      setBlocks(blocks.map((b, i) => i === index ? { id: b.id, args: { amount } } : b))
    },
    remove(index: number) { setBlocks(blocks.filter((_, i) => i !== index)) },
    move(index: number, offset: number) {
      const destination = index + offset
      if (entries[destination]?.slot !== 'Component') return
      const next = [...blocks]
      next.splice(destination, 0, ...next.splice(index, 1))
      setBlocks(next)
    },
  }
}
export type Composer = ReturnType<typeof useBlueprint>
