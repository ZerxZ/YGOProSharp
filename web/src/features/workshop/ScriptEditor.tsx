import { Button } from '@heroui/react'
import { useState } from 'react'
import * as v from 'valibot'
import { messageOf, request } from '../../api/client'
import { blueprintSchema, previewSchema, type Block, type Dictionary } from '../../api/contracts'
import type { Composer } from '../../hooks/useBlueprint'
import { Feedback } from '../../ui'

type Language = 'ers' | 'lua'
const response = v.object({ ...previewSchema.entries, blueprint: v.nullable(blueprintSchema) })
type Props = { editor: Composer; dictionary: Dictionary; view: Language }

export function ScriptEditor(props: Props) {
  const [undo, setUndo] = useState<Block[]>()
  const { editor, view } = props
  function apply(blocks: Block[]) {
    setUndo(editor.blocks)
    editor.setBlocks(blocks)
  }
  return <>
    {(['ers', 'lua'] as const).map(language => <div key={language} hidden={language !== view}>
      <SourceDraft {...props} view={language} apply={apply} />
    </div>)}
    {undo && <Button variant="ghost" onPress={() => {
      editor.setBlocks(undo)
      setUndo(undefined)
    }}>撤销脚本同步</Button>}
  </>
}

function SourceDraft({ editor, dictionary, view, apply }: Props & { apply(blocks: Block[]): void }) {
  const [text, setText] = useState<string>()
  const [result, setResult] = useState<{ value: v.InferOutput<typeof response>; base: Block[] }>()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const { blocks, blueprint, preview } = editor
  const original = preview.data?.[view]
  const candidate = result?.value.blueprint
  const describe = (block?: Block) => block
    ? (dictionary.items.find(entry => entry.id === block.id)?.name ?? block.id) + (block.args.amount == null ? '' : ' × ' + block.args.amount)
    : '无'
  async function parse() {
    setBusy(true)
    setResult(undefined)
    setError('')
    try {
      const value = await request('/diy/preview', response, {
        source: view, cardCode: blueprint.cardCode, dictionaryVersion: dictionary.version, text,
      })
      const next = value.blueprint
      if (next && (next.cardCode !== blueprint.cardCode || next.dictionaryVersion !== dictionary.version ||
        !next.blocks.length || next.blocks.some(b => !dictionary.items.some(entry => entry.id === b.id)))) {
        throw new Error('返回蓝图与当前卡片或词典不匹配。')
      }
      setResult({ value, base: blocks })
    } catch (reason) { setError(messageOf(reason)) }
    finally { setBusy(false) }
  }
  if (text === undefined) return <Button className="w-full" variant="secondary" isDisabled={original == null}
    onPress={() => setText(original ?? '')}>编辑并反向解析</Button>
  return <section className="grid min-w-0 gap-2 wrap-anywhere">
    <textarea aria-label={view + ' 脚本'} className="w-full min-w-0 rounded-lg bg-field p-3 font-mono text-xs"
      rows={9} spellCheck={false} readOnly={busy} value={text}
      onChange={event => { setText(event.target.value); setResult(undefined); setError('') }} />
    <p className="text-xs text-muted">仅同步确认后的积木。试玩和写入副本使用中栏蓝图。</p>
    <div className="flex flex-wrap gap-2">
      <Button isPending={busy} onPress={parse}>反向解析</Button>
      <Button variant="ghost" isDisabled={busy} onPress={() => {
        setText(undefined); setResult(undefined); setError('')
      }}>取消编辑</Button>
    </div>
    {error && <Feedback error={error} />}
    {result?.value.diagnostics.map((d, i) => <p role="alert" key={i}
      className={d.severity === 'error' ? 'text-danger' : 'text-warning'}>
      {d.block != null && '第 ' + (d.block + 1) + ' 步 · '}{d.message}
    </p>)}
    {result && !candidate && <p>无法还原，已保留原稿。</p>}
    {candidate && result && (result.base !== blocks ? <p>积木已变化，请重新解析。</p> : <>
      <strong>同步预览 · {blocks.length} → {candidate.blocks.length} 个积木</strong>
      {Array.from({ length: Math.max(blocks.length, candidate.blocks.length) }, (_, i) =>
        describe(blocks[i]) !== describe(candidate.blocks[i]) &&
          <p key={i}>第 {i + 1} 步 · {describe(blocks[i])} → {describe(candidate.blocks[i])}</p>)}
      <p>{result.value.description}</p>
      <Button isDisabled={result.value.diagnostics.some(d => d.severity === 'error')} onPress={() => {
        apply(candidate.blocks); setText(undefined); setResult(undefined)
      }}>确认同步积木</Button>
    </>)}
  </section>
}
