import type {
  EditResult,
  PlanDefectOption,
  PlanFinish,
  PlanFurnitureItem,
  PlanLoadResult,
  PlanOpeningType,
  PlanOverlayDefaults,
  PlanPoint,
  PlanRasterCalibration,
  PlanRasterSettings,
  PlanSurfaceTexture,
  SnappedPoint,
} from '../plan/types';

export type ExportMode = 'legacy' | 'extended';

// web/LH.Web.Plan/SceneExporter.cs SceneExportResult.
export interface SceneExportResult {
  ok: boolean;
  error: string;
  json: string;
  warnings: string[];
  errors: string[];
}

// The [JSExport] methods of web/LH.Web.Interop/LhCoreExports.cs.
interface LhCoreExports {
  CoreVersion(): string;
  LoadPlan(lhsceneText: string): string;
  ExportScene(lhsceneText: string, mode: string): string;
  EditNew(): string;
  EditOpen(lhsceneText: string): string;
  EditPlan(): string;
  EditNewWallSize(): string;
  EditSetNewWallSize(thicknessMm: number, heightMm: number): string;
  EditSnapDrawPoint(x: number, y: number, hasAnchor: boolean, anchorX: number, anchorY: number, modifiers: number, snapRadius: number): string;
  EditAddWall(startX: number, startY: number, endX: number, endY: number): string;
  EditSelect(wallIndex: number): string;
  EditDeleteSelected(): string;
  EditBeginDrag(vertexId: number): string;
  EditDrag(x: number, y: number, modifiers: number, snapRadius: number): string;
  EditEndDrag(): string;
  EditSetLength(millimetres: number, keepsStartFixed: boolean): string;
  EditSetHeight(height: number): string;
  EditSetThickness(thickness: number): string;
  EditSetWallTexture(code: string): string;
  EditSurfaceTextures(): string;
  EditFinishes(): string;
  EditSave(): string;
  EditSplitWall(wallIndex: number, x: number, y: number): string;
  EditFurnitureItems(): string;
  EditFurnitureDefects(itemCode: string): string;
  EditSetFurnitureDefect(itemCode: string, materialCode: string, selected: boolean): string;
  EditSetPendingFurnitureLocation(itemCode: string, location: string): string;
  EditBeginFurniturePlacement(itemCode: string, location: string): string;
  EditPreviewFurniture(x: number, y: number): string;
  EditCommitFurniture(): string;
  EditCancelFurniturePlacement(): string;
  EditFurnitureAt(x: number, y: number): string;
  EditSelectFurniture(index: number): string;
  EditBeginFurnitureMove(index: number, x: number, y: number): string;
  EditMoveFurniture(x: number, y: number): string;
  EditEndFurnitureMove(): string;
  EditRotateFurniture(direction: number): string;
  EditSetFurnitureLocation(location: string): string;
  EditDeleteSelectedFurniture(): string;
  EditRoomTypes(): string;
  EditRoomAt(x: number, y: number): string;
  EditSnapRoomPoint(x: number, y: number, hasAnchor: boolean, anchorX: number, anchorY: number, draftJson: string, modifiers: number, snapRadius: number): string;
  EditAddRoom(pointsJson: string): string;
  EditSelectRoom(roomIndex: number): string;
  EditBeginRoomDrag(roomIndex: number, x: number, y: number, modifiers: number): string;
  EditDragRoom(x: number, y: number, modifiers: number): string;
  EditBeginRoomVertexDrag(vertexIndex: number): string;
  EditDragRoomVertex(x: number, y: number, modifiers: number, snapRadius: number): string;
  EditEndRoomDrag(): string;
  EditSetRoomMetadata(name: string, roomCode: string, nativeCode: string, floorTextureCode: string, ceilingTextureCode: string): string;
  EditSetRoomType(typeKey: string): string;
  EditSetRoomBaseboardMode(mode: number): string;
  EditDeleteSelectedRoom(): string;
  EditStraightenWalls(): string;
  EditCadOpen(bytes: Uint8Array, extension: string): string;
  EditCadImport(cadUnitToWorldScale: number, layersJson: string): string;
  EditCadClose(): string;
  EditSolveOverlay(pixelWidth: number, pixelHeight: number, ax: number, ay: number, bx: number, by: number, realDistanceMm: number, manualRotationDeg: number): string;
  EditOverlayDefaults(): string;
  EditRecognizeWalls(gray: Uint8Array, width: number, height: number, requestJson: string): string;
  EditApplyRecognizedWalls(createRooms: boolean): string;
  EditAutoCreateRooms(): string;
  EditCloseRecognizedWalls(): string;
  EditRasterDefaults(): string;
  EditExportRecognitionSample(name: string, note: string): string;
  EditRoomWallRows(): string;
  EditSetRoomWall(wallIndex: number, inRoom: boolean): string;
  EditFindRoomPerimeterWalls(): string;
  EditUseAutomaticRoomWalls(): string;
  EditSetRoomWallBaseboard(wallIndex: number, hasBaseboard: boolean): string;
  EditOpeningTypes(): string;
  EditSelectOpening(wallIndex: number, openingIndex: number): string;
  EditAddOpening(type: string, typeKey: string): string;
  EditDeleteSelectedOpening(): string;
  EditSetOpeningWidth(millimetres: number): string;
  EditSetOpeningHeight(millimetres: number): string;
  EditSetOpeningDepth(millimetres: number): string;
  EditSetOpeningBottomOffset(millimetres: number): string;
  EditSetOpeningModel(typeKey: string): string;
  EditFlipOpening(): string;
  EditBeginOpeningDrag(wallIndex: number, openingIndex: number): string;
  EditDragOpening(x: number, y: number): string;
  EditEndOpeningDrag(): string;
}

