import * as v from 'valibot'
import {
  admissionSchema, cardsSchema, dictionarySchema, eventSchema, previewSchema,
  resultSchema, room, roomsSchema, statusSchema, type Api,
} from './contracts'

export async function request<T>(path: string, schema: v.GenericSchema<unknown, T>, body?: unknown, method = body === undefined ? 'GET' : 'POST') {
  const response = await fetch('/api' + path, {
    method,
    headers: body instanceof FormData || body === undefined ? {} : { 'Content-Type': 'application/json' },
    body: body instanceof FormData ? body : JSON.stringify(body),
    signal: AbortSignal.timeout(path === '/system/status' ? 2400 : 15000),
    cache: 'no-store',
  })
  const json: unknown = await response.json().catch(() => null)
  if (!response.ok) {
    const error = v.safeParse(v.object({ message: v.string() }), json)
    const detail = error.success ? error.output.message : `请求失败 (HTTP ${response.status})`
    throw new Error(response.status === 409 ? `版本或状态冲突 (409) · ${detail}` : detail)
  }
  const parsed = v.safeParse(schema, json)
  if (!parsed.success) throw new Error(`接口格式不匹配 · ${path.split('?')[0]}`)
  return parsed.output
}

export function messageOf(error: unknown) {
  if (error instanceof TypeError) return '无法连接服务，请检查网络。'
  if (error instanceof DOMException && error.name === 'TimeoutError') return '请求超时，请检查服务状态。'
  return error instanceof Error ? error.message : '请求失败，请重试。'
}

export function getStatus() {
  return request('/system/status', statusSchema)
}

const listen: Api['listen'] = ({ room, streamToken }, receive, fail) => {
  const url = new URL('/ws/rooms/' + encodeURIComponent(room.id), location.href)
  url.protocol = location.protocol === 'https:' ? 'wss:' : 'ws:'
  const socket = new WebSocket(url)
  socket.onopen = () => socket.send(JSON.stringify({ type: 'bind', streamToken }))
  socket.onclose = () => fail('实时连接中断，请重新进入房间。')
  socket.onmessage = ({ data }) => {
    try {
      receive(v.parse(eventSchema, JSON.parse(data)))
    } catch {
      socket.onclose = null
      socket.close()
      fail('事件格式不匹配，已停止接收。')
    }
  }
  return {
    close() {
      socket.onclose = socket.onmessage = socket.onopen = null
      socket.close()
    },
    send(command) {
      if (socket.readyState !== WebSocket.OPEN) return false
      socket.send(JSON.stringify(command))
      return true
    },
  }
}

export const liveApi: Api = {
  rooms: async () => (await request('/rooms', roomsSchema)).items,
  create: settings => request('/rooms', admissionSchema, settings),
  enter: (roomId, role) => request(`/rooms/${encodeURIComponent(roomId)}/join`, admissionSchema, { role }),
  bot: id => request('/rooms/' + encodeURIComponent(id) + '/bot', v.object({ room }), { name: 'EgoBot-Alpha' }),
  listen,
  cards(q, cursor) {
    const params = new URLSearchParams({ q, limit: '30' })
    if (cursor) params.set('cursor', cursor)
    return request('/cards?' + params, cardsSchema)
  },
  dictionary: () => request('/diy/components', dictionarySchema),
  preview: blueprint => request('/diy/preview', previewSchema, { source: 'blueprint', blueprint }),
  run: trial => request('/sandbox/run', resultSchema, trial),
}
