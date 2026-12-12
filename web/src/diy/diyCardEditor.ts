import { normalizeMaskHex, readMaskHex, type EditableDiyCard } from './ygoCardTaxonomy.ts';

export function readEditableCard(raw: Record<string, any>): EditableDiyCard {
  return {
    id: Number(raw.id ?? raw.Id),
    ot: Number(raw.ot ?? raw.Ot ?? 4),
    alias: Number(raw.alias ?? raw.Alias ?? 0),
    setcodeHex: readMaskHex(raw.setcodeHex ?? raw.SetcodeHex, raw.setcode ?? raw.Setcode),
    categoryHex: readMaskHex(raw.categoryHex ?? raw.CategoryHex, raw.category ?? raw.Category),
    type: Number(raw.type ?? raw.Type ?? 0x21),
    level: Number(raw.level ?? raw.Level ?? 4),
    lScale: Number(raw.lScale ?? raw.LScale ?? 0),
    rScale: Number(raw.rScale ?? raw.RScale ?? 0),
    race: Number(raw.race ?? raw.Race ?? 1),
    attribute: Number(raw.attribute ?? raw.Attribute ?? 0x20),
    attack: Number(raw.attack ?? raw.Attack ?? 0),
    defense: Number(raw.defense ?? raw.Defense ?? 0),
    linkMarker: Number(raw.linkMarker ?? raw.LinkMarker ?? 0),
    name: String(raw.name ?? raw.Name ?? ''),
    desc: String(raw.desc ?? raw.Desc ?? ''),
    strings: Array.isArray(raw.strings ?? raw.Strings) ? (raw.strings ?? raw.Strings) : []
  };
}

type Request = (path: string, init?: RequestInit) => Promise<any>;
type WriteAction = 'save' | 'delete' | 'image' | 'proposal' | 'strings' | 'package';
type Draft = {
  packageId: string;
  sourceCdb?: string;
  sourceCount?: number;
  original: EditableDiyCard | null;
  card: EditableDiyCard;
  originalScript: string;
  lua: string;
  hasImage: boolean;
};

interface StudioState {
  packageId: string;
  cards: { card: { id: number }; hasImage: boolean; hasScript: boolean; sourceCdb?: string; sourceCount?: number }[] | null;
  strings: string;
  savedStrings: string;
  revision: number;
  loadingCard: boolean;
  draft: Draft | null;
  pending: WriteAction | null;
}

const empty: StudioState = {
  packageId: '', cards: null, strings: '', savedStrings: '',
  revision: 0, loadingCard: false, draft: null, pending: null
};

export function hasUnsavedChanges(state: StudioState, includeStrings: boolean) {
  const d = state.draft;
  return (includeStrings && state.strings !== state.savedStrings) ||
    !!d && (!d.original || d.card !== d.original || d.lua !== d.originalScript);
}

