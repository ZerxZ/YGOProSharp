import React, { useEffect, useLayoutEffect, useRef, useState, useCallback, useMemo, useSyncExternalStore } from 'react';
import {
  Alert,
  Button,
  Card,
  Chip,
  Input,
  Label,
  SearchField,
  Spinner,
  Surface,
  Switch,
  Tabs
} from '@heroui/react';
import {
  CheckCircle2,
  Code2,
  CopyPlus,
  Download,
  Eye,
  FileCheck2,
  FolderPlus,
  FolderUp,
  Layers,
  Palette,
  Play,
  Plus,
  RefreshCw,
  Save,
  Search,
  Sparkles,
  Trash2,
  Upload,
  Wand2,
  XCircle
} from 'lucide-react';
import { apiFetch, apiUploadWithProgress, AuthUser, hasPerm, UploadProgressInfo } from '../api';
import { clampProposalOffset, proposalPageSize, proposalPath, watchPage, type ProposalPage } from '../historyQueries';
import { DeckSixDimRadarSection } from '../portal/DeckSixDimRadarSection';
import { CodeMirrorEditor } from '../components/CodeMirrorEditor';
import {
  CARD_BITS,
  countLinkArrows,
  EditableDiyCard,
  formatStatDisplay,
  generateSmartLuaTemplate,
  resolveCardFrameTheme
} from '../diy/ygoCardTaxonomy';
import { YgoCardVisualPreview } from '../diy/YgoCardVisualPreview';
import { DiyStudioEditor, hasUnsavedChanges, isSaveShortcut } from '../diy/diyCardEditor';
import { CardBaseStatsInspector, CardTextAndStringsInspector } from '../diy/YgoCardEditorInspector';
import { EgoCompositionalBuilder } from '../diy/EgoCompositionalBuilder';
import {
  createDefaultComposerDoc,
  EgoComposerDocumentState,
  EgoVisualOverlayMeta
} from '../diy/egoCardComposer';
import {
  createInstalledPackageResolver,
  createPreviewTokenResolver,
  createProposalYpkResolver,
  formatBytes,
  YpkEntryResolver,
  YpkExplorerModal,
  YpkInspectionReport,
  YpkPackageExplorer
} from '../diy/YpkPackageExplorer';

type StudioWorkspace = 'workbench' | 'proposals' | 'pool_catalog';
type InspectorTab = 'composer' | 'stats' | 'text' | 'script';
type ExplorerFilter = 'all' | 'monster' | 'spell' | 'trap' | 'no_script' | 'no_image';
type MobileIdePane = 'explorer' | 'preview' | 'editor';

function createInitialDraft(id = 99000001): EditableDiyCard {
  return {
    id,
    ot: 4,
    alias: 0,
    setcodeHex: '0xa100',
    categoryHex: '0x0',
    type: CARD_BITS.MONSTER | CARD_BITS.SYNCHRO | CARD_BITS.EFFECT,
    level: 8,
    lScale: 0,
    rScale: 0,
    race: 0x2000,
    attribute: 0x10,
    attack: 3000,
    defense: 2500,
    linkMarker: 0,
    name: '星辉圣珖龙',
    desc: '调整＋调整以外的怪兽1只以上\n这个卡名的①②的效果1回合各能使用1次。\n①：这张卡同调召唤的场合才能发动。自己从卡组抽1张。\n②：对方把魔法·陷阱·怪兽的效果发动时才能发动。那个发动无效并破坏。',
    strings: ['抽1张卡', '发动无效并破坏']
  };
}

function parseProposalDiff(diffJson: string): any | null {
  try {
    return JSON.parse(diffJson);
  } catch {
    return null;
  }
}