// Modifier bits the core reads (EditApi): Alt grid, Shift axis lock, Ctrl vertex snap, as in the editor.
export function modifierBits(event: { altKey: boolean; shiftKey: boolean; ctrlKey: boolean }): number {
  return (event.altKey ? 1 : 0) | (event.shiftKey ? 2 : 0) | (event.ctrlKey ? 4 : 0);
}

// The editing commands on the one document the page edits. Each returns the plan to draw, or ok: false.
export interface LhEditor {
  newDocument(): EditResult;
  open(lhsceneText: string): EditResult;
  plan(): EditResult;
  // The thickness and height (mm) walls drawn from now on get.
  newWallSize(): EditResult;
  setNewWallSize(thicknessMm: number, heightMm: number): EditResult;
  // Where a wall drawing click lands and what it snapped to; snapRadius is the snap reach in plan units.
  snapDrawPoint(point: PlanPoint, anchor: PlanPoint | null, modifiers: number, snapRadius: number): SnappedPoint;
  addWall(start: PlanPoint, end: PlanPoint): EditResult;
  select(wallIndex: number): EditResult;
  deleteSelected(): EditResult;
  beginDrag(vertexId: number): EditResult;
  // Moves the dragged handle; snapRadius (plan units) snaps it without modifier keys as wall drawing does, and the
  // result's snap says to what.
  drag(point: PlanPoint, modifiers: number, snapRadius: number): EditResult;
  endDrag(): EditResult;
  setLength(millimetres: number, keepsStartFixed: boolean): EditResult;
  setHeight(height: number): EditResult;
  setThickness(thickness: number): EditResult;
  setWallTexture(code: string): EditResult;
  surfaceTextures(): PlanSurfaceTexture[];
  // Ceilings, baseboards, threshold stones and door sills, and wall finishes for the 3D view.
  finishes(): PlanFinish[];
  save(): EditResult;
  splitWall(wallIndex: number, point: PlanPoint): EditResult;
  furnitureItems(): PlanFurnitureItem[];
  // itemCode '' means the selected piece.
  furnitureDefects(itemCode: string): PlanDefectOption[];
  setFurnitureDefect(itemCode: string, materialCode: string, selected: boolean): EditResult;
  setPendingFurnitureLocation(itemCode: string, location: string): EditResult;
  beginFurniturePlacement(itemCode: string, location: string): EditResult;
  previewFurniture(point: PlanPoint): EditResult;
  commitFurniture(): EditResult;
  cancelFurniturePlacement(): EditResult;
  furnitureAt(point: PlanPoint): number;
  selectFurniture(index: number): EditResult;
  beginFurnitureMove(index: number, point: PlanPoint): EditResult;
  moveFurniture(point: PlanPoint): EditResult;
  endFurnitureMove(): EditResult;
  rotateFurniture(direction: number): EditResult;
  setFurnitureLocation(location: string): EditResult;
  deleteSelectedFurniture(): EditResult;
  roomTypes(): string[];
  roomAt(point: PlanPoint): number;
  // Where a room drawing click lands and what it snapped to, as wall drawing snaps; snapRadius in plan units.
  snapRoomPoint(point: PlanPoint, anchor: PlanPoint | null, draft: PlanPoint[], modifiers: number, snapRadius: number): SnappedPoint;
  addRoom(points: PlanPoint[]): EditResult;
  selectRoom(roomIndex: number): EditResult;
  beginRoomDrag(roomIndex: number, start: PlanPoint, modifiers: number): EditResult;
  dragRoom(point: PlanPoint, modifiers: number): EditResult;
  beginRoomVertexDrag(vertexIndex: number): EditResult;
  dragRoomVertex(point: PlanPoint, modifiers: number, snapRadius: number): EditResult;
  endRoomDrag(): EditResult;
  setRoomMetadata(name: string, roomCode: string, nativeCode: string, floorTextureCode: string, ceilingTextureCode: string): EditResult;
  setRoomType(typeKey: string): EditResult;
  setRoomBaseboardMode(mode: number): EditResult;
  deleteSelectedRoom(): EditResult;
  // DWG/DXF import: cadOpen reads the drawing (extension ".dwg" or ".dxf") and lists its layers; cadImport replaces
  // the walls and rooms with the ticked layers' lines; cadClose lets the drawing go.
  cadOpen(bytes: Uint8Array, extension: string): EditResult;
  cadImport(cadUnitToWorldScale: number, layers: string[]): EditResult;
  cadClose(): void;
  // The drawing overlay stays on the page; the core only solves its two-point calibration (pixels from the top left).
  solveOverlay(pixelWidth: number, pixelHeight: number, a: PlanPoint, b: PlanPoint, realDistanceMm: number, manualRotationDeg: number): EditResult;
  overlayDefaults(): PlanOverlayDefaults;
  // Wall recognition from the calibrated drawing picture: recognizeWalls previews walls from the picture's
  // luminance (width x height, possibly scaled down from the calibrated size); applyRecognizedWalls replaces the
  // walls and rooms with them, with createRooms also adding the rooms they close off; closeRecognizedWalls drops
  // the preview.
  recognizeWalls(gray: Uint8Array, width: number, height: number, calibration: PlanRasterCalibration, settings: PlanRasterSettings): EditResult;
  applyRecognizedWalls(createRooms: boolean): EditResult;
  // Adds a room for every area the walls close off (door gaps up to 2.4 m count as closed) that has no room yet.
  autoCreateRooms(): EditResult;
  closeRecognizedWalls(): void;
  rasterDefaults(): PlanRasterSettings;
  // The last applied recognition with the document as it is now as the person's corrected answer, as
  // .lhsample.json text in text, for scoring the recognition (web/LH.Web.Bench).
  exportRecognitionSample(name: string, note: string): EditResult;
  // Turns walls within a degree of an axis onto it; message says what changed.
  straightenWalls(): EditResult;
  // The selected room's wall list; every change below returns the rows again.
  roomWallRows(): EditResult;
  setRoomWall(wallIndex: number, inRoom: boolean): EditResult;
  findRoomPerimeterWalls(): EditResult;
  useAutomaticRoomWalls(): EditResult;
  setRoomWallBaseboard(wallIndex: number, hasBaseboard: boolean): EditResult;
  openingTypes(): PlanOpeningType[];
  selectOpening(wallIndex: number, openingIndex: number): EditResult;
  addOpening(type: 'Door' | 'Window', typeKey: string): EditResult;
  deleteSelectedOpening(): EditResult;
  setOpeningWidth(millimetres: number): EditResult;
  setOpeningHeight(millimetres: number): EditResult;
  setOpeningDepth(millimetres: number): EditResult;
  setOpeningBottomOffset(millimetres: number): EditResult;
  setOpeningModel(typeKey: string): EditResult;
  flipOpening(): EditResult;
  beginOpeningDrag(wallIndex: number, openingIndex: number): EditResult;
  dragOpening(point: PlanPoint): EditResult;
  endOpeningDrag(): EditResult;
}