export function isSaveShortcut(event: Pick<KeyboardEvent, 'ctrlKey' | 'metaKey' | 'key' | 'altKey' | 'shiftKey'>) {
  return (event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey && event.key.toLowerCase() === 's';
}

// 以不可变快照绑定界面回调。切包、选卡和新建立即使旧回调失效，无须等待 React 下一次渲染。
export class DiyStudioEditor {
  private readonly request: Request;
  private state = empty;
  private readonly listeners = new Set<() => void>();
  private listRequest = 0;

  constructor(request: Request) {
    this.request = request;
  }

  snapshot = () => this.state;
  subscribe = (listener: () => void) => {
    this.listeners.add(listener);
    return () => { this.listeners.delete(listener); };
  };

  private update(patch: Partial<StudioState>) {
    this.state = { ...this.state, ...patch };
    for (const listener of this.listeners) listener();
  }

  selectPackage(packageId: string) {
    if (this.state.pending) return;
    this.listRequest++;
    this.update({ ...empty, packageId, revision: this.state.revision + 1 });
  }

  async refreshCards() {
    const { packageId } = this.state;
    if (!packageId) return;
    const token = ++this.listRequest;
    try {
      const result = await this.request(`/api/v1/diy/packages/${encodeURIComponent(packageId)}/cards`);
      if (token !== this.listRequest) return;
      if (result.packageId !== packageId || !Array.isArray(result.cards)) throw new Error('工作包与卡表不匹配，请重新加载。');
      const savedStrings = result.stringsConf?.rawContent ?? '';
      const strings = this.state.strings === this.state.savedStrings ? savedStrings : this.state.strings;
      this.update({ cards: result.cards, strings, savedStrings });
    } catch (error) {
      if (token === this.listRequest) throw error;
    }
  }

  async selectCard(state: StudioState, cardId: number) {
    if (state !== this.state || state.pending || !state.cards?.some(c => c.card.id === cardId)) return;
    const revision = state.revision + 1;
    const { packageId } = state;
    this.update({ revision, draft: null, loadingCard: true });
    try {
      const { detail } = await this.request(`/api/v1/diy/packages/${encodeURIComponent(packageId)}/cards/${cardId}`);
      if (revision !== this.state.revision) return;
      if (detail.packageId !== packageId || detail.card?.id !== cardId) throw new Error('详情与所选工作包或卡密不匹配。');
      const card = readEditableCard(detail.card);
      const lua = detail.scriptContent ?? '';
      this.update({ loadingCard: false, draft: {
        packageId, original: card, card, originalScript: lua, lua, hasImage: !!detail.hasImage,
        sourceCdb: detail.sourceCdb, sourceCount: detail.sourceCount
      } });
    } catch (error) {
      if (revision !== this.state.revision) return;
      this.update({ loadingCard: false });
      throw error;
    }
  }

  newCard(state: StudioState, card: EditableDiyCard, lua: string) {
    if (state !== this.state || state.pending || !state.cards) return;
    this.update({ revision: state.revision + 1, loadingCard: false, draft: {
      packageId: state.packageId, original: null, card, originalScript: '', lua, hasImage: false
    } });
  }

  edit(revision: number, patch: Partial<Pick<Draft, 'card' | 'lua'>>) {
    const { draft, pending } = this.state;
    if (revision !== this.state.revision || !draft || pending) return;
    if (patch.card && draft.original && draft.original.id !== patch.card.id) return;
    const hasImage = draft.hasImage && (!patch.card || patch.card.id === draft.card.id);
    this.update({ draft: { ...draft, ...patch, hasImage } });
  }

  editStrings(revision: number, strings: string) {
    if (revision === this.state.revision && this.state.cards && !this.state.pending)
      this.update({ strings });
  }

  async replacePackage(state: StudioState, request: () => Promise<string>) {
    if (this.state !== state || state.pending) return;
    this.update({ pending: 'package' });
    try {
      const packageId = await request();
      this.listRequest++;
      this.update({ ...empty, packageId, revision: this.state.revision + 1 });
    } finally {
      if (this.state.pending) this.update({ pending: null });
    }
  }

  async write(state: StudioState, action: Exclude<WriteAction, 'package'>, options: { autoReload?: boolean; image?: File } = {}) {
    if (this.state !== state || state.pending || !state.packageId || !state.cards) return;
    const { draft, packageId } = state;
    const base = `/api/v1/diy/packages/${encodeURIComponent(packageId)}`;
    if (action !== 'strings' && (!draft || draft.packageId !== packageId || state.loadingCard)) return;
    this.update({ pending: action });
    try {
      if (action === 'strings') {
        this.listRequest++;
        const result = await this.request(base + '/strings', { method: 'PUT', body: JSON.stringify({ content: state.strings }) });
        this.update({ savedStrings: state.strings });
        return result;
      }
      if (!draft) return;
      const id = draft.card.id;
      if (!Number.isInteger(id) || id <= 0 || id > 2147483647) throw new Error('请填写有效的正整数卡密。');
      const current = state.cards.find(c => c.card.id === id);
      if (draft.original && (draft.original.id !== id || !current))
        throw new Error('原卡已不在当前卡表，请重新加载工作包。');
      if (draft.sourceCdb && current?.sourceCdb && draft.sourceCdb !== current.sourceCdb)
        throw new Error('卡片来源库已改变，请重新加载工作包。');
      if (!draft.original && current)
        throw new Error('该卡密已有记录，请从卡表打开原卡，或为新卡选择其他卡密。');
      const url = `${base}/cards/${id}`;
      if (action === 'delete') {
        if (!draft.original) return;
        const source = draft.sourceCdb ? `?sourceCdb=${encodeURIComponent(draft.sourceCdb)}` : '';
        const result = await this.request(url + source, { method: 'DELETE' });
        this.listRequest++;
        this.update({ draft: null, revision: state.revision + 1, cards: state.cards.filter(c => c.card.id !== id) });
        return result;
      }
      if (action === 'image') {
        if (!options.image) return;
        const body = new FormData();
        body.append('image', options.image);
        const result = await this.request(url + '/image', { method: 'POST', body });
        this.update({ draft: { ...draft, hasImage: true } });
        return result;
      }
      const card = { ...draft.card, setcodeHex: normalizeMaskHex(draft.card.setcodeHex), categoryHex: normalizeMaskHex(draft.card.categoryHex) };
      // null 保持磁盘脚本不变，只有清空已有脚本时才发送空串。
      const luaScript = draft.lua === draft.originalScript ? null : draft.lua;
      if (action === 'proposal') {
        return await this.request('/api/v1/diy/proposals', { method: 'POST', body: JSON.stringify({
          packageId, title: `新增/修改卡片 ${card.name} (#${id})`, payload: { cards: [{ card, luaScript, sourceCdb: draft.sourceCdb }] }
        }) });
      }
      const result = await this.request(url, { method: 'PUT', body: JSON.stringify({
        card, luaScript, sourceCdb: draft.sourceCdb, autoReload: options.autoReload
      }) });
      this.listRequest++;
      const sourceCdb = result.detail?.sourceCdb ?? draft.sourceCdb;
      const sourceCount = result.detail?.sourceCount ?? draft.sourceCount;
      const summary = { card, hasImage: draft.hasImage, hasScript: !!draft.lua.trim(), sourceCdb, sourceCount };
      const cards = current ? state.cards.map(c => c.card.id === id ? summary : c) : [...state.cards, summary];
      this.update({ cards, draft: { ...draft, card, original: card, originalScript: draft.lua, sourceCdb, sourceCount } });
      return result;
    } finally {
      this.update({ pending: null });
    }
  }
}