export function StudioView({ user, notify }: { user: AuthUser; notify: (t: string, k?: 'ok' | 'err') => void }) {
  const [workspace, setWorkspace] = useState<StudioWorkspace>('workbench');
  const [inspectorTab, setInspectorTab] = useState<InspectorTab>('composer');
  const [composerDoc, setComposerDoc] = useState<EgoComposerDocumentState>(() => createDefaultComposerDoc());
  const [egoOverlay, setEgoOverlay] = useState<EgoVisualOverlayMeta | null>(null);
  const [mobilePane, setMobilePane] = useState<MobileIdePane>('editor');

  const [packages, setPackages] = useState<any[]>([]);
  const [trash, setTrash] = useState<string[]>([]);
  const [conflicts, setConflicts] = useState<any>(null);
  const [editor] = useState(() => new DiyStudioEditor(apiFetch));
  const studio = useSyncExternalStore(editor.subscribe, editor.snapshot);
  const { packageId: selectedPkgId, draft, pending, revision, strings: stringsConfText } = studio;
  const pkgCards = studio.cards ?? [];
  const editingCard = draft?.card;
  const luaScript = draft?.lua ?? '';
  const savingCard = pending === 'save';
  const setEditingCard = (card: EditableDiyCard) => editor.edit(revision, { card });
  const setLuaScript = (lua: string) => editor.edit(revision, { lua });
  const catalogSequence = useRef(0);
  const [cardFilter, setCardFilter] = useState('');
  const [explorerFilter, setExplorerFilter] = useState<ExplorerFilter>('all');
  const [showStringsPanel, setShowStringsPanel] = useState(false);

  const [imgCacheBust, setImgCacheBust] = useState(0);
  const [sandboxResult, setSandboxResult] = useState<any>(null);
  const [sandboxRunning, setSandboxRunning] = useState(false);

  const [proposalQuery, setProposalQuery] = useState({ pendingOnly: true, offset: 0 });
  const [proposalPage, setProposalPage] = useState<ProposalPage | null>(null);
  const [proposalFailed, setProposalFailed] = useState(false);
  const [pendingProposalCount, setPendingProposalCount] = useState<number | null>(null);
  const proposals = proposalPage?.proposals ?? [];
  const canViewProposals = hasPerm(user, 'diy:view');
  const viewingProposals = workspace === 'proposals';
  const inspectorSequence = useRef(0);
  const [reviewComment, setReviewComment] = useState('');

  const [poolDecks, setPoolDecks] = useState<any[]>([]);
  const [chaosPreview, setChaosPreview] = useState<any>(null);
  const [cardQuery, setCardQuery] = useState('');
  const [cards, setCards] = useState<any[]>([]);

  const [showNewPkgForm, setShowNewPkgForm] = useState(false);
  const [newPkgId, setNewPkgId] = useState('');
  const [newPkgName, setNewPkgName] = useState('');
  const [showYpkImporter, setShowYpkImporter] = useState(false);
  const [ypkTargetId, setYpkTargetId] = useState('');
  const [ypkTargetName, setYpkTargetName] = useState('');
  const [ypkMergeMode, setYpkMergeMode] = useState(true);
  const [ypkAutoReload, setYpkAutoReload] = useState(true);
  const [ypkImporting, setYpkImporting] = useState(false);
  const [ypkUploadProg, setYpkUploadProg] = useState<UploadProgressInfo | null>(null);
  const [ypkPreviewToken, setYpkPreviewToken] = useState<string | null>(null);
  const [ypkPreviewReport, setYpkPreviewReport] = useState<YpkInspectionReport | null>(null);

  const [explorerModalTitle, setExplorerModalTitle] = useState('');
  const [explorerModalReport, setExplorerModalReport] = useState<YpkInspectionReport | null>(null);
  const [explorerModalResolver, setExplorerModalResolver] = useState<YpkEntryResolver | null>(null);

  useEffect(() => () => { inspectorSequence.current++; }, [proposalQuery, workspace]);

  useEffect(() => {
    setProposalPage(null);
    setProposalFailed(false);
    if (!canViewProposals) {
      setPendingProposalCount(null);
      return;
    }
    const { pendingOnly, offset } = proposalQuery;
    const path = viewingProposals ? proposalPath(pendingOnly, offset) : '/api/v1/diy/proposals?status=pending&countOnly=true';
    return watchPage(
      async signal => {
        const page = await apiFetch<ProposalPage>(path, { signal });
        if (!Array.isArray(page?.proposals) || !Number.isInteger(page.total) || !Number.isInteger(page.pendingCount))
          throw new Error('提案列表格式错误');
        return page;
      },
      page => {
        setPendingProposalCount(page.pendingCount);
        if (!viewingProposals) return;
        const validOffset = clampProposalOffset(offset, page.total);
        if (validOffset !== offset) setProposalQuery({ pendingOnly, offset: validOffset });
        else setProposalPage(page);
      },
      () => setProposalFailed(true)
    );
  }, [proposalQuery, viewingProposals, canViewProposals]);

  const loadAll = useCallback(async () => {
    const sequence = ++catalogSequence.current;
    try {
      if (hasPerm(user, 'diy:view')) {
        const [d, cf] = await Promise.all([
          apiFetch('/api/v1/diy/packages'),
          apiFetch('/api/v1/diy/conflicts')
        ]);
        if (sequence !== catalogSequence.current) return;
        const available = d.packages || [];
        setPackages(available);
        setTrash(d.trash || []);
        setConflicts(cf);
        const current = editor.snapshot();
        if (!current.pending && !available.some((p: any) => p.manifest.id === current.packageId))
          editor.selectPackage(available[0]?.manifest.id ?? '');
        await editor.refreshCards();
      }
      if (hasPerm(user, 'deck_pool:view')) {
        const p = await apiFetch('/api/v1/decks/pool');
        if (sequence === catalogSequence.current) setPoolDecks(p.decks || []);
      }
    } catch (err) {
      if (sequence === catalogSequence.current)
        notify(err instanceof Error ? err.message : '加载工作台资源失败', 'err');
    }
  }, [user, notify, editor]);

  useEffect(() => {
    loadAll();
    return () => { catalogSequence.current++; };
  }, [loadAll]);

  useLayoutEffect(() => {
    setComposerDoc(createDefaultComposerDoc());
    setEgoOverlay(null);
    setInspectorTab('stats');
    setSandboxResult(null);
    setSandboxRunning(false);
    setMobilePane(editor.snapshot().draft || editor.snapshot().loadingCard ? 'editor' : 'explorer');
  }, [editor, revision]);

  useEffect(() => {
    if (!hasUnsavedChanges(studio, true)) return;
    const warn = (event: BeforeUnloadEvent) => {
      event.preventDefault();
      event.returnValue = true;
    };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [studio]);

  const canLeave = (includeStrings: boolean) =>
    !pending && (!hasUnsavedChanges(studio, includeStrings) ||
      window.confirm(`工作包 ${selectedPkgId} 有未保存的修改。是否放弃这些修改？`));

  const switchPackage = async (id: string) => {
    if (id === selectedPkgId || !canLeave(true)) return;
    editor.selectPackage(id);
    setShowStringsPanel(false);
    setCardFilter('');
    setExplorerFilter('all');
    try {
      await editor.refreshCards();
    } catch (err) {
      notify(err instanceof Error ? err.message : '读取包内卡片失败', 'err');
    }
  };

  const selectCardForEdit = async (cardId: number) => {
    if (!canLeave(false)) return;
    try {
      await editor.selectCard(studio, cardId);
    } catch (err) {
      notify(err instanceof Error ? err.message : '加载卡片详情失败', 'err');
    }
  };

  const startNewCardDraft = () => {
    if (!canLeave(false)) return;
    const nextId = pkgCards.length ? Math.max(...pkgCards.map(x => x.card.id)) + 1 : 99000001;
    const card = createInitialDraft(nextId);
    card.name = `新 DIY 卡 #${nextId}`;
    editor.newCard(studio, card, generateSmartLuaTemplate(card));
  };

  const cloneCurrentCard = () => {
    if (!editingCard || pending) return;
    const id = Math.max(...pkgCards.map(x => x.card.id), editingCard.id) + 1;
    editor.newCard(studio, { ...editingCard, id, name: `${editingCard.name} (副本)` }, luaScript);
    notify(`已克隆为新卡密 #${id}，修改后点击保存即可入库`);
  };

  const saveCardDirect = async (autoReload: boolean) => {
    if (!editingCard) return;
    try {
      const result = await editor.write(studio, 'save', { autoReload });
      if (!result) return;
      notify(result.warning ?? `已保存至 ${selectedPkgId} · ${editingCard.name} (#${editingCard.id})` +
        (result.reload ? `，已热重载至 Catalog v${result.reload.catalogVersion}` : ''));
      await loadAll();
    } catch (err) {
      notify(err instanceof Error ? err.message : '保存失败', 'err');
    }
  };

  const saveStringsConf = async () => {
    try {
      if (await editor.write(studio, 'strings')) notify(`已保存 ${selectedPkgId} 的 strings.conf`);
    } catch (err) {
      notify(err instanceof Error ? err.message : '保存 strings.conf 失败', 'err');
    }
  };

  useLayoutEffect(() => {
    if (workspace !== 'workbench' || !hasPerm(user, 'diy:edit')) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (!isSaveShortcut(e) || e.defaultPrevented) return;
      e.preventDefault();
      if (e.repeat || e.isComposing || pending || explorerModalReport || showNewPkgForm || showYpkImporter) return;
      if (e.target instanceof Element && e.target.closest('[data-strings-conf]')) void saveStringsConf();
      else if (draft) void saveCardDirect(true);
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  });

  const submitAsProposal = async () => {
    try {
      if (!await editor.write(studio, 'proposal')) return;
      notify('已提交至提案审批中心');
      setProposalQuery({ pendingOnly: true, offset: 0 });
      setWorkspace('proposals');
      await loadAll();
    } catch (err) {
      notify(err instanceof Error ? err.message : '提交提案失败', 'err');
    }
  };

  const deleteCurrentCard = async () => {
    if (!draft?.original || pending || !window.confirm(
      `确定从工作包 ${selectedPkgId}${draft.sourceCdb ? ' / ' + draft.sourceCdb : ''} 删除「${draft.original.name}」(#${draft.original.id})` +
      ((draft.sourceCount ?? 1) > 1 ? '？其他库的同卡密记录将重新生效，保留共用脚本和卡图。' : '及其脚本和卡图？')
    )) return;
    try {
      if (!await editor.write(studio, 'delete')) return;
      notify(`已从包 ${selectedPkgId} 移除卡片 #${draft.original.id}`);
      await loadAll();
    } catch (err) {
      notify(err instanceof Error ? err.message : '删除失败', 'err');
    }
  };

  const runSandbox = async () => {
    if (!editingCard) return;
    setSandboxRunning(true);
    try {
      const res = await apiFetch('/api/v1/diy/sandbox-test', {
        method: 'POST',
        body: JSON.stringify({ card: editingCard, luaScript, testExecuteFirstActivation: true })
      });
      if (editor.snapshot().draft !== draft) return;
      setSandboxResult(res.result);
      if (res.result.success) {
        notify(`ocgcore 沙盒预检通过 (${res.result.elapsedMs} ms)`);
      } else {
        notify('沙盒检测到脚本错误或安全违规，请查看下方诊断台', 'err');
      }
    } catch (err) {
      if (editor.snapshot().draft === draft) notify(err instanceof Error ? err.message : '沙盒运行失败', 'err');
    } finally {
      if (editor.snapshot().revision === revision) setSandboxRunning(false);
    }
  };

  const uploadCardArtwork = async (files: FileList | null) => {
    if (!files?.length || !editingCard) return;
    try {
      if (!await editor.write(studio, 'image', { image: files[0] })) return;
      setImgCacheBust((n) => n + 1);
      notify(`卡图已保存至 ${selectedPkgId}/pics/${editingCard.id}`);
      await editor.refreshCards();
    } catch (err) {
      notify(err instanceof Error ? err.message : '卡图上传失败', 'err');
    }
  };

  const replacePackage = async (request: () => Promise<string>) => {
    if (!canLeave(true)) return;
    try {
      await editor.replacePackage(studio, request);
      await loadAll();
    } catch (err) {
      notify(err instanceof Error ? err.message : '更新工作包失败', 'err');
    }
  };

  const reviewProposal = async (proposalId: string, approve: boolean) => {
    const review = async () => {
      const res = await apiFetch(`/api/v1/diy/proposals/${proposalId}/review`, {
        method: 'POST',
        body: JSON.stringify({ approve, comment: reviewComment })
      });
      setReviewComment('');
      setProposalQuery(current => ({ ...current }));
      notify(res.message || (approve ? '提案已批准并热重载生效' : '提案已驳回'));
      return selectedPkgId;
    };
    if (approve && proposals.some(p => p.id === proposalId && p.packageId === selectedPkgId))
      return replacePackage(review);
    try {
      await review();
      await loadAll();
    } catch (err) {
      notify(err instanceof Error ? err.message : '审批失败', 'err');
    }
  };

  const createPackage = (e: React.FormEvent) => {
    e.preventDefault();
    void replacePackage(async () => {
      const id = newPkgId.trim();
      await apiFetch('/api/v1/diy/packages', {
        method: 'POST',
        body: JSON.stringify({ id, name: newPkgName.trim() || id })
      });
      setNewPkgId('');
      setNewPkgName('');
      setShowNewPkgForm(false);
      notify('受管 DIY 包创建成功');
      return id;
    });
  };

  const uploadFiles = (files: FileList | null) => {
    if (!files || files.length === 0 || !selectedPkgId) return;
    const fd = new FormData();
    Array.from(files).forEach((f) => fd.append('files', f));
    void replacePackage(async () => {
      const res = await apiFetch(`/api/v1/diy/packages/${encodeURIComponent(selectedPkgId)}/upload`, {
        method: 'POST',
        body: fd
      });
      if (res.errors?.length) {
        notify(`部分文件被安全拦截: ${res.errors.join('; ')}`, 'err');
      } else {
        notify(`成功导入 ${res.savedFiles.length} 项资源至 ${selectedPkgId}`);
      }
      return selectedPkgId;
    });
  };

  const previewYpkBeforeImport = async (files: FileList | null) => {
    if (!files || files.length === 0) return;
    const file = files[0];
    setYpkUploadProg({ loaded: 0, total: file.size, percent: 0 });
    try {
      const fd = new FormData();
      fd.append('file', file);
      const res = await apiUploadWithProgress<{
        previewToken: string;
        suggestedPackageId: string;
        suggestedName: string;
        report: YpkInspectionReport;
      }>('/api/v1/diy/inspect-ypk', fd, (p) => setYpkUploadProg(p));

      setYpkPreviewToken(res.previewToken);
      setYpkPreviewReport(res.report);
      if (!ypkTargetId.trim()) setYpkTargetId(res.suggestedPackageId);
      if (!ypkTargetName.trim()) setYpkTargetName(res.suggestedName);
      notify(`已透视 ${file.name}：共 ${res.report.totalFiles} 个文件 · ${res.report.cardCount} 张卡片，核对无误点击确认即可秒级导入！`);
    } catch (err) {
      notify(err instanceof Error ? err.message : '透视解析 .ypk 失败', 'err');
    } finally {
      setYpkUploadProg(null);
    }
  };

  const confirmImportPreviewedYpk = async () => {
    if (!ypkPreviewToken) return;
    setYpkImporting(true);
    await replacePackage(async () => {
      const res = await apiFetch('/api/v1/diy/packages/import-ypk', {
        method: 'POST',
        body: JSON.stringify({
          previewToken: ypkPreviewToken,
          packageId: ypkTargetId.trim() || undefined,
          name: ypkTargetName.trim() || undefined,
          merge: ypkMergeMode,
          autoReload: ypkAutoReload
        })
      });
      const r = res.importResult;
      setYpkTargetId('');
      setYpkTargetName('');
      setYpkPreviewToken(null);
      setYpkPreviewReport(null);
      setShowYpkImporter(false);
      notify(
        `YPK 导入成功 [${res.packageId}]：卡片 ${r.totalCards} 张 · 脚本 ${r.importedScripts} 个 · 卡图 ${r.importedImages} 张 · 卡组 ${r.importedDecks} 套${
          res.reload ? `（已热重载至 Catalog v${res.reload.catalogVersion}）` : ''
        }`
      );
      return res.packageId;
    });
    setYpkImporting(false);
  };

  const openInstalledPkgInspector = async (pkgId: string) => {
    const sequence = ++inspectorSequence.current;
    try {
      const res = await apiFetch<{ report: YpkInspectionReport }>(
        `/api/v1/diy/packages/${encodeURIComponent(pkgId)}/inspect`
      );
      if (sequence !== inspectorSequence.current) return;
      setExplorerModalTitle(`受管 DIY 包文件树与可视化透视 · ${pkgId}`);
      setExplorerModalReport(res.report);
      setExplorerModalResolver(createInstalledPackageResolver('/api/v1', pkgId));
    } catch (err) {
      if (sequence === inspectorSequence.current) notify(err instanceof Error ? err.message : '读取包内部文件清单失败', 'err');
    }
  };

  const openProposalYpkInspector = async (proposalId: string, title: string) => {
    const sequence = ++inspectorSequence.current;
    try {
      const res = await apiFetch<{ report: YpkInspectionReport }>(
        `/api/v1/diy/proposals/${encodeURIComponent(proposalId)}/inspect-ypk`
      );
      if (sequence !== inspectorSequence.current) return;
      setExplorerModalTitle(`待审 .ypk 提案全包透视 · ${title}`);
      setExplorerModalReport(res.report);
      setExplorerModalResolver(createProposalYpkResolver(proposalId));
    } catch (err) {
      if (sequence === inspectorSequence.current) notify(err instanceof Error ? err.message : '读取待审 .ypk 详情失败', 'err');
    }
  };

  const runChaosPreview = async () => {
    try {
      const res = await apiFetch('/api/v1/decks/chaos-preview', {
        method: 'POST',
        body: JSON.stringify({ mainSize: 40, pureChaos: false })
      });
      setChaosPreview(res);
    } catch (err) {
      notify(err instanceof Error ? err.message : '试抽失败', 'err');
    }
  };

  const searchCards = async (e?: React.FormEvent) => {
    e?.preventDefault();
    try {
      const res = await apiFetch(`/api/v1/cards/search?q=${encodeURIComponent(cardQuery)}&limit=30`);
      setCards(res.cards || []);
    } catch (err) {
      notify(err instanceof Error ? err.message : '查询失败', 'err');
    }
  };

  const filteredPkgCards = useMemo(() => {
    return pkgCards.filter((item: any) => {
      const c = item.card;
      const t = Number(c.type || 0);
      if (explorerFilter === 'monster' && (t & CARD_BITS.MONSTER) === 0) return false;
      if (explorerFilter === 'spell' && ((t & CARD_BITS.SPELL) === 0 || (t & CARD_BITS.MONSTER) !== 0)) return false;
      if (explorerFilter === 'trap' && ((t & CARD_BITS.TRAP) === 0 || (t & CARD_BITS.MONSTER) !== 0)) return false;
      if (explorerFilter === 'no_script' && item.hasScript) return false;
      if (explorerFilter === 'no_image' && item.hasImage) return false;

      if (cardFilter.trim()) {
        const kw = cardFilter.trim().toLowerCase();
        return (
          String(c.id).includes(kw) ||
          String(c.name || '').toLowerCase().includes(kw) ||
          String(c.desc || '').toLowerCase().includes(kw)
        );
      }
      return true;
    });
  }, [pkgCards, explorerFilter, cardFilter]);

  const adminYpkPreviewResolver = useMemo(
    () => (ypkPreviewToken ? createPreviewTokenResolver('/api/v1', ypkPreviewToken) : null),
    [ypkPreviewToken]
  );
  const currentArtworkUrl =
    selectedPkgId && draft?.hasImage && editingCard
      ? `/api/v1/diy/packages/${encodeURIComponent(selectedPkgId)}/cards/${Number(editingCard.id)}/image?v=${imgCacheBust}${
          editingCard.alias > 0 && editingCard.alias !== Number(editingCard.id) ? `&alias=${editingCard.alias}` : ''
        }`
      : null;

  return (
    <div className="space-y-4 animate-fade-in">
      <YpkExplorerModal
        open={Boolean(explorerModalReport && explorerModalResolver)}
        title={explorerModalTitle}
        report={explorerModalReport}
        resolver={explorerModalResolver}
        accent="indigo"
        onClose={() => {
          inspectorSequence.current++;
          setExplorerModalReport(null);
          setExplorerModalResolver(null);
        }}
      />

      {/* 顶层三工作面 Tabs + 全局热重载 */}
      <div className="flex flex-col md:flex-row md:items-center justify-between gap-2.5">
        <Tabs
          selectedKey={workspace}
          onSelectionChange={(k) => setWorkspace(String(k) as StudioWorkspace)}
          className="max-w-full"
        >
          <Tabs.ListContainer>
            <Tabs.List aria-label="工作台主视图切换">
              <Tabs.Tab id="workbench" className="text-xs px-3 gap-1.5">
                <Palette className="w-3.5 h-3.5" />
                <span>DIY 制卡 IDE 工作台</span>
                <Tabs.Indicator />
              </Tabs.Tab>
              <Tabs.Tab id="proposals" className="text-xs px-3 gap-1.5">
                <FileCheck2 className="w-3.5 h-3.5" />
                <span>提案审批中心</span>
                {pendingProposalCount !== null && pendingProposalCount > 0 && (
                  <Chip size="sm" variant="soft" color="warning" className="h-4 px-1.5 text-[10px] font-bold">
                    {pendingProposalCount}
                  </Chip>
                )}
                <Tabs.Indicator />
              </Tabs.Tab>
              <Tabs.Tab id="pool_catalog" className="text-xs px-3 gap-1.5">
                <Sparkles className="w-3.5 h-3.5" />
                <span>随机盲盒池 & 六维卡查</span>
                <Tabs.Indicator />
              </Tabs.Tab>
            </Tabs.List>
          </Tabs.ListContainer>
        </Tabs>

        <div className="flex flex-wrap items-center gap-2 shrink-0">
          {packages.some((p) => p.manifest?.enabled) && (
            <a
              href="/api/v1/diy/export-all.ypk"
              download
              className="button button--secondary h-8 inline-flex items-center gap-1.5 px-3 rounded-lg text-xs"
            >
              <Download className="w-3.5 h-3.5 text-emerald-400" /> 导出全服合集 .ypk
            </a>
          )}

          {hasPerm(user, 'diy:reload') && (
            <Button
              size="sm"
              variant="primary"
              onPress={async () => {
                const r = await apiFetch('/api/v1/diy/reload', { method: 'POST', body: '{}' });
                notify(`已热重载至 Catalog v${r.reload.catalogVersion}（进行中对局零中断）`);
                loadAll();
              }}
            >
              <RefreshCw className="w-3.5 h-3.5" /> 免重启热重载
            </Button>
          )}
        </div>
      </div>

      {/* ==================== 工作面 1：三栏制卡 IDE + 移动端单屏窗格切换 ==================== */}
      {workspace === 'workbench' && (
        <>
          <Card className="rounded-xl p-3.5 space-y-3 text-xs">
            <div className="flex flex-wrap items-center justify-between gap-2.5">
              <div className="flex flex-wrap items-center gap-2 min-w-0 flex-1">
                <span className="font-semibold text-foreground flex items-center gap-1.5 shrink-0">
                  <Layers className="w-4 h-4 text-indigo-400" /> 工作包:
                </span>
                <select
                  value={selectedPkgId}
                  disabled={!!pending}
                  onChange={(e) => void switchPackage(e.target.value)}
                  className="w-full sm:w-auto h-8 px-3 text-xs font-mono input-modern input-modern-indigo"
                >
                  {packages.length === 0 && <option value="">-- 请先新建或导入 .ypk 扩展包 --</option>}
                  {packages.map((p) => (
                    <option key={p.manifest.id} value={p.manifest.id}>
                      {p.manifest.name} ({p.manifest.id}) · {p.validation.cardCount} 卡 · P{p.manifest.priority}
                    </option>
                  ))}
                </select>

                {hasPerm(user, 'diy:edit') && (
                  <Button
                    size="sm"
                    variant="secondary"
                    onPress={() => {
                      setShowNewPkgForm((v) => !v);
                      setShowYpkImporter(false);
                    }}
                  >
                    <FolderPlus className="w-3.5 h-3.5 text-indigo-400" /> 新建包
                  </Button>
                )}

                {(hasPerm(user, 'diy:upload') || hasPerm(user, 'diy:edit')) && (
                  <Button
                    size="sm"
                    variant={showYpkImporter ? 'primary' : 'secondary'}
                    onPress={() => {
                      setShowYpkImporter((v) => !v);
                      setShowNewPkgForm(false);
                    }}
                  >
                    <FolderUp className="w-3.5 h-3.5" /> 导入 .ypk 整包
                  </Button>
                )}
              </div>

              <div className="flex flex-wrap items-center gap-1.5">
                {selectedPkgId && (
                  <>
                    <Button size="sm" variant="secondary" onPress={() => openInstalledPkgInspector(selectedPkgId)}>
                      <Eye className="w-3.5 h-3.5 text-indigo-400" /> 包内文件树
                    </Button>
                    <a
                      href={`/api/v1/diy/packages/${encodeURIComponent(selectedPkgId)}/export.ypk`}
                      download
                      className="button button--secondary h-8 inline-flex items-center gap-1 px-3 rounded-lg text-xs"
                    >
                      <Download className="w-3.5 h-3.5 text-sky-400" /> 导出 .ypk
                    </a>
                  </>
                )}

                {selectedPkgId && hasPerm(user, 'diy:upload') && (
                  <label className="button button--secondary h-8 inline-flex items-center gap-1 px-3 rounded-lg text-xs cursor-pointer">
                    <Upload className="w-3.5 h-3.5 text-indigo-400" /> 批量导入文件
                    <input
                      type="file"
                      multiple
                      disabled={!!pending}
                      accept=".cdb,.lua,.ydk,.ypk,.zip,.conf"
                      className="hidden"
                      onChange={(e) => {
                        uploadFiles(e.target.files);
                        e.target.value = '';
                      }}
                    />
                  </label>
                )}

                {selectedPkgId && hasPerm(user, 'diy:edit') && (
                  <Button
                    size="sm"
                    variant="danger-soft"
                    isDisabled={!!pending}
                    onPress={() => {
                      if (!window.confirm(`确定将工作包 ${selectedPkgId} 移入回收站？`)) return;
                      void replacePackage(async () => {
                        await apiFetch(`/api/v1/diy/packages/${encodeURIComponent(selectedPkgId)}`, { method: 'DELETE' });
                        notify('包已安全移入 .trash 回收站，随时可恢复');
                        return '';
                      });
                    }}
                  >
                    卸载入回收站
                  </Button>
                )}
              </div>
            </div>

            {showNewPkgForm && (
              <Surface variant="secondary" className="rounded-lg p-3 border border-border animate-fade-in">
                <form onSubmit={createPackage} className="flex flex-wrap items-center gap-2">
                  <span className="font-semibold text-indigo-400">新建受管 DIY 包：</span>
                  <Input
                    variant="secondary"
                    value={newPkgId}
                    onChange={(e) => setNewPkgId(e.target.value)}
                    placeholder="包英文标识 (如 starlight-pack)"
                    className="flex-1 min-w-44 font-mono text-xs"
                    required
                  />
                  <Input
                    variant="secondary"
                    value={newPkgName}
                    onChange={(e) => setNewPkgName(e.target.value)}
                    placeholder="中文显示名称 (如 星辉试作卡包)"
                    className="flex-1 min-w-44 text-xs"
                  />
                  <Button type="submit" size="sm" variant="primary" isDisabled={!!pending}>
                    立即创建
                  </Button>
                </form>
              </Surface>
            )}

            {showYpkImporter && (
              <Surface variant="secondary" className="rounded-xl p-4 border border-border space-y-3.5 animate-fade-in">
                <div className="font-semibold text-foreground flex items-center justify-between">
                  <span>透视 & 导入标准 .ypk / .zip 扩展包（最大 256MB，先查看包内文件树与卡片再一键入库）</span>
                  <Button size="sm" variant="ghost" className="h-6 px-2 text-xs" onPress={() => setShowYpkImporter(false)}>
                    收起
                  </Button>
                </div>

                <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-2.5 items-center">
                  <Input
                    variant="secondary"
                    value={ypkTargetId}
                    onChange={(e) => setYpkTargetId(e.target.value)}
                    placeholder="目标包 ID（留空自动生成）"
                    className="font-mono text-xs"
                  />
                  <Input
                    variant="secondary"
                    value={ypkTargetName}
                    onChange={(e) => setYpkTargetName(e.target.value)}
                    placeholder="包显示名（留空取原包名）"
                    className="text-xs"
                  />
                  <div className="flex flex-wrap items-center gap-3 px-1">
                    <Switch size="sm" isSelected={ypkMergeMode} onChange={setYpkMergeMode}>
                      <Switch.Control>
                        <Switch.Thumb />
                      </Switch.Control>
                      <Switch.Content>
                        <Label className="text-xs">增量合并</Label>
                      </Switch.Content>
                    </Switch>

                    <Switch size="sm" isSelected={ypkAutoReload} onChange={setYpkAutoReload}>
                      <Switch.Control>
                        <Switch.Thumb />
                      </Switch.Control>
                      <Switch.Content>
                        <Label className="text-xs">自动热重载</Label>
                      </Switch.Content>
                    </Switch>
                  </div>

                  <label
                    className={`button button--primary h-9 inline-flex items-center justify-center gap-1.5 px-4 rounded-lg text-xs cursor-pointer ${
                      ypkUploadProg ? 'opacity-60 pointer-events-none' : ''
                    }`}
                  >
                    <FolderUp className="w-4 h-4" />
                    <span>
                      {ypkUploadProg
                        ? `上传解析中 (${ypkUploadProg.percent}%)...`
                        : ypkPreviewReport
                          ? '重新选择 .ypk / .zip'
                          : '选择 .ypk / .zip 透视预览'}
                    </span>
                    <input
                      type="file"
                      accept=".ypk,.zip"
                      className="hidden"
                      onChange={(e) => {
                        previewYpkBeforeImport(e.target.files);
                        e.target.value = '';
                      }}
                    />
                  </label>
                </div>

                {ypkUploadProg && (
                  <div className="space-y-1">
                    <div className="h-2 rounded-full bg-background overflow-hidden border border-border">
                      <div
                        className="h-full bg-accent transition-all duration-150"
                        style={{ width: `${ypkUploadProg.percent}%` }}
                      />
                    </div>
                    <div className="text-[11px] font-mono text-muted">
                      {ypkUploadProg.percent}% · {formatBytes(ypkUploadProg.loaded)} / {formatBytes(ypkUploadProg.total)}
                    </div>
                  </div>
                )}

                {ypkPreviewReport && adminYpkPreviewResolver && (
                  <YpkPackageExplorer
                    report={ypkPreviewReport}
                    resolver={adminYpkPreviewResolver}
                    accent="indigo"
                    actionFooter={
                      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                        <span className="text-muted">
                          核对包内文件、卡面与脚本无误后，点击右侧按钮立即原子导入至受管包{' '}
                          <code className="text-indigo-400 font-mono">{ypkTargetId || ypkPreviewReport.archiveName}</code>
                        </span>
                        <Button
                          variant="primary"
                          isDisabled={!!pending || !!ypkUploadProg || !ypkPreviewReport.isSafe}
                          isPending={ypkImporting}
                          onPress={confirmImportPreviewedYpk}
                          className="shrink-0"
                        >
                          {ypkImporting && <Spinner color="current" size="sm" />}
                          <span>{ypkImporting ? '正在原子写入...' : '确认原子导入此 .ypk 扩展包'}</span>
                        </Button>
                      </div>
                    }
                  />
                )}
              </Surface>
            )}

            {conflicts?.conflicts?.length > 0 && (
              <Alert status="warning">
                <Alert.Indicator />
                <Alert.Content>
                  <Alert.Description className="text-xs">
                    冲突提示：共 {conflicts.conflicts.length} 张卡覆盖了基础卡库或跨包重复定义（
                    {conflicts.conflicts
                      .slice(0, 5)
                      .map((c: any) => `#${c.cardId} ${c.cardName}`)
                      .join('、')}
                    ）
                  </Alert.Description>
                </Alert.Content>
              </Alert>
            )}

            {trash.length > 0 && (
              <div className="flex flex-wrap items-center gap-2 pt-2 border-t border-separator">
                <span className="text-muted">回收站 (.trash)：</span>
                {trash.map((t) => (
                  <Surface key={t} variant="secondary" className="inline-flex items-center gap-2 px-2.5 py-1 rounded-md border border-border">
                    <span className="font-mono text-[11px]">{t}</span>
                    <Button
                      size="sm"
                      variant="ghost"
                      className="h-5 px-1.5 text-[11px] text-emerald-400"
                      onPress={async () => {
                        await apiFetch(`/api/v1/diy/trash/${encodeURIComponent(t)}/restore`, {
                          method: 'POST',
                          body: '{}'
                        });
                        notify('已从回收站恢复扩展包');
                        loadAll();
                      }}
                    >
                      恢复
                    </Button>
                  </Surface>
                ))}
              </div>
            )}
          </Card>

          {/* 移动端专属 IDE 窗格切换条 (lg:hidden)，彻底消除手机端三栏纵向长滚 */}
          <div className="lg:hidden">
            <Tabs
              selectedKey={mobilePane}
              onSelectionChange={(k) => setMobilePane(String(k) as MobileIdePane)}
              className="w-full"
            >
              <Tabs.ListContainer>
                <Tabs.List aria-label="移动端制卡 IDE 窗格切换" className="w-full">
                  <Tabs.Tab id="explorer" className="flex-1 text-xs">
                    卡表目录 ({pkgCards.length})
                    <Tabs.Indicator />
                  </Tabs.Tab>
                  <Tabs.Tab id="preview" className="flex-1 text-xs">
                    实时卡面 & 保存
                    <Tabs.Indicator />
                  </Tabs.Tab>
                  <Tabs.Tab id="editor" className="flex-1 text-xs">
                    属性 & Lua 沙盒
                    <Tabs.Indicator />
                  </Tabs.Tab>
                </Tabs.List>
              </Tabs.ListContainer>
            </Tabs>
          </div>

          {/* 核心三栏 IDE：左卡表导航 (3) + 中实时实体卡面预览台 (4) + 右结构化属性/Lua 沙盒检视器 (5) */}
          <div className="grid grid-cols-1 lg:grid-cols-12 gap-4 items-start">
            {/* 左栏：色彩编码卡片资源管理器 */}
            <Card
              className={`lg:col-span-3 rounded-xl p-3.5 space-y-3 flex-col ${
                mobilePane === 'explorer' ? 'flex' : 'hidden lg:flex'
              }`}
            >
              <div className="flex items-center justify-between gap-2">
                <span className="text-xs font-bold text-foreground">
                  卡表目录 ({filteredPkgCards.length}/{pkgCards.length})
                </span>
                {hasPerm(user, 'diy:edit') && (
                  <Button size="sm" variant="primary" className="h-7 px-2.5 text-xs" isDisabled={!!pending || !studio.cards} onPress={startNewCardDraft}>
                    <Plus className="w-3.5 h-3.5" /> 新建单卡
                  </Button>
                )}
              </div>

              <SearchField
                aria-label="搜包内卡片"
                variant="secondary"
                value={cardFilter}
                onChange={setCardFilter}
              >
                <SearchField.Group>
                  <SearchField.SearchIcon />
                  <SearchField.Input placeholder="搜卡名、卡密或效果词..." className="text-xs" />
                  <SearchField.ClearButton />
                </SearchField.Group>
              </SearchField>

              <div className="flex items-center gap-1 overflow-x-auto no-scrollbar pb-0.5">
                {(
                  [
                    ['all', '全部'],
                    ['monster', '怪兽'],
                    ['spell', '魔法'],
                    ['trap', '陷阱'],
                    ['no_script', '缺脚本'],
                    ['no_image', '缺图']
                  ] as [ExplorerFilter, string][]
                ).map(([k, label]) => (
                  <button
                    key={k}
                    type="button"
                    onClick={() => setExplorerFilter(k)}
                    className={`px-2 py-0.5 rounded-md text-[10px] font-medium shrink-0 cursor-pointer border transition ${
                      explorerFilter === k
                        ? 'bg-surface-secondary border-accent text-foreground font-semibold'
                        : 'bg-background border-border text-muted hover:text-foreground'
                    }`}
                  >
                    {label}
                  </button>
                ))}
              </div>

              <div className="space-y-1.5 max-h-[520px] overflow-y-auto pr-0.5">
                {filteredPkgCards.map((item: any) => {
                  const c = item.card;
                  const fTheme = resolveCardFrameTheme(Number(c.type || 0));
                  const isSelected = draft?.original?.id === c.id;
                  const isLink = (c.type & CARD_BITS.LINK) !== 0;

                  return (
                    <div
                      key={c.id}
                      onClick={() => void selectCardForEdit(c.id)}
                      className={`p-2.5 rounded-lg border text-xs cursor-pointer transition ${
                        isSelected
                          ? 'bg-surface-secondary border-accent shadow-2xs'
                          : 'bg-background/60 border-border hover:border-foreground/25'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-1.5">
                        <div className="flex items-center gap-2 min-w-0">
                          <span className={`w-2.5 h-2.5 rounded-xs shrink-0 ${fTheme.dotColor}`} title={fTheme.kindLabel} />
                          <span className="font-semibold text-foreground truncate">{c.name || '<未命名>'}</span>
                        </div>
                        <span className="font-mono text-[10px] text-muted shrink-0">#{c.id}</span>
                      </div>
                      {item.sourceCount > 1 && <div className="text-[10px] text-warning break-all">
                        {item.sourceCdb} 生效 · 共 {item.sourceCount} 个同卡密记录
                      </div>}

                      <div className="flex items-center justify-between gap-2 mt-1 text-[10px] text-muted">
                        <span className="truncate">
                          {fTheme.kindLabel}
                          {!fTheme.isSpell && !fTheme.isTrap
                            ? isLink
                              ? ` · L-${countLinkArrows(c.linkMarker) || c.level} · ATK ${formatStatDisplay(c.attack)}`
                              : ` · ★${c.level} · ${formatStatDisplay(c.attack)}/${formatStatDisplay(c.defense)}`
                            : ''}
                        </span>
                        <span className="flex items-center gap-1 shrink-0">
                          <span
                            className={`px-1 rounded ${
                              item.hasScript ? 'bg-emerald-500/15 text-emerald-400' : 'bg-amber-500/15 text-amber-400'
                            }`}
                          >
                            Lua
                          </span>
                          <span
                            className={`px-1 rounded ${
                              item.hasImage ? 'bg-sky-500/15 text-sky-400' : 'bg-surface-tertiary text-muted'
                            }`}
                          >
                            图
                          </span>
                        </span>
                      </div>
                    </div>
                  );
                })}

                {filteredPkgCards.length === 0 && (
                  <div className="py-10 text-center text-xs text-muted space-y-1">
                    <div>{pkgCards.length === 0 ? '当前工作包尚无卡片' : '无符合筛选条件的卡片'}</div>
                    <div className="text-[11px]">点击右上角「新建单卡」或上方「导入 .ypk 整包」</div>
                  </div>
                )}
              </div>

              {selectedPkgId && studio.cards && (
                <div key={selectedPkgId} data-strings-conf className="pt-2.5 border-t border-separator space-y-2" inert={!!pending}>
                  <div className="flex items-center justify-between text-xs">
                    <button
                      type="button"
                      onClick={() => setShowStringsPanel((v) => !v)}
                      className="text-foreground font-semibold hover:text-accent cursor-pointer"
                    >
                      {showStringsPanel ? '▾' : '▸'} 本包自定义字段 (strings.conf)
                    </button>
                    {showStringsPanel && hasPerm(user, 'diy:edit') && (
                      <Button size="sm" variant="ghost" className="h-6 px-2 text-xs text-indigo-400" onPress={saveStringsConf}>
                        保存配置
                      </Button>
                    )}
                  </div>
                  {showStringsPanel && (
                    <CodeMirrorEditor
                      value={stringsConfText}
                      onChange={(text) => editor.editStrings(revision, text)}
                      language="conf"
                      accent="indigo"
                      placeholder="!setname 0xa100 星辉"
                      minHeight="84px"
                      maxHeight="150px"
                      compact
                    />
                  )}
                </div>
              )}
            </Card>

            {editingCard && draft ? (
            <React.Fragment key={revision}>
            {/* 中栏：实时实体卡面预览台 + 快捷保存底座 */}
            <div
              className={`lg:col-span-4 lg:sticky lg:top-4 space-y-3 ${
                mobilePane === 'preview' ? 'block' : 'hidden lg:block'
              }`}
            >
              <Card className="rounded-xl p-4 space-y-3.5">
                <div className="flex items-center justify-between text-xs">
                  <span className="font-bold text-foreground flex items-center gap-1.5">
                    <Sparkles className="w-3.5 h-3.5 text-amber-400" /> 实时卡面渲染预览
                  </span>
                  <span className="text-[10px] text-muted">点击或拖拽上传卡图</span>
                </div>
                <div className="text-xs break-all" aria-live="polite">
                  工作包 <strong>{draft.packageId}</strong> · {draft.original ? '' : '新卡 '}#{editingCard.id}
                  {draft.sourceCdb && <span> · {draft.sourceCdb}</span>}
                  {hasUnsavedChanges(studio, false) && <span className="text-warning"> · 未保存</span>}
                </div>

                <YgoCardVisualPreview
                  card={editingCard}
                  imageUrl={currentArtworkUrl}
                  canUploadImage={!pending && hasPerm(user, 'diy:edit')}
                  onSelectImageFiles={uploadCardArtwork}
                  egoOverlay={inspectorTab === 'composer' ? egoOverlay : null}
                />

                {hasPerm(user, 'diy:edit') && (
                  <div className="space-y-2 pt-1">
                    <Button
                      variant="primary"
                      fullWidth
                      isPending={savingCard}
                      isDisabled={!!pending}
                      onPress={() => saveCardDirect(true)}
                    >
                      {savingCard ? <Spinner color="current" size="sm" /> : <Save className="w-4 h-4" />}
                      <span>{savingCard ? '正在校验保存...' : '保存并热重载 (Ctrl+S)'}</span>
                    </Button>

                    <div className="grid grid-cols-4 gap-1.5">
                      <Button
                        size="sm"
                        variant="secondary"
                        className="px-1 text-[11px]"
                        isDisabled={!!pending}
                        onPress={() => saveCardDirect(false)}
                      >
                        仅存包内
                      </Button>
                      <Button
                        size="sm"
                        variant="secondary"
                        className="px-1 text-[11px] text-amber-300"
                        isDisabled={!!pending}
                        onPress={submitAsProposal}
                      >
                        转交提案
                      </Button>
                      <Button
                        size="sm"
                        variant="secondary"
                        className="px-1 text-[11px]"
                        isDisabled={!!pending}
                        onPress={cloneCurrentCard}
                      >
                        <CopyPlus className="w-3 h-3" /> 克隆
                      </Button>
                      <Button
                        size="sm"
                        variant="danger-soft"
                        className="px-1 text-[11px]"
                        isDisabled={!!pending || !draft.original}
                        onPress={deleteCurrentCard}
                      >
                        <Trash2 className="w-3 h-3" /> 删除
                      </Button>
                    </div>
                  </div>
                )}
              </Card>
            </div>

            {/* 右栏：结构化属性检视器 & CodeMirror Lua 引擎沙盒 */}
            <Card
              inert={!!pending}
              className={`lg:col-span-5 rounded-xl p-4 space-y-4 ${
                mobilePane === 'editor' ? 'flex flex-col' : 'hidden lg:flex lg:flex-col'
              }`}
            >
              <Tabs
                selectedKey={inspectorTab}
                onSelectionChange={(k) => setInspectorTab(String(k) as InspectorTab)}
                className="w-full"
              >
                <Tabs.ListContainer>
                  <Tabs.List aria-label="单卡属性与脚本检视器" className="w-full">
                    <Tabs.Tab id="composer" className="flex-1 text-xs">
                      ✦ 效果组合 / 技能
                      <Tabs.Indicator />
                    </Tabs.Tab>
                    <Tabs.Tab id="stats" className="flex-1 text-xs">
                      1. 卡面与数值
                      <Tabs.Indicator />
                    </Tabs.Tab>
                    <Tabs.Tab id="text" className="flex-1 text-xs">
                      2. 效果文本
                      <Tabs.Indicator />
                    </Tabs.Tab>
                    <Tabs.Tab id="script" className="flex-1 text-xs">
                      3. Lua & 沙盒
                      <Tabs.Indicator />
                    </Tabs.Tab>
                  </Tabs.List>
                </Tabs.ListContainer>
              </Tabs>

              {inspectorTab === 'composer' && (
                <EgoCompositionalBuilder
                  card={editingCard}
                  doc={composerDoc}
                  onChangeCard={setEditingCard}
                  onChangeDoc={setComposerDoc}
                  onSyncLuaScript={setLuaScript}
                  onOverlayChange={setEgoOverlay}
                  accent="indigo"
                  notify={notify}
                />
              )}

              {inspectorTab === 'stats' && (
                <CardBaseStatsInspector
                  card={editingCard}
                  lockCardId={!!draft.original}
                  onChange={setEditingCard}
                  stringsConfText={stringsConfText}
                  accent="indigo"
                />
              )}

              {inspectorTab === 'text' && (
                <CardTextAndStringsInspector
                  card={editingCard}
                  onChange={setEditingCard}
                  accent="indigo"
                  showHintStrings={true}
                />
              )}

              {inspectorTab === 'script' && (
                <div className="space-y-3 text-xs">
                  {!luaScript && <p className="text-muted">
                    {draft.originalScript ? '保存后将删除该卡的脚本。' : '当前没有脚本。需要时可手动生成脚本骨架。'}
                  </p>}
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <Button
                      size="sm"
                      variant="secondary"
                      onPress={() => {
                        setLuaScript(generateSmartLuaTemplate(editingCard));
                        notify('已按当前卡片种类生成对应 OCGCore 脚本骨架');
                      }}
                    >
                      <Wand2 className="w-3.5 h-3.5 text-amber-400" /> 按当前卡种生成骨架
                    </Button>

                    {hasPerm(user, 'diy:sandbox_test') && (
                      <Button
                        size="sm"
                        variant="primary"
                        isPending={sandboxRunning}
                        onPress={runSandbox}
                      >
                        {sandboxRunning ? <Spinner color="current" size="sm" /> : <Play className="w-3.5 h-3.5" />}
                        <span>{sandboxRunning ? '沙盒试跑中...' : '运行 ocgcore 情景沙盒'}</span>
                      </Button>
                    )}
                  </div>

                  <CodeMirrorEditor
                    value={luaScript}
                    onChange={setLuaScript}
                    language="lua"
                    accent="indigo"
                    title={`script/c${editingCard.id}.lua`}
                    minHeight="360px"
                    maxHeight="540px"
                  />

                  {sandboxResult && (
                    <Alert status={sandboxResult.success ? 'success' : 'danger'} className="animate-fade-in">
                      <Alert.Indicator>
                        {sandboxResult.success ? (
                          <CheckCircle2 className="w-4 h-4 text-emerald-400" />
                        ) : (
                          <XCircle className="w-4 h-4 text-rose-400" />
                        )}
                      </Alert.Indicator>
                      <Alert.Content className="space-y-1">
                        <Alert.Title className="text-xs font-bold flex flex-wrap items-center justify-between gap-2">
                          <span>
                            {sandboxResult.success ? 'ocgcore 引擎沙盒预检通过' : '沙盒拦截：发现错误'} · {sandboxResult.elapsedMs} ms
                          </span>
                          <span className="font-mono text-[11px]">
                            可通召:{sandboxResult.summonableCount} · 可发动:{sandboxResult.activatableCount} · P0 LP:{sandboxResult.postPlayer0Lp}
                          </span>
                        </Alert.Title>
                        <Alert.Description className="space-y-1 text-[11px]">
                          {sandboxResult.staticAuditViolations?.length > 0 && (
                            <div className="font-mono break-all">静态安全拦截：{sandboxResult.staticAuditViolations.join(' | ')}</div>
                          )}
                          {sandboxResult.luaErrors?.length > 0 && (
                            <div className="font-mono break-all">Lua 运行时异常：{sandboxResult.luaErrors.join(' | ')}</div>
                          )}
                          {sandboxResult.observedMessages?.length > 0 && (
                            <div>引擎消息流：{sandboxResult.observedMessages.join(' → ')}</div>
                          )}
                        </Alert.Description>
                      </Alert.Content>
                    </Alert>
                  )}
                </div>
              )}

              {/* 移动端底部快捷保存条 */}
              {hasPerm(user, 'diy:edit') && (
                <div className="lg:hidden pt-2 border-t border-separator flex items-center gap-2">
                  <Button size="sm" variant="secondary" onPress={() => setMobilePane('preview')}>
                    查看卡面
                  </Button>
                  <Button
                    size="sm"
                    variant="primary"
                    className="flex-1"
                    isPending={savingCard}
                    isDisabled={!!pending}
                    onPress={() => saveCardDirect(true)}
                  >
                    <Save className="w-3.5 h-3.5" /> 保存并热重载
                  </Button>
                </div>
              )}
            </Card>
            </React.Fragment>
            ) : (
              <Card className="lg:col-span-9 rounded-xl p-8 text-center text-sm text-muted" role="status">
                {studio.loadingCard ? '正在加载卡片…' : selectedPkgId
                  ? '从卡表打开一张卡，或新建单卡开始编辑。'
                  : '请先新建或导入一个工作包。'}
                {selectedPkgId && !studio.cards && (
                  <Button size="sm" variant="secondary" className="mx-auto mt-3" onPress={loadAll}>重新加载卡表</Button>
                )}
              </Card>
            )}
          </div>
        </>
      )}

      {/* ==================== 工作面 2：可视化提案审批中心 ==================== */}
      {workspace === 'proposals' && !canViewProposals && <p className="text-sm text-muted">当前账号没有查看 DIY 提案的权限。</p>}
      {workspace === 'proposals' && canViewProposals && (
        <Card className="rounded-xl p-4 sm:p-5 space-y-4 text-xs animate-fade-in">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <div>
              <h2 className="text-sm sm:text-base font-bold flex items-center gap-2">
                <FileCheck2 className="w-4 h-4 text-indigo-400" /> DIY 社区投稿与外部 MCP 提案审批门禁
              </h2>
              <p className="text-[11px] text-muted mt-0.5">
                审阅玩家或受限 AI 提交的单卡 / <code className="font-mono text-indigo-400">.ypk</code> 整包变更，批准后自动原子落盘并热重载全服卡库
              </p>
            </div>
            <Input
              variant="secondary"
              value={reviewComment}
              onChange={(e) => setReviewComment(e.target.value)}
              placeholder="统一填写可选审批意见备注..."
              className="w-full sm:w-72 text-xs"
            />
          </div>

          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <Button size="sm" variant={proposalQuery.pendingOnly ? 'primary' : 'secondary'}
                aria-pressed={proposalQuery.pendingOnly} onPress={() => setProposalQuery({ pendingOnly: true, offset: 0 })}>
                待审阅 {pendingProposalCount !== null && `(${pendingProposalCount})`}
              </Button>
              <Button size="sm" variant={proposalQuery.pendingOnly ? 'secondary' : 'primary'}
                aria-pressed={!proposalQuery.pendingOnly} onPress={() => setProposalQuery({ pendingOnly: false, offset: 0 })}>
                全部提案
              </Button>
              <Button size="sm" variant="ghost" onPress={() => setProposalQuery(current => ({ ...current }))}>
                <RefreshCw className="w-3.5 h-3.5" /> 刷新
              </Button>
            </div>
            <div className="flex flex-wrap items-center gap-2">
              <span role="status" className="text-muted">
                {proposalFailed ? '加载失败，请刷新重试' : !proposalPage ? '正在加载提案…' :
                  proposalPage.total > 0 ? `第 ${proposalQuery.offset + 1}–${proposalQuery.offset + proposals.length} 条，共 ${proposalPage.total} 条` : '共 0 条'}
              </span>
              <Button size="sm" variant="secondary" isDisabled={proposalQuery.offset === 0}
                onPress={() => setProposalQuery({ ...proposalQuery, offset: proposalQuery.offset - proposalPageSize })}>上一页</Button>
              <Button size="sm" variant="secondary" isDisabled={!proposalPage || proposalQuery.offset + proposalPageSize >= proposalPage.total}
                onPress={() => setProposalQuery({ ...proposalQuery, offset: proposalQuery.offset + proposalPageSize })}>下一页</Button>
            </div>
          </div>

          <div className="space-y-3">
            {proposals.map((p) => {
              const parsed = parseProposalDiff(p.diffJson);
              const cardsInProp: any[] = parsed?.Cards || parsed?.cards || [];
              const imagesInProp: any[] = parsed?.Images || parsed?.images || [];
              const decksInProp: any[] = parsed?.Decks || parsed?.decks || [];
              const stagedYpk: string | undefined = parsed?.StagedYpkFileName || parsed?.stagedYpkFileName;

              return (
                <Surface key={p.id} variant="secondary" className="rounded-xl p-4 space-y-3 border border-border">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2 flex-wrap">
                      <span className="font-bold text-sm text-foreground">{p.title}</span>
                      <Chip size="sm" variant="soft" color="accent" className="h-5 px-2 font-mono text-[10px]">
                        目标包: {p.packageId}
                      </Chip>
                    </div>
                    <div className="flex items-center gap-2">
                      <span className="text-[11px] text-muted">
                        投稿人: {p.proposerName || '匿名'} · {new Date(p.createdAt).toLocaleString()}
                      </span>
                      <Chip
                        size="sm"
                        variant="soft"
                        color={p.status === 'approved' ? 'success' : p.status === 'rejected' ? 'danger' : 'warning'}
                        className="h-5 px-2 text-[10px]"
                      >
                        {p.status === 'pending' ? '待审阅' : p.status === 'approved' ? '已批准' : '已驳回'}
                      </Chip>
                    </div>
                  </div>

                  {cardsInProp.length > 0 && (
                    <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                      {cardsInProp.slice(0, 6).map((ci: any, idx: number) => {
                        const rawCard = ci.Card || ci.card || {};
                        const cid = Number(rawCard.Id ?? rawCard.id ?? 0);
                        const cname = rawCard.Name ?? rawCard.name ?? '未命名';
                        const cdesc = rawCard.Desc ?? rawCard.desc ?? '';
                        const ctype = Number(rawCard.Type ?? rawCard.type ?? 0x21);
                        const catk = Number(rawCard.Attack ?? rawCard.attack ?? 0);
                        const cdef = Number(rawCard.Defense ?? rawCard.defense ?? 0);
                        const lua = ci.LuaScript ?? ci.luaScript ?? '';
                        const matchedImg = imagesInProp.find(
                          (im: any) => Number(im.CardId ?? im.cardId) === cid
                        );
                        const imgB64 = String(matchedImg?.Base64Data ?? matchedImg?.base64Data ?? '').trim();
                        const imgSrc = !imgB64
                          ? ''
                          : imgB64.startsWith('data:')
                            ? imgB64
                            : imgB64.startsWith('/9j/')
                              ? `data:image/jpeg;base64,${imgB64}`
                              : imgB64.startsWith('UklGR')
                                ? `data:image/webp;base64,${imgB64}`
                                : imgB64.startsWith('R0lGOD')
                                  ? `data:image/gif;base64,${imgB64}`
                                  : `data:image/png;base64,${imgB64}`;
                        const ft = resolveCardFrameTheme(ctype);

                        return (
                          <div key={`${cid}-${idx}`} className="rounded-lg bg-background border border-border p-3 space-y-2">
                            <div className="flex items-start gap-3">
                              {imgSrc && (
                                <img
                                  src={imgSrc}
                                  alt={cname}
                                  className="w-14 h-14 rounded-md object-cover border border-border shrink-0"
                                />
                              )}
                              <div className="min-w-0 flex-1 space-y-1">
                                <div className="flex items-center justify-between gap-2">
                                  <span className="font-bold text-foreground flex items-center gap-1.5 truncate">
                                    <span className={`w-2.5 h-2.5 rounded-xs ${ft.dotColor}`} />
                                    {cname}
                                  </span>
                                  <span className="font-mono text-[11px] text-muted">#{cid}</span>
                                </div>
                                <div className="text-[11px] text-indigo-400 font-mono">
                                  {ft.kindLabel}
                                  {!ft.isSpell && !ft.isTrap ? ` · ATK ${formatStatDisplay(catk)} / DEF ${formatStatDisplay(cdef)}` : ''}
                                </div>
                                <div className="text-[11px] text-muted line-clamp-3 whitespace-pre-wrap">{cdesc}</div>
                              </div>
                            </div>
                            {lua && (
                              <details className="text-[11px]">
                                <summary className="text-emerald-400 cursor-pointer flex items-center gap-1">
                                  <Code2 className="w-3.5 h-3.5" /> 展开审阅配套 Lua 脚本 (c{cid}.lua)
                                </summary>
                                <pre className="mt-1.5 p-2.5 rounded-lg bg-[var(--console-bg)] border border-border text-foreground/90 font-mono text-[10.5px] max-h-44 overflow-auto">
                                  {lua}
                                </pre>
                              </details>
                            )}
                          </div>
                        );
                      })}
                    </div>
                  )}

                  {(cardsInProp.length > 6 || decksInProp.length > 0) && (
                    <div className="text-[11px] text-muted">
                      共包含卡片 {cardsInProp.length} 张 · 卡图 {imagesInProp.length} 张 · 主题卡组 {decksInProp.length} 套
                    </div>
                  )}

                  <div className="flex flex-wrap items-center justify-between gap-2 pt-1">
                    <div>
                      {stagedYpk && (
                        <Button size="sm" variant="secondary" onPress={() => openProposalYpkInspector(p.id, p.title)}>
                          <Eye className="w-3.5 h-3.5 text-indigo-400" /> 透视查看待审 .ypk 全部文件树与卡片画廊
                        </Button>
                      )}
                    </div>

                    {p.status === 'pending' && hasPerm(user, 'diy:review_proposal') && (
                      <div className="flex justify-end gap-2">
                        <Button size="sm" variant="danger-soft" onPress={() => reviewProposal(p.id, false)}>
                          驳回提案
                        </Button>
                        <Button size="sm" variant="primary" onPress={() => reviewProposal(p.id, true)}>
                          批准写入并热重载生效
                        </Button>
                      </div>
                    )}
                  </div>
                </Surface>
              );
            })}

            {proposalPage && proposals.length === 0 && (
              <div className="py-12 text-center text-muted">{proposalQuery.pendingOnly ? '暂无待审阅提案' : '暂无 DIY 提案'}</div>
            )}
          </div>
        </Card>
      )}

      {/* ==================== 工作面 3：随机盲盒池 & 六维卡查 ==================== */}
      {workspace === 'pool_catalog' && (
        <div className="space-y-4 animate-fade-in">
          <DeckSixDimRadarSection apiPrefix="/api/v1" chaosYdk={chaosPreview?.ydk} notify={notify} />

          <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
            <Card className="rounded-xl p-4 sm:p-5 space-y-3.5">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h2 className="text-sm font-bold flex items-center gap-2">
                  <Sparkles className="w-4 h-4 text-purple-400" /> 随机盲盒池 ({poolDecks.length} 套) & 混沌组卡试抽
                </h2>
                <Button size="sm" variant="secondary" onPress={runChaosPreview}>
                  试抽一套 40+15 混沌卡组
                </Button>
              </div>

              {chaosPreview && (
                <Surface variant="secondary" className="p-3.5 rounded-lg border border-border text-xs space-y-1.5">
                  <div className="font-semibold text-purple-400">
                    平衡配比结果：下级怪 {chaosPreview.breakdown.lowLevelMonsters} · 上级怪{' '}
                    {chaosPreview.breakdown.highLevelMonsters} · 魔法 {chaosPreview.breakdown.spells} · 陷阱{' '}
                    {chaosPreview.breakdown.traps} · 额外 {chaosPreview.extraCount}
                  </div>
                  <div className="text-[11px] text-muted line-clamp-2">
                    主卡组抽样：{chaosPreview.sampleMainCards.map((c: any) => c.name).join('、')}
                  </div>
                </Surface>
              )}

              <div className="max-h-60 overflow-y-auto space-y-1.5 text-xs pr-0.5">
                {poolDecks.map((d) => (
                  <Surface
                    key={d.id}
                    variant="secondary"
                    className="flex items-center justify-between px-3 py-2 rounded-lg border border-border"
                  >
                    <span className="truncate font-medium text-foreground">
                      {d.name}{' '}
                      {d.hasDiyCards && (
                        <Chip size="sm" variant="soft" color="accent" className="h-4 px-1.5 text-[9px] ml-1">
                          DIY
                        </Chip>
                      )}
                    </span>
                    <span className="text-muted font-mono shrink-0">
                      M:{d.mainCount} E:{d.extraCount} S:{d.sideCount}
                    </span>
                  </Surface>
                ))}
              </div>
            </Card>

            <Card className="rounded-xl p-4 sm:p-5 space-y-3.5">
              <form onSubmit={searchCards} className="flex gap-2">
                <SearchField
                  aria-label="检索卡库"
                  variant="secondary"
                  value={cardQuery}
                  onChange={setCardQuery}
                  className="flex-1"
                >
                  <SearchField.Group>
                    <SearchField.SearchIcon />
                    <SearchField.Input placeholder="输入卡密或卡名/效果关键字检索卡库..." className="text-xs" />
                    <SearchField.ClearButton />
                  </SearchField.Group>
                </SearchField>
                <Button type="submit" size="sm" variant="primary" className="shrink-0">
                  <Search className="w-3.5 h-3.5" /> 检索卡库
                </Button>
              </form>

              <div className="grid grid-cols-1 gap-2 max-h-64 overflow-y-auto pr-0.5">
                {cards.map((c) => (
                  <Surface key={c.id} variant="secondary" className="p-3 rounded-lg border border-border text-xs space-y-1">
                    <div className="flex items-center justify-between gap-2 font-semibold">
                      <span className="truncate text-foreground">
                        {c.name} <span className="text-muted font-mono">#{c.id}</span>
                      </span>
                      {c.isDiy && (
                        <Chip size="sm" variant="soft" color="accent" className="h-5 px-1.5 text-[10px] shrink-0">
                          DIY (ot=4)
                        </Chip>
                      )}
                    </div>
                    <div className="text-[11px] text-muted line-clamp-2">{c.desc}</div>
                  </Surface>
                ))}
                {cards.length === 0 && (
                  <div className="py-10 text-center text-xs text-muted">输入关键词点击「检索卡库」查看卡片数据</div>
                )}
              </div>
            </Card>
          </div>
        </div>
      )}
    </div>
  );
}
