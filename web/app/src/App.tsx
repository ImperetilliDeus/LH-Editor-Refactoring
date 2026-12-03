import { Suspense, lazy, useEffect, useMemo, useRef, useState } from 'react';
import { loadCore, type ExportMode, type LhCore, type LhEditor } from './core/lhCore';
import { ErrorBoundary } from './ErrorBoundary';
import { PlanCanvas, type EditTool } from './plan/PlanCanvas';

// three.js is a separate download, fetched the first time the 3D view opens.
const View3D = lazy(() => import('./plan/View3D').then((module) => ({ default: module.View3D })));
import { FurnitureMenu, FurniturePanel } from './plan/FurniturePanel';
import { OpeningPanel } from './plan/OpeningPanel';
import { OverlayCalibrationDialog, type OverlayCalibration } from './overlay/OverlayCalibrationDialog';
import { OverlayPanel } from './overlay/OverlayPanel';
import { WallRecognitionDialog } from './overlay/WallRecognitionDialog';
import type { PictureLuminance } from './overlay/wallRecognition';
import { isPdf, loadImage, openPdf, renderPdfPage, type OverlayPicture, type OverlaySource } from './overlay/overlaySource';
import { CadImportDialog } from './plan/CadImportDialog';
import { RoomPanel } from './plan/RoomPanel';
import type { RoomWallTab } from './plan/RoomWallList';
import { NewWallPanel } from './plan/NewWallPanel';
import { WallPanel, type OpeningKind } from './plan/WallPanel';
import type {
  EditResult,
  FloorPlan,
  PlanCadLayer,
  PlanFurnitureItem,
  PlanOpeningType,
  PlanOverlayDefaults,
  PlanOverlaySolution,
  PlanRasterSettings,
  PlanSurfaceTexture,
} from './plan/types';

type CoreState = { status: 'loading' } | { status: 'ready'; core: LhCore } | { status: 'failed'; message: string };

const PanelWidthKey = 'lh.sidePanelWidth';
const MinPanelWidth = 200;
const MaxPanelWidth = 600;
// The plan always keeps at least this much room when the panel is widened.
const MinPlanWidth = 240;

// The 3D view with the room finishes made from the document as it is now. Inside the 3D error boundary, so a
// failure here leaves the plan usable.
function Plan3D({ editor, plan, textures }: { editor: LhEditor; plan: FloorPlan; textures: PlanSurfaceTexture[] }) {
  const finishes = useMemo(() => editor.finishes(), [editor, plan]);
  return <View3D plan={plan} textures={textures} finishes={finishes} />;
}

function clampPanelWidth(width: number): number {
  const max = Math.max(MinPanelWidth, Math.min(MaxPanelWidth, window.innerWidth - MinPlanWidth));
  return Math.round(Math.min(Math.max(width, MinPanelWidth), max));
}

function readPanelWidth(): number {
  try {
    const stored = Number(window.localStorage.getItem(PanelWidthKey));
    return clampPanelWidth(Number.isFinite(stored) && stored > 0 ? stored : 240);
  } catch {
    return 240;
  }
}

// The editor writes .lhscene files as UTF-8 with a byte order mark.
const ByteOrderMark = '﻿';

// The drawing picture under the plan. It lives only in the page; like the editor, the document does not keep it.
interface OverlayState {
  source: OverlaySource;
  picture: OverlayPicture;
  calibration: OverlayCalibration;
  // Null until the scale is applied.
  solution: PlanOverlaySolution | null;
  opacity: number;
  visible: boolean;
}

const FallbackOverlayDefaults: PlanOverlayDefaults = { opacity: 0.18, realDistanceMeters: 3, fineRotationLimitDegrees: 5, pdfLongestSidePixels: 2048 };

const DiscardQuestion = '저장하지 않은 변경이 있습니다. 버리고 계속할까요?';

