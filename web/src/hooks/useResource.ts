import { useEffect, useState } from 'react'
import { messageOf } from '../api/client'

type Resource<T> = { data?: T; error?: string; loading: boolean }

// 由调用者以 useCallback 固定查询身份，切换输入时立即隐藏上一次结果。
export function useResource<T>(load: () => Promise<T>, delay = 0) {
  const [revision, setRevision] = useState(0)
  const [result, setResult] = useState<Resource<T> & { load: typeof load; revision: number }>()
  useEffect(() => {
    let current = true
    const timer = setTimeout(() => {
      load().then(
        data => { if (current) setResult({ load, revision, loading: false, data }) },
        error => { if (current) setResult({ load, revision, loading: false, error: messageOf(error) }) },
      )
    }, delay)
    return () => { current = false; clearTimeout(timer) }
  }, [load, revision, delay])
  const state: Resource<T> = result?.load === load && result.revision === revision ? result : { loading: true }
  return { ...state, refresh: () => setRevision(n => n + 1) }
}