interface DotnetRuntime {
  getConfig(): { mainAssemblyName: string };
  getAssemblyExports(assemblyName: string): Promise<{ LH: { Web: { Interop: { LhCoreExports: LhCoreExports } } } }>;
}

export interface LhCore {
  version: string;
  loadPlan(lhsceneText: string): PlanLoadResult;
  exportScene(lhsceneText: string, mode: ExportMode): SceneExportResult;
  editor: LhEditor;
}

let corePromise: Promise<LhCore> | null = null;

// Starts the .NET runtime once; later calls share it. The runtime lives in public/lhcore (npm run build:core).
export function loadCore(): Promise<LhCore> {
  corePromise ??= startCore();
  return corePromise;
}

async function startCore(): Promise<LhCore> {
  const url = new URL('lhcore/_framework/dotnet.js', document.baseURI).href;
  const module = (await import(/* @vite-ignore */ url)) as { dotnet: { create(): Promise<DotnetRuntime> } };
  const runtime = await module.dotnet.create();
  const exports = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  const core = exports.LH.Web.Interop.LhCoreExports;
  return {
    version: core.CoreVersion(),
    loadPlan: (lhsceneText) => JSON.parse(core.LoadPlan(lhsceneText)) as PlanLoadResult,
    exportScene: (lhsceneText, mode) => JSON.parse(core.ExportScene(lhsceneText, mode)) as SceneExportResult,
    editor: createEditor(core),
  };
}