export function App() {
  const [coreState, setCoreState] = useState<CoreState>({ status: 'loading' });
  const [plan, setPlan] = useState<FloorPlan | null>(null);
  const [fileName, setFileName] = useState('');
  const [error, setError] = useState('');
  const [messages, setMessages] = useState<string[]>([]);
  const [tool, setTool] = useState<EditTool>('select');
  // The 3D view in place of the plan; the plan stays mounted underneath so its zoom and drawing state survive.
  const [showing3D, setShowing3D] = useState(false);
  const [fitKey, setFitKey] = useState(0);
  const [openingTypes, setOpeningTypes] = useState<PlanOpeningType[]>([]);
  const [roomTypes, setRoomTypes] = useState<string[]>([]);
  const [furnitureItems, setFurnitureItems] = useState<PlanFurnitureItem[]>([]);
  const [surfaceTextures, setSurfaceTextures] = useState<PlanSurfaceTexture[]>([]);
  // The DWG/DXF drawing waiting in the import dialog, or null.
  const [cadImport, setCadImport] = useState<{ fileName: string; layers: PlanCadLayer[]; scale: number; error: string } | null>(null);
  const [overlay, setOverlay] = useState<OverlayState | null>(null);
  const [calibratingOverlay, setCalibratingOverlay] = useState(false);
  // The wall recognition dialog: open with the settings it starts from, and why the last apply was refused.
  const [wallRecognition, setWallRecognition] = useState<{ settings: PlanRasterSettings; error: string } | null>(null);
  const [overlayError, setOverlayError] = useState('');
  const [overlayDefaults, setOverlayDefaults] = useState<PlanOverlayDefaults>(FallbackOverlayDefaults);
  // The drawing picture the last applied wall recognition came from, for naming its evaluation sample.
  const recognizedPictureName = useRef('');
  const [menuCode, setMenuCode] = useState('');
  const [placingCode, setPlacingCode] = useState('');
  const [panelWidth, setPanelWidth] = useState(readPanelWidth);
  const [roomWallTab, setRoomWallTab] = useState<RoomWallTab>('walls');
  const [pickingRoomWalls, setPickingRoomWalls] = useState(false);
  const [hoveredWall, setHoveredWall] = useState(-1);
  const [newOpeningKeys, setNewOpeningKeys] = useState<Record<OpeningKind, string>>({ Door: '', Window: '' });

  const core = coreState.status === 'ready' ? coreState.core : null;
  const editor = core && plan ? core.editor : null;

  // The text the document had when it was last opened, started or saved; null when it was never saved (an import).
  const savedText = useRef<string | null>(null);

  // The document's save text is compared only when work could be lost, so no command has to report a change.
  const hasUnsavedChanges = (): boolean => {
    if (!core || !plan) {
      return false;
    }

    const result = core.editor.save();
    return !result.ok || result.text !== savedText.current;
  };

  const markSaved = () => {
    const result = core?.editor.save();
    savedText.current = result && result.ok ? result.text : null;
  };

  const confirmDiscard = () => !hasUnsavedChanges() || window.confirm(DiscardQuestion);

  // Closing or reloading the tab with unsaved changes asks first.
  useEffect(() => {
    const handleBeforeUnload = (event: BeforeUnloadEvent) => {
      if (hasUnsavedChanges()) {
        event.preventDefault();
        event.returnValue = '';
      }
    };
    window.addEventListener('beforeunload', handleBeforeUnload);
    return () => window.removeEventListener('beforeunload', handleBeforeUnload);
  });

  // An error thrown in a handler shows in the panel instead of going by unnoticed in the console.
  useEffect(() => {
    const handleError = (event: ErrorEvent) => setError(`오류가 났습니다: ${event.message}`);
    const handleRejection = (event: PromiseRejectionEvent) => setError(`오류가 났습니다: ${String(event.reason)}`);
    window.addEventListener('error', handleError);
    window.addEventListener('unhandledrejection', handleRejection);
    return () => {
      window.removeEventListener('error', handleError);
      window.removeEventListener('unhandledrejection', handleRejection);
    };
  }, []);

  useEffect(() => {
    loadCore()
      .then((loaded) => {
        setCoreState({ status: 'ready', core: loaded });
        setOpeningTypes(loaded.editor.openingTypes());
        setRoomTypes(loaded.editor.roomTypes());
        setFurnitureItems(loaded.editor.furnitureItems());
        setSurfaceTextures(loaded.editor.surfaceTextures());
        setOverlayDefaults(loaded.editor.overlayDefaults());
      })
      .catch((reason: unknown) => setCoreState({ status: 'failed', message: String(reason) }));
  }, []);

  // A command's plan replaces the drawing; a refused command keeps it and shows why.
  const handleResult = (result: EditResult) => {
    if (result.ok) {
      setError('');
      if (result.plan) {
        setPlan(result.plan);
      }
    } else {
      setError(result.error);
    }
  };

  // Picking walls ends with the room selection or another tool.
  const selectedRoomIndex = plan ? plan.selectedRoom : -1;
  useEffect(() => {
    setPickingRoomWalls(false);
    setHoveredWall(-1);
  }, [selectedRoomIndex, tool]);

  // Delete removes the selected door or window, or else the selected wall; Alt alone would otherwise move the focus
  // to the browser menu.
  useEffect(() => {
    const handleKey = (event: KeyboardEvent) => {
      if (event.key === 'Alt') {
        event.preventDefault();
      }

      const target = event.target as HTMLElement | null;
      if (target && (target.tagName === 'INPUT' || target.tagName === 'SELECT' || target.tagName === 'TEXTAREA')) {
        return;
      }

      // Q and E turn the piece being placed or the selected piece by the tool's step.
      if ((event.key === 'q' || event.key === 'Q' || event.key === 'e' || event.key === 'E') && editor && plan && (placingCode !== '' || plan.selectedFurniture >= 0)) {
        handleResult(editor.rotateFurniture(event.key === 'q' || event.key === 'Q' ? -1 : 1));
        return;
      }

      if (event.key === 'Delete' && editor && plan && plan.selectedFurniture >= 0) {
        handleResult(editor.deleteSelectedFurniture());
      } else if (event.key === 'Delete' && editor && plan && plan.selectedRoom >= 0) {
        handleResult(editor.deleteSelectedRoom());
      } else if (event.key === 'Delete' && editor && plan && plan.selectedWall >= 0) {
        handleResult(plan.selectedOpening >= 0 ? editor.deleteSelectedOpening() : editor.deleteSelected());
      }
    };
    window.addEventListener('keydown', handleKey);
    return () => window.removeEventListener('keydown', handleKey);
  });

  const handleFile = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file || !core || !confirmDiscard()) {
      return;
    }

    let text: string;
    try {
      text = await file.text();
    } catch (reason) {
      setError(`파일을 읽지 못했습니다: ${String(reason)}`);
      return;
    }

    const result = core.editor.open(text);
    setMessages([]);
    if (!result.ok) {
      setError(result.error);
      return;
    }

    markSaved();
    setFileName(file.name);
    setError('');
    setPlan(result.plan);
    setTool('select');
    setFitKey((key) => key + 1);
    // Opening a work file drops the drawing picture, as the editor's load does.
    clearOverlay();
  };

  // A DWG or DXF drawing is read once for its layers; the dialog then picks the scale and layers to import.
  const handleCadFile = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file || !core) {
      return;
    }

    const extension = file.name.includes('.') ? file.name.slice(file.name.lastIndexOf('.')) : '';
    let bytes: Uint8Array;
    try {
      bytes = new Uint8Array(await file.arrayBuffer());
    } catch (reason) {
      setError(`파일을 읽지 못했습니다: ${String(reason)}`);
      return;
    }

    const result = core.editor.cadOpen(bytes, extension);
    if (!result.ok) {
      setError(result.error);
      return;
    }

    setError('');
    setCadImport({ fileName: file.name, layers: result.cadLayers ?? [], scale: result.cadScale, error: '' });
  };

  // Without an open document the import starts a new one named after the drawing.
  const importCad = (scale: number, layers: string[]) => {
    if (!core || !cadImport) {
      return;
    }

    // The import replaces the walls and rooms, so unsaved ones are confirmed first. The imported document itself is
    // unsaved work until it is saved.
    if (plan && !confirmDiscard()) {
      return;
    }

    if (!plan) {
      const started = core.editor.newDocument();
      if (!started.ok) {
        setCadImport({ ...cadImport, error: started.error });
        return;
      }
    }

    const result = core.editor.cadImport(scale, layers);
    if (!result.ok) {
      setCadImport({ ...cadImport, error: [result.error, ...(result.warnings ?? [])].join(' ') });
      return;
    }

    savedText.current = null;
    if (!plan) {
      setFileName(`${cadImport.fileName.replace(/\.[^.]+$/, '')}.lhscene`);
    }

    setCadImport(null);
    clearOverlay();
    setError('');
    setPlan(result.plan);
    setTool('select');
    setFitKey((key) => key + 1);
    setMessages([result.message, ...(result.warnings ?? [])]);
  };

  // A picture or one PDF page is loaded, then the calibration dialog picks its scale. Without an open document a new
  // one is started, so the picture has a plan to lie under.
  const handleOverlayFile = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file || !core) {
      return;
    }

    let source: OverlaySource;
    let picture: OverlayPicture;
    try {
      if (isPdf(file)) {
        const document = await openPdf(file);
        picture = await renderPdfPage(document, 1, overlayDefaults.pdfLongestSidePixels);
        source = { kind: 'pdf', name: file.name, document, pageCount: document.numPages, page: 1 };
      } else {
        picture = await loadImage(file);
        source = { kind: 'image', name: file.name };
      }
    } catch (reason) {
      setError(`도면 그림을 읽지 못했습니다: ${String(reason)}`);
      return;
    }

    if (!plan) {
      startNewDocument();
    }

    clearOverlay();
    setError('');
    setOverlayError('');
    setOverlay({
      source,
      picture,
      calibration: { a: null, b: null, distanceMeters: overlayDefaults.realDistanceMeters, rotationDeg: 0 },
      solution: null,
      opacity: overlayDefaults.opacity,
      visible: true,
    });
    setCalibratingOverlay(true);
  };

  const solveOverlay = (state: OverlayState, calibration: OverlayCalibration): EditResult | null => {
    if (!core || !calibration.a || !calibration.b) {
      return null;
    }

    return core.editor.solveOverlay(state.picture.width, state.picture.height, calibration.a, calibration.b, calibration.distanceMeters * 1000, calibration.rotationDeg);
  };

  // Once applied, a changed distance or turn shows on the plan right away, as the editor's panel re-solves.
  const changeOverlayCalibration = (calibration: OverlayCalibration) => {
    if (!overlay) {
      return;
    }

    const result = overlay.solution ? solveOverlay(overlay, calibration) : null;
    setOverlay({ ...overlay, calibration, solution: result?.ok && result.overlay ? result.overlay : overlay.solution });
  };

  const applyOverlay = () => {
    if (!overlay) {
      return;
    }

    const result = solveOverlay(overlay, overlay.calibration);
    if (!result || !result.ok || !result.overlay) {
      setOverlayError(result?.error ?? '기준점 두 개를 찍으세요.');
      return;
    }

    setOverlayError('');
    setOverlay({ ...overlay, solution: result.overlay });
  };

  // Another page is drawn afresh, so its points and scale are picked again.
  const changeOverlayPage = async (page: number) => {
    if (!overlay || overlay.source.kind !== 'pdf') {
      return;
    }

    try {
      const picture = await renderPdfPage(overlay.source.document, page, overlayDefaults.pdfLongestSidePixels);
      setOverlay({
        ...overlay,
        source: { ...overlay.source, page },
        picture,
        calibration: { ...overlay.calibration, a: null, b: null },
        solution: null,
      });
    } catch (reason) {
      setOverlayError(`${page}쪽을 그리지 못했습니다: ${String(reason)}`);
    }
  };

  const cancelOverlayCalibration = () => {
    setCalibratingOverlay(false);
    setOverlayError('');
    if (overlay && !overlay.solution) {
      clearOverlay();
    }
  };

  // Recognition previews in the core; the overlay's calibration places the walls under the picture.
  const recognizeWalls = (luminance: PictureLuminance, settings: PlanRasterSettings): EditResult => {
    if (!core || !overlay || !overlay.solution || !overlay.calibration.a || !overlay.calibration.b) {
      return { ok: false, error: '도면 그림을 먼저 보정하세요.' } as EditResult;
    }

    const { a, b, distanceMeters, rotationDeg } = overlay.calibration;
    return core.editor.recognizeWalls(
      luminance.gray,
      luminance.width,
      luminance.height,
      {
        pixelWidth: Math.round(overlay.picture.width),
        pixelHeight: Math.round(overlay.picture.height),
        ax: a.x,
        ay: a.y,
        bx: b.x,
        by: b.y,
        realDistanceMm: distanceMeters * 1000,
        rotationDeg,
      },
      settings,
    );
  };

  // Like the DWG/DXF import, the recognised walls replace the walls and rooms; the picture stays to check them by.
  const applyRecognizedWalls = (createRooms: boolean) => {
    if (!core || !wallRecognition) {
      return;
    }

    if (plan && !confirmDiscard()) {
      return;
    }

    if (!plan) {
      const started = core.editor.newDocument();
      if (!started.ok) {
        setWallRecognition({ ...wallRecognition, error: started.error });
        return;
      }
    }

    const result = core.editor.applyRecognizedWalls(createRooms);
    if (!result.ok) {
      setWallRecognition({ ...wallRecognition, error: result.error });
      return;
    }

    savedText.current = null;
    recognizedPictureName.current = overlay?.source.name ?? '';
    setWallRecognition(null);
    setError('');
    setPlan(result.plan);
    setTool('select');
    setMessages([result.message, '결과를 고친 뒤 "평가 자료 내보내기"를 누르면 인식 정확도를 재는 자료로 쓸 수 있습니다.']);
  };

  // The last applied recognition and the plan as corrected now, as one file for scoring the recognition.
  const handleExportRecognitionSample = () => {
    if (!editor) {
      return;
    }

    const note = window.prompt('메모 (평형, 출처 등, 비워도 됩니다)', '');
    if (note === null) {
      return;
    }

    const name = recognizedPictureName.current || baseName();
    const result = editor.exportRecognitionSample(name, note);
    if (!result.ok) {
      setError(result.error);
      return;
    }

    const stamp = new Date().toISOString().replace(/[-:]/g, '').replace(/\..*$/, '');
    download(result.text, `${name.replace(/\.[^.]+$/, '')}-${stamp}.lhsample.json`, 'application/json');
    setMessages([result.message]);
  };

  const closeWallRecognition = () => {
    core?.editor.closeRecognizedWalls();
    setWallRecognition(null);
  };

  function clearOverlay() {
    core?.editor.closeRecognizedWalls();
    setWallRecognition(null);
    setOverlay((current) => {
      if (current?.source.kind === 'pdf') {
        void current.source.document.destroy();
      }

      return null;
    });
    setCalibratingOverlay(false);
  }

  const overlayView = useMemo(
    () => (overlay && overlay.solution && overlay.visible ? { picture: overlay.picture, solution: overlay.solution, opacity: overlay.opacity } : null),
    [overlay],
  );

  const cancelCad = () => {
    core?.editor.cadClose();
    setCadImport(null);
  };

  const startNewDocument = () => {
    if (!core) {
      return;
    }

    const result = core.editor.newDocument();
    markSaved();
    setFileName('새 문서.lhscene');
    setMessages([]);
    handleResult(result);
    setTool('draw');
    setFitKey((key) => key + 1);
  };

  const handleNew = () => {
    if (confirmDiscard()) {
      startNewDocument();
    }
  };

  // Dragging the panel's left edge sets its width; the width is remembered in this browser.
  const handleResizeStart = (event: React.PointerEvent<HTMLDivElement>) => {
    event.preventDefault();
    const target = event.currentTarget;
    target.setPointerCapture(event.pointerId);
    const startX = event.clientX;
    const startWidth = panelWidth;
    let width = startWidth;
    const move = (moveEvent: PointerEvent) => {
      width = clampPanelWidth(startWidth + startX - moveEvent.clientX);
      setPanelWidth(width);
    };
    const end = () => {
      target.removeEventListener('pointermove', move);
      target.removeEventListener('pointerup', end);
      target.removeEventListener('pointercancel', end);
      try {
        window.localStorage.setItem(PanelWidthKey, String(width));
      } catch {
        // Not remembered when storage is unavailable.
      }
    };
    target.addEventListener('pointermove', move);
    target.addEventListener('pointerup', end);
    target.addEventListener('pointercancel', end);
  };

  // Drawing and splitting are not selecting: the selected wall, opening or room, its highlight and its panel go away.
  const startTool = (next: EditTool) => {
    if (placingCode !== '' && editor) {
      handleResult(editor.cancelFurniturePlacement());
      setPlacingCode('');
    }

    if (next !== 'select' && editor && plan && (plan.selectedWall >= 0 || plan.selectedRoom >= 0 || plan.selectedFurniture >= 0)) {
      handleResult(editor.select(-1));
    }

    setTool(next);
  };

  const pickFurniture = (item: PlanFurnitureItem) => {
    if (!editor) {
      return;
    }

    setMenuCode(item.code);
    const result = editor.beginFurniturePlacement(item.code, item.location);
    handleResult(result);
    setPlacingCode(result.ok ? item.code : '');
  };

  // Straightening changes the document in place; the result says how much moved.
  const handleStraighten = () => {
    if (!editor) {
      return;
    }

    const result = editor.straightenWalls();
    handleResult(result);
    if (result.ok) {
      setMessages([result.message]);
    }
  };

  // Rooms for the closed areas; the rooms already there stay.
  const handleAutoRooms = () => {
    if (!editor) {
      return;
    }

    const result = editor.autoCreateRooms();
    handleResult(result);
    if (result.ok) {
      setMessages([result.message]);
    }
  };

  const baseName = () => fileName.replace(/\.[^.]+$/, '') || 'scene';

  const download = (text: string, name: string, type: string) => {
    const url = URL.createObjectURL(new Blob([text], { type }));
    const link = document.createElement('a');
    link.href = url;
    link.download = name;
    link.click();
    // Revoked after the click has handed the file over; some browsers drop a download revoked at once.
    window.setTimeout(() => URL.revokeObjectURL(url), 0);
  };

  // The text the editor would write after loading this document.
  const saveText = (): string | null => {
    if (!editor) {
      return null;
    }

    const result = editor.save();
    if (!result.ok) {
      setError(result.error);
      return null;
    }

    return result.text;
  };

  const handleSave = () => {
    const text = saveText();
    if (text !== null) {
      savedText.current = text;
      download(ByteOrderMark + text, `${baseName()}.lhscene`, 'application/json');
      setMessages([`${baseName()}.lhscene 파일로 저장했습니다.`]);
    }
  };

  // Same JSON the editor's export writes, made from the document as it is now.
  const handleExport = (mode: ExportMode) => {
    const text = saveText();
    if (text === null || !core) {
      return;
    }

    const result = core.exportScene(text, mode);
    const notes = [...result.warnings, ...result.errors];
    if (!result.ok) {
      setMessages([`내보내기 실패: ${result.error}`, ...notes]);
      return;
    }

    setMessages(notes.length > 0 ? notes : [`${mode} 형식으로 내보냈습니다.`]);
    download(result.json, `${baseName()}.${mode}.json`, 'application/json');
  };

  const openingCount = plan ? plan.walls.reduce((sum, wall) => sum + wall.openings.length, 0) : 0;
  const selectedWall = plan && plan.selectedWall >= 0 ? plan.walls[plan.selectedWall] : null;
  const selectedOpening = selectedWall && plan && plan.selectedOpening >= 0 ? selectedWall.openings[plan.selectedOpening] : null;
  const selectedRoom = plan && plan.selectedRoom >= 0 ? plan.rooms[plan.selectedRoom] : null;
  const selectedFurniture = plan && plan.selectedFurniture >= 0 ? (plan.furniture.find((piece) => piece.index === plan.selectedFurniture) ?? null) : null;

  return (
    <div className="app">
      <header className="toolbar">
        <h1>LH 웹 편집기</h1>
        <button type="button" className="export-button" disabled={!core} onClick={handleNew}>
          새 문서
        </button>
        <label className={`open-button${core ? '' : ' disabled'}`}>
          .lhscene 열기
          <input type="file" accept=".lhscene,.json" onChange={handleFile} disabled={!core} />
        </label>
        <label className={`open-button${core ? '' : ' disabled'}`}>
          도면 그림 불러오기
          <input type="file" accept=".png,.jpg,.jpeg,.pdf" onChange={handleOverlayFile} disabled={!core} />
        </label>
        <label className={`open-button${core ? '' : ' disabled'}`}>
          DWG/DXF 가져오기
          <input type="file" accept=".dwg,.dxf" onChange={handleCadFile} disabled={!core} />
        </label>
        <button type="button" className="export-button" disabled={!editor} onClick={handleSave}>
          저장
        </button>
        <button
          type="button"
          className="export-button"
          disabled={!editor}
          title="축에서 1° 안으로 기운 벽을 수평·수직으로 맞춥니다. 모바일 뷰어도 이런 벽을 곧게 세워 그립니다."
          onClick={handleStraighten}
        >
          벽 곧게 펴기
        </button>
        <button
          type="button"
          className="export-button"
          disabled={!editor}
          title="벽으로 닫힌 영역마다 방을 만듭니다. 2.4m 이하 문 자리는 닫힌 것으로 봅니다. 이미 방이 있는 영역은 건너뜁니다."
          onClick={handleAutoRooms}
        >
          방 자동 생성
        </button>
        <button
          type="button"
          className="export-button"
          disabled={!editor}
          title="마지막으로 적용한 벽 자동 인식 결과와, 사람이 고친 지금 평면도를 한 파일로 내려받습니다. 모은 파일로 인식 정확도를 잽니다(web/LH.Web.Bench)."
          onClick={handleExportRecognitionSample}
        >
          평가 자료 내보내기
        </button>
        <span className="toolbar-separator" />
        <div className="tool-group" role="group" aria-label="도구">
          <button type="button" className={`tool-button${tool === 'select' ? ' active' : ''}`} disabled={!editor} onClick={() => setTool('select')}>
            선택
          </button>
          <button type="button" className={`tool-button${tool === 'draw' ? ' active' : ''}`} disabled={!editor} onClick={() => startTool('draw')}>
            벽 그리기
          </button>
          <button type="button" className={`tool-button${tool === 'split' ? ' active' : ''}`} disabled={!editor} onClick={() => startTool('split')}>
            분할점
          </button>
          <button type="button" className={`tool-button${tool === 'room' ? ' active' : ''}`} disabled={!editor} onClick={() => startTool('room')}>
            방 그리기
          </button>
          <button type="button" className={`tool-button${tool === 'furniture' ? ' active' : ''}`} disabled={!editor} onClick={() => startTool('furniture')}>
            가구
          </button>
        </div>
        <button
          type="button"
          className={`tool-button${showing3D ? ' active' : ''}`}
          disabled={!plan}
          title="벽·문·창·바닥·가구를 모양만 3D로 봅니다. 편집은 평면도에서 합니다."
          onClick={() => setShowing3D(!showing3D)}
        >
          {showing3D ? '평면도' : '3D 보기'}
        </button>
        <span className="toolbar-separator" />
        <button type="button" className="export-button" disabled={!editor} onClick={() => handleExport('legacy')}>
          내보내기 (legacy)
        </button>
        <button type="button" className="export-button" disabled={!editor} onClick={() => handleExport('extended')}>
          내보내기 (extended)
        </button>
        <span className="core-status">
          {coreState.status === 'loading' && '코어 불러오는 중…'}
          {coreState.status === 'ready' && `코어 ${coreState.core.version}`}
          {coreState.status === 'failed' && `코어를 불러오지 못했습니다: ${coreState.message}`}
        </span>
      </header>
      <main className="workspace">
        {showing3D && plan && editor && (
          <ErrorBoundary
            fallback={(message) => (
              <div className="view-3d view-3d-error" role="alert">
                <p>3D 보기를 그리지 못했습니다: {message}</p>
                <p>평면도로 돌아가 계속 편집할 수 있습니다.</p>
              </div>
            )}
          >
            <Suspense fallback={<div className="view-3d">3D 보기를 불러오는 중…</div>}>
              <Plan3D editor={editor} plan={plan} textures={surfaceTextures} />
            </Suspense>
          </ErrorBoundary>
        )}
        <div className="plan-switch" style={{ display: showing3D && plan ? 'none' : 'contents' }}>
        <PlanCanvas
          plan={plan}
          editor={editor}
          tool={tool}
          fitKey={fitKey}
          placingFurniture={placingCode !== ''}
          roomWallTab={roomWallTab}
          roomWallPicking={pickingRoomWalls}
          hoveredWall={hoveredWall}
          overlay={overlayView}
          onResult={handleResult}
          onFurniturePlacementEnded={() => setPlacingCode('')}
        />
        </div>
        <div className="panel-resizer" role="separator" aria-orientation="vertical" aria-label="패널 폭 조절" onPointerDown={handleResizeStart} />
        <aside className="side-panel" style={{ width: panelWidth }}>
          {fileName && <h2>{fileName}</h2>}
          {error && <p className="error">{error}</p>}
          {messages.length > 0 && (
            <ul className="export-messages">
              {messages.map((message, index) => (
                <li key={index}>{message}</li>
              ))}
            </ul>
          )}
          {overlay && overlay.solution && (
            <OverlayPanel
              name={overlay.source.kind === 'pdf' ? `${overlay.source.name} · ${overlay.source.page}쪽` : overlay.source.name}
              opacity={overlay.opacity}
              visible={overlay.visible}
              onOpacity={(opacity) => setOverlay({ ...overlay, opacity })}
              onVisible={(visible) => setOverlay({ ...overlay, visible })}
              onRecalibrate={() => setCalibratingOverlay(true)}
              onRecognizeWalls={() => core && setWallRecognition({ settings: core.editor.rasterDefaults(), error: '' })}
              onClear={clearOverlay}
            />
          )}
          {editor && tool === 'furniture' && (
            <FurnitureMenu
              items={furnitureItems}
              editor={editor}
              menuCode={menuCode}
              placing={placingCode !== ''}
              onPick={pickFurniture}
              onResult={handleResult}
            />
          )}
          {editor && selectedFurniture && (
            <FurniturePanel key={`furniture/${plan?.selectedFurniture}`} piece={selectedFurniture} editor={editor} onResult={handleResult} />
          )}
          {editor && plan && selectedRoom && (
            <RoomPanel
              key={`room/${plan.selectedRoom}`}
              plan={plan}
              room={selectedRoom}
              editor={editor}
              roomTypes={roomTypes}
              surfaceTextures={surfaceTextures}
              wallTab={roomWallTab}
              pickingWalls={pickingRoomWalls}
              onWallTabChange={setRoomWallTab}
              onPickingWallsChange={setPickingRoomWalls}
              onHoverWall={setHoveredWall}
              onResult={handleResult}
            />
          )}
          {editor && selectedWall && selectedOpening && (
            <OpeningPanel
              key={`${plan?.selectedWall}/${plan?.selectedOpening}`}
              wall={selectedWall}
              opening={selectedOpening}
              editor={editor}
              openingTypes={openingTypes}
              onResult={handleResult}
            />
          )}
          {editor && tool === 'draw' && <NewWallPanel editor={editor} onError={setError} />}
          {editor && selectedWall && !selectedOpening && (
            <WallPanel
              key={`${plan?.selectedWall}`}
              wall={selectedWall}
              editor={editor}
              openingTypes={openingTypes}
              wallTextures={surfaceTextures.filter((texture) => texture.category === 'Wall')}
              newOpeningKeys={newOpeningKeys}
              onNewOpeningKeyChange={(kind, key) => setNewOpeningKeys((keys) => ({ ...keys, [kind]: key }))}
              onResult={handleResult}
            />
          )}
          {plan && (
            <>
              <dl className="summary">
                <dt>벽</dt>
                <dd>{plan.walls.length}</dd>
                <dt>문·창</dt>
                <dd>{openingCount}</dd>
                <dt>방</dt>
                <dd>{plan.rooms.length}</dd>
                <dt>가구</dt>
                <dd>{plan.furniture.length}</dd>
              </dl>
              {plan.warnings.length > 0 && (
                <ul className="warnings">
                  {plan.warnings.map((warning, index) => (
                    <li key={index}>{warning}</li>
                  ))}
                </ul>
              )}
              <ul className="legend">
                <li><span className="swatch wall" />벽</li>
                <li><span className="swatch door" />문</li>
                <li><span className="swatch window" />창</li>
                <li><span className="swatch room" />방</li>
                <li><span className="swatch furniture" />가구</li>
              </ul>
              <ul className="hint">
                {tool === 'draw' && (
                  <>
                    <li>클릭할 때마다 벽이 이어집니다. 첫 점을 다시 누르면 닫고 끝나며, 오른쪽 클릭이나 Esc로도 끝냅니다.</li>
                    <li>꼭짓점·벽·수평/수직·정렬에 저절로 붙습니다(주황 표시). Alt: 격자, Shift: 축 고정</li>
                    <li>시작점을 찍은 뒤 숫자를 치고 Enter를 누르면 그 길이(mm)로 그립니다.</li>
                  </>
                )}
                {tool === 'split' && (
                  <>
                    <li>벽을 클릭하면 그 위치에 분할점(빨간 손잡이)이 생겨 벽이 둘로 나뉩니다.</li>
                    <li>문·창 위에는 만들 수 없습니다. 분할점은 지울 수 없습니다(편집기와 같음).</li>
                  </>
                )}
                {tool === 'furniture' && (
                  <>
                    <li>오른쪽 목록에서 가구를 고르면 포인터를 따라다닙니다. 방 안의 빈 곳(초록)을 클릭해 놓습니다.</li>
                    <li>Q/E: 15° 회전, Esc나 오른쪽 클릭: 취소</li>
                  </>
                )}
                {tool === 'room' && (
                  <>
                    <li>클릭할 때마다 방의 꼭짓점이 늘어납니다. 첫 점 근처를 클릭하거나 Enter로 닫으면 방이 생깁니다.</li>
                    <li>오른쪽 클릭이나 Esc로 취소합니다. 수정키는 벽 그리기와 같습니다.</li>
                  </>
                )}
                {tool === 'select' && (
                  <>
                    <li>네모 손잡이를 끌어 끝점을 옮깁니다. 빨간 손잡이(분할점)는 벽 선을 따라서만 움직이고, 놓을 때 지나간 문·창은 옆 벽으로 넘어갑니다.</li>
                    <li>벽을 클릭해 선택하고 Delete로 지웁니다. 선택한 벽에 문·창을 추가할 수 있습니다.</li>
                    <li>문·창을 클릭해 선택하고, 끌어서 벽을 따라 옮깁니다. 짧은 선이 앞면 쪽입니다.</li>
                    <li>가구를 클릭해 선택하고 끌어서 옮깁니다. Q/E로 돌리고 Delete로 지웁니다.</li>
                    <li>방 안을 클릭해 선택하고 끌어서 옮깁니다. 선택한 방의 동그란 손잡이로 꼭짓점을 옮깁니다(Alt: 격자, Shift: 벽 면).</li>
                    <li>빈 곳을 끌어 이동, 휠로 확대·축소</li>
                  </>
                )}
              </ul>
            </>
          )}
        </aside>
      </main>
      {overlay && calibratingOverlay && (
        <OverlayCalibrationDialog
          picture={overlay.picture}
          source={overlay.source}
          calibration={overlay.calibration}
          rotationLimit={overlayDefaults.fineRotationLimitDegrees}
          applied={overlay.solution !== null}
          error={overlayError}
          onChange={changeOverlayCalibration}
          onPage={(page) => void changeOverlayPage(page)}
          onApply={applyOverlay}
          onDone={() => setCalibratingOverlay(false)}
          onCancel={cancelOverlayCalibration}
        />
      )}
      {overlay && overlay.solution && wallRecognition && (
        <WallRecognitionDialog
          picture={overlay.picture}
          name={overlay.source.kind === 'pdf' ? `${overlay.source.name} · ${overlay.source.page}쪽` : overlay.source.name}
          initialSettings={wallRecognition.settings}
          error={wallRecognition.error}
          onRecognize={recognizeWalls}
          onApply={applyRecognizedWalls}
          onCancel={closeWallRecognition}
        />
      )}
      {cadImport && (
        <CadImportDialog
          fileName={cadImport.fileName}
          layers={cadImport.layers}
          scale={cadImport.scale}
          error={cadImport.error}
          onImport={importCad}
          onCancel={cancelCad}
        />
      )}
    </div>
  );
}
