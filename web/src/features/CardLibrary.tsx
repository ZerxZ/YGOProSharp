import { Card, Button } from '@heroui/react'
import { Library } from 'lucide-react'
import type { Catalog } from '../hooks/useCards'
import { Feedback, Pager, SearchBox } from '../ui'

export function CardLibrary({ catalog }: { catalog: Catalog }) {
  const { items, loading, error, refresh, card, previous, next } = catalog
  return (
    <Card className="library">
      <Card.Header><Card.Title><Library />卡片库</Card.Title></Card.Header>
      <SearchBox label="卡名、卡号或效果" value={catalog.query} onChange={catalog.search} />
      <Card.Content className="library-items">
        {error && <Feedback error={error} retry={refresh} />}
        {!error && !items.length && <p role="status" className="p-3 text-sm text-muted">
          {loading ? '正在检索…' : '未找到符合条件的卡片'}
        </p>}
        {items.map(item => (
          <Button key={item.code} variant="ghost" className="library-item"
            aria-pressed={card?.code === item.code} onPress={() => catalog.select(item)}>
            <span className={`mini-art art-${(item.code - 1) % 6}`} aria-hidden="true" />
            <span className="min-w-0 text-left">
              <strong className="block truncate">{item.name}</strong>
              <span className="serial">{item.code}</span>
            </span>
          </Button>
        ))}
      </Card.Content>
      {(previous || next) && <Card.Footer className="justify-center">
        <Pager previous={previous} next={next}>第 {catalog.pageNumber} 页</Pager>
      </Card.Footer>}
    </Card>
  )
}