function createEditor(core: LhCoreExports): LhEditor {
  const parse = (json: string) => JSON.parse(json) as EditResult;
  return {
    newDocument: () => parse(core.EditNew()),
    open: (text) => parse(core.EditOpen(text)),
    plan: () => parse(core.EditPlan()),
    newWallSize: () => parse(core.EditNewWallSize()),
    setNewWallSize: (thicknessMm, heightMm) => parse(core.EditSetNewWallSize(thicknessMm, heightMm)),
    snapDrawPoint: (point, anchor, modifiers, snapRadius) => {
      const result = parse(core.EditSnapDrawPoint(point.x, point.y, anchor !== null, anchor?.x ?? 0, anchor?.y ?? 0, modifiers, snapRadius));
      return { point: result.point ?? point, snap: result.snap ?? { kind: 'None', guides: [] } };
    },
    addWall: (start, end) => parse(core.EditAddWall(start.x, start.y, end.x, end.y)),
    select: (wallIndex) => parse(core.EditSelect(wallIndex)),
    deleteSelected: () => parse(core.EditDeleteSelected()),
    beginDrag: (vertexId) => parse(core.EditBeginDrag(vertexId)),
    drag: (point, modifiers, snapRadius) => parse(core.EditDrag(point.x, point.y, modifiers, snapRadius)),
    endDrag: () => parse(core.EditEndDrag()),
    setLength: (millimetres, keepsStartFixed) => parse(core.EditSetLength(millimetres, keepsStartFixed)),
    setHeight: (height) => parse(core.EditSetHeight(height)),
    setThickness: (thickness) => parse(core.EditSetThickness(thickness)),
    setWallTexture: (code) => parse(core.EditSetWallTexture(code)),
    surfaceTextures: () => parse(core.EditSurfaceTextures()).surfaceTextures ?? [],
    // A page opened before the core gained EditFinishes keeps that older runtime until it is reloaded.
    finishes: () => {
      if (typeof core.EditFinishes !== 'function') {
        throw new Error('불러온 코어가 이 화면보다 오래되었습니다. 페이지를 새로 고치세요(코어를 다시 만들었다면 npm run build:core 뒤).');
      }

      const result = parse(core.EditFinishes());
      if (!result.ok) {
        throw new Error(result.error);
      }

      return result.finishes ?? [];
    },
    save: () => parse(core.EditSave()),
    splitWall: (wallIndex, point) => parse(core.EditSplitWall(wallIndex, point.x, point.y)),
    furnitureItems: () => parse(core.EditFurnitureItems()).furnitureItems ?? [],
    furnitureDefects: (itemCode) => parse(core.EditFurnitureDefects(itemCode)).defectOptions ?? [],
    setFurnitureDefect: (itemCode, materialCode, selected) => parse(core.EditSetFurnitureDefect(itemCode, materialCode, selected)),
    setPendingFurnitureLocation: (itemCode, location) => parse(core.EditSetPendingFurnitureLocation(itemCode, location)),
    beginFurniturePlacement: (itemCode, location) => parse(core.EditBeginFurniturePlacement(itemCode, location)),
    previewFurniture: (point) => parse(core.EditPreviewFurniture(point.x, point.y)),
    commitFurniture: () => parse(core.EditCommitFurniture()),
    cancelFurniturePlacement: () => parse(core.EditCancelFurniturePlacement()),
    furnitureAt: (point) => parse(core.EditFurnitureAt(point.x, point.y)).index,
    selectFurniture: (index) => parse(core.EditSelectFurniture(index)),
    beginFurnitureMove: (index, point) => parse(core.EditBeginFurnitureMove(index, point.x, point.y)),
    moveFurniture: (point) => parse(core.EditMoveFurniture(point.x, point.y)),
    endFurnitureMove: () => parse(core.EditEndFurnitureMove()),
    rotateFurniture: (direction) => parse(core.EditRotateFurniture(direction)),
    setFurnitureLocation: (location) => parse(core.EditSetFurnitureLocation(location)),
    deleteSelectedFurniture: () => parse(core.EditDeleteSelectedFurniture()),
    roomTypes: () => parse(core.EditRoomTypes()).roomTypes ?? [],
    roomAt: (point) => parse(core.EditRoomAt(point.x, point.y)).index,
    snapRoomPoint: (point, anchor, draft, modifiers, snapRadius) => {
      const result = parse(core.EditSnapRoomPoint(point.x, point.y, anchor !== null, anchor?.x ?? 0, anchor?.y ?? 0, flatPoints(draft), modifiers, snapRadius));
      return { point: result.point ?? point, snap: result.snap ?? { kind: 'None', guides: [] } };
    },
    addRoom: (points) => parse(core.EditAddRoom(flatPoints(points))),
    selectRoom: (roomIndex) => parse(core.EditSelectRoom(roomIndex)),
    beginRoomDrag: (roomIndex, start, modifiers) => parse(core.EditBeginRoomDrag(roomIndex, start.x, start.y, modifiers)),
    dragRoom: (point, modifiers) => parse(core.EditDragRoom(point.x, point.y, modifiers)),
    beginRoomVertexDrag: (vertexIndex) => parse(core.EditBeginRoomVertexDrag(vertexIndex)),
    dragRoomVertex: (point, modifiers, snapRadius) => parse(core.EditDragRoomVertex(point.x, point.y, modifiers, snapRadius)),
    endRoomDrag: () => parse(core.EditEndRoomDrag()),
    setRoomMetadata: (name, roomCode, nativeCode, floor, ceiling) => parse(core.EditSetRoomMetadata(name, roomCode, nativeCode, floor, ceiling)),
    setRoomType: (typeKey) => parse(core.EditSetRoomType(typeKey)),
    setRoomBaseboardMode: (mode) => parse(core.EditSetRoomBaseboardMode(mode)),
    deleteSelectedRoom: () => parse(core.EditDeleteSelectedRoom()),
    straightenWalls: () => parse(core.EditStraightenWalls()),
    cadOpen: (bytes, extension) => parse(core.EditCadOpen(bytes, extension)),
    cadImport: (scale, layers) => parse(core.EditCadImport(scale, JSON.stringify(layers))),
    cadClose: () => {
      core.EditCadClose();
    },
    solveOverlay: (width, height, a, b, distance, rotation) => parse(core.EditSolveOverlay(Math.round(width), Math.round(height), a.x, a.y, b.x, b.y, distance, rotation)),
    overlayDefaults: () =>
      parse(core.EditOverlayDefaults()).overlayDefaults ?? { opacity: 0.18, realDistanceMeters: 3, fineRotationLimitDegrees: 5, pdfLongestSidePixels: 2048 },
    recognizeWalls: (gray, width, height, calibration, settings) =>
      parse(core.EditRecognizeWalls(gray, width, height, JSON.stringify({ ...settings, ...calibration }))),
    applyRecognizedWalls: (createRooms) => parse(core.EditApplyRecognizedWalls(createRooms)),
    autoCreateRooms: () => parse(core.EditAutoCreateRooms()),
    closeRecognizedWalls: () => {
      core.EditCloseRecognizedWalls();
    },
    rasterDefaults: () =>
      parse(core.EditRasterDefaults()).rasterDefaults ?? { darkThreshold: 50, minThicknessMm: 80, maxThicknessMm: 600, minLengthMm: 150, bridgeGaps: true, maxGapMm: 4000, placeOpenings: true },
    exportRecognitionSample: (name, note) => parse(core.EditExportRecognitionSample(name, note)),
    roomWallRows: () => parse(core.EditRoomWallRows()),
    setRoomWall: (wallIndex, inRoom) => parse(core.EditSetRoomWall(wallIndex, inRoom)),
    findRoomPerimeterWalls: () => parse(core.EditFindRoomPerimeterWalls()),
    useAutomaticRoomWalls: () => parse(core.EditUseAutomaticRoomWalls()),
    setRoomWallBaseboard: (wallIndex, hasBaseboard) => parse(core.EditSetRoomWallBaseboard(wallIndex, hasBaseboard)),
    openingTypes: () => parse(core.EditOpeningTypes()).openingTypes ?? [],
    selectOpening: (wallIndex, openingIndex) => parse(core.EditSelectOpening(wallIndex, openingIndex)),
    addOpening: (type, typeKey) => parse(core.EditAddOpening(type, typeKey)),
    deleteSelectedOpening: () => parse(core.EditDeleteSelectedOpening()),
    setOpeningWidth: (millimetres) => parse(core.EditSetOpeningWidth(millimetres)),
    setOpeningHeight: (millimetres) => parse(core.EditSetOpeningHeight(millimetres)),
    setOpeningDepth: (millimetres) => parse(core.EditSetOpeningDepth(millimetres)),
    setOpeningBottomOffset: (millimetres) => parse(core.EditSetOpeningBottomOffset(millimetres)),
    setOpeningModel: (typeKey) => parse(core.EditSetOpeningModel(typeKey)),
    flipOpening: () => parse(core.EditFlipOpening()),
    beginOpeningDrag: (wallIndex, openingIndex) => parse(core.EditBeginOpeningDrag(wallIndex, openingIndex)),
    dragOpening: (point) => parse(core.EditDragOpening(point.x, point.y)),
    endOpeningDrag: () => parse(core.EditEndOpeningDrag()),
  };
}

// Points as the core reads them: [x0, y0, x1, y1, ...].
function flatPoints(points: PlanPoint[]): string {
  return JSON.stringify(points.flatMap((point) => [point.x, point.y]));
}
