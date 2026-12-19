import { useCallback, useEffect, useState } from 'react'
import type { Api, CardInfo } from '../api/contracts'
import { useResource } from './useResource'

export function useCards(api: Api, snapshot: string) {
  const [query, setQuery] = useState('')
  const [history, setHistory] = useState({ snapshot, cursors: [] as string[] })
  const cursors = history.snapshot === snapshot ? history.cursors : []
  const setCursors = (values: string[]) => setHistory({ snapshot, cursors: values })
  const [selection, setSelection] = useState<{ card: CardInfo; snapshotId: string }>()
  const cursor = cursors.at(-1)
  const load = useCallback(() => api.cards(query.trim(), cursor), [api, query, cursor, snapshot])
  const page = useResource(load, query ? 180 : 0)
  useEffect(() => { setSelection(undefined) }, [snapshot])
  const items = page.data?.items ?? []
  useEffect(() => {
    const first = page.data?.items[0]
    if (first && page.data && !selection) setSelection({ card: first, snapshotId: page.data.snapshotId })
  }, [page.data, selection])
  const next = page.data?.nextCursor
  return {
    ...page, query, items, ...selection, pageNumber: cursors.length + 1,
    select(card: CardInfo) { if (page.data) setSelection({ card, snapshotId: page.data.snapshotId }) },
    search(value: string) { setCursors([]); setQuery(value) },
    previous: cursor ? () => setCursors(cursors.slice(0, -1)) : undefined,
    next: next ? () => setCursors([...cursors, next]) : undefined,
  }
}
export type Catalog = ReturnType<typeof useCards>
