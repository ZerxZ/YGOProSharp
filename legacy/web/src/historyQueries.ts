import { apiFetch, ApiError } from './api.ts';

// 交由 useEffect 清理。即使响应已经返回、只剩 JSON 解析，也不能覆盖后一次筛选。
export function watchPage<T>(
  load: (signal: AbortSignal) => Promise<T>,
  accept: (page: T) => void,
  failed: (error: unknown) => void,
  debounceMs = 0
) {
  const controller = new AbortController();
  const { signal } = controller;
  const start = () => load(signal).then(
    page => { if (!signal.aborted) accept(page); },
    error => { if (!signal.aborted) failed(error); }
  );
  const timer = debounceMs ? setTimeout(start, debounceMs) : undefined;
  if (!debounceMs) void start();
  return () => {
    clearTimeout(timer);
    controller.abort();
  };
}

export const proposalPageSize = 20;
export interface ProposalPage {
  proposals: {
    id: string;
    title: string;
    status: string;
    packageId: string;
    proposerName?: string;
    createdAt: string;
    diffJson: string;
  }[];
  pendingCount: number;
  total: number;
}

export function proposalPath(pendingOnly: boolean, offset: number) {
  return `/api/v1/diy/proposals?limit=${proposalPageSize}&offset=${offset}${pendingOnly ? '&status=pending' : ''}`;
}

// 审批掉末页最后一条提案后，回到仍有记录的最后一页。
export function clampProposalOffset(offset: number, total: number) {
  return Math.min(offset, Math.floor(Math.max(total - 1, 0) / proposalPageSize) * proposalPageSize);
}

export const replayPageSize = 30;
interface ReplaySummary {
  id: number;
  replayCode: string;
  roomName: string;
  mode: number;
  turnCount: number;
  endedAt: string;
  players: { playerName: string; isWinner: boolean }[];
  hasYrp: boolean;
}
type ReplayDetail = Omit<ReplaySummary, 'id'> & { duelId: number };
export interface ReplayPage {
  replays: ReplaySummary[];
  nextBeforeId?: number;
  detail?: ReplayDetail;
}

export async function fetchReplayPage(filter: string, beforeId?: number, signal?: AbortSignal): Promise<ReplayPage> {
  const term = filter.trim();
  const code = /^r?#(\d+)$/i.exec(term);
  if (code) {
    try {
      const detail = await apiFetch<ReplayDetail>(`/api/portal/replays/${code[1]}/detail`, { signal });
      if (!detail?.duelId) throw new Error('战报详情格式错误');
      return { replays: [{ ...detail, id: detail.duelId }], detail };
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) return { replays: [] };
      throw error;
    }
  }
  const query = new URLSearchParams({ limit: String(replayPageSize) });
  if (term) query.set('player', term);
  if (beforeId !== undefined) query.set('beforeId', String(beforeId));
  const page = await apiFetch<ReplayPage>(`/api/portal/replays?${query}`, { signal });
  if (!Array.isArray(page?.replays)) throw new Error('战报列表格式错误');
  return page;
}
