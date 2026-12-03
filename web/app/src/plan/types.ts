// Mirrors web/LH.Web.Plan/FloorPlan.cs (camelCase JSON). Plan x is world X, plan y is world Z.

export interface PlanPoint {
  x: number;
  y: number;
}

export interface PlanSegment {
  start: PlanPoint;
  end: PlanPoint;
  isOpeningSpan: boolean;
  openingIndex: number;
}

export interface PlanOpening {
  type: 'Door' | 'Window';
  typeKey: string;
  centerDistance: number;
  width: number;
  height: number;
  depth: number;
  bottomY: number;
  center: PlanPoint;
  // "Auto", "Normal" or "Flipped".
  facingMode: string;
  // Whether the front shows flipped, and the unit direction it faces.
  isFlipped: boolean;
  front: PlanPoint;
  // The catalog model: GLB path (empty without one), the prefab root's Unity world matrix (column by column) and,
  // for parametric models, each part's pose.
  model: string;
  modelMatrix: number[];
  modelParts: PlanModelPart[];
}

// A part of a parametric door or window model (EditApi PlanModelPart), local to the prefab root in Unity space:
// source is the model node it shows; rotation is a quaternion (x, y, z, w).
export interface PlanModelPart {
  name: string;
  source: string;
  active: boolean;
  position: { x: number; y: number; z: number };
  rotation: number[];
  scale: { x: number; y: number; z: number };
  // The profile's paint for this part, or null to keep the model's own.
  material: PlanPartMaterial | null;
}

// A door or window part's paint (EditApi PlanPartMaterial): colour (r, g, b, a) in sRGB, metallic and smoothness
// as Unity's Lit material takes them, and whether it is see-through.
export interface PlanPartMaterial {
  name: string;
  color: number[];
  metallic: number;
  smoothness: number;
  transparent: boolean;
}

export interface PlanWall {
  id: string;
  name: string;
  thickness: number;
  height: number;
  // World Y of the wall bottom.
  bottomY: number;
  // Flat length in Unity units (mm / 100).
  length: number;
  textureCode: string;
  segments: PlanSegment[];
  openings: PlanOpening[];
}

export interface PlanRoom {
  name: string;
  roomTypeKey: string;
  roomCode: string;
  nativeCode: string;
  floorTextureCode: string;
  ceilingTextureCode: string;
  isManual: boolean;
  // Whether the room's walls were picked by hand rather than taken from its wall loop.
  manualWallSelection: boolean;
  // 0 Auto, 1 ForceOn, 2 ForceOff.
  baseboardMode: number;
  // Floor area in square metres.
  area: number;
  outline: PlanPoint[];
}

export interface PlanFurniture {
  // Index in the document's furniture.
  index: number;
  name: string;
  displayName: string;
  locationCode: string;
  defectCount: number;
  // Floor outline when the catalog knows the piece; empty otherwise.
  footprint: PlanPoint[];
  // World heights of the piece's catalog box, with the footprint (editing only).
  bottomY: number;
  topY: number;
  // The catalog GLB (editing only, empty without one) and the piece's world transform to place it with: Euler
  // angles in degrees, Unity order Z, X, Y.
  model: string;
  worldPosition: PlanVector3;
  eulerAngles: PlanVector3;
  scale: PlanVector3;
  catalogCode: string;
  exportCode: string;
  position: PlanPoint;
  rotationY: number;
  isPlaced: boolean;
  roomName: string;
}

export interface PlanBounds {
  isEmpty: boolean;
  minX: number;
  minY: number;
  maxX: number;
  maxY: number;
}

export interface FloorPlan {
  version: number;
  walls: PlanWall[];
  rooms: PlanRoom[];
  furniture: PlanFurniture[];
  bounds: PlanBounds;
  warnings: string[];
  handles: PlanHandle[];
  // Index into walls, or -1.
  selectedWall: number;
  // Index into the selected wall's openings, or -1 when the wall itself is selected.
  selectedOpening: number;
  // Index into rooms, or -1.
  selectedRoom: number;
  // Index of the selected piece (PlanFurniture.index), or -1.
  selectedFurniture: number;
  // The piece being placed, or null.
  furniturePreview: { footprint: PlanPoint[]; valid: boolean } | null;
  // The selected room's wall lists as indices in walls: the walls it uses, the walls its baseboard can follow and
  // those of them whose baseboard is on, and whether the room gets baseboards at all.
  roomWallIndices: number[];
  roomBaseboardCandidateIndices: number[];
  roomBaseboardWallIndices: number[];
  roomBaseboardEligible: boolean;
}

// A wall in the selected room's wall list (EditSession.RoomWalls.cs PlanRoomWallRow).
export interface PlanRoomWallRow {
  wallIndex: number;
  name: string;
  length: number;
  openingCount: number;
  otherRoomCount: number;
  inRoom: boolean;
  baseboardCandidate: boolean;
  hasBaseboard: boolean;
}

export interface PlanHandle {
  vertexId: number;
  point: PlanPoint;
  isSplitPoint: boolean;
}

// What a drawing point snapped to (EditApi.cs PlanSnap), with guide lines from what it lined up with.
export interface PlanSnap {
  kind: 'None' | 'Vertex' | 'Wall' | 'Align' | 'Axis' | 'Grid';
  guides: { from: PlanPoint; to: PlanPoint }[];
}

// A snapped drawing point and what it snapped to.
export interface SnappedPoint {
  point: PlanPoint;
  snap: PlanSnap;
}

// web/LH.Web.Plan/EditApi.cs EditResult.
export interface EditResult {
  ok: boolean;
  error: string;
  plan: FloorPlan | null;
  point: PlanPoint | null;
  snap: PlanSnap | null;
  // The thickness and height (mm) new walls get.
  newWall: { thicknessMm: number; heightMm: number } | null;
  text: string;
  openingTypes: PlanOpeningType[] | null;
  roomTypes: string[] | null;
  furnitureItems: PlanFurnitureItem[] | null;
  defectOptions: PlanDefectOption[] | null;
  surfaceTextures: PlanSurfaceTexture[] | null;
  finishes: PlanFinish[] | null;
  // DWG/DXF import: the drawing's layers with their default ticks, the CAD scale to start with, parser warnings.
  cadLayers: PlanCadLayer[] | null;
  // The drawing overlay: a solved calibration, or the calibration panel's starting values.
  overlay: PlanOverlaySolution | null;
  overlayDefaults: PlanOverlayDefaults | null;
  // Wall recognition from the drawing picture: the preview walls, and the settings the dialog starts with.
  rasterWalls: PlanRasterWall[] | null;
  rasterOpenings: PlanRasterOpening[] | null;
  rasterDefaults: PlanRasterSettings | null;
  cadScale: number;
  warnings: string[] | null;
  roomWallRows: PlanRoomWallRow[] | null;
  // What the command did, for commands that report it (straightening walls).
  message: string;
  baseboardExcludingKeyword: string;
  index: number;
  valid: boolean;
}

// Where a calibrated drawing lies (EditApi.cs PlanOverlaySolution): world units per image pixel, the turn in
// degrees counter-clockwise seen from above, and the world X and Z (plan x and y) of the image centre.
export interface PlanOverlaySolution {
  unitPerPixel: number;
  totalRotationDeg: number;
  centerX: number;
  centerZ: number;
}

export interface PlanOverlayDefaults {
  opacity: number;
  realDistanceMeters: number;
  fineRotationLimitDegrees: number;
  pdfLongestSidePixels: number;
}

// The wall recognition settings (EditSession.Raster.cs PlanRasterRequest without the calibration).
export interface PlanRasterSettings {
  darkThreshold: number;
  minThicknessMm: number;
  maxThicknessMm: number;
  minLengthMm: number;
  bridgeGaps: boolean;
  maxGapMm: number;
  // Doors and windows in the bridged gaps.
  placeOpenings: boolean;
}

// The calibration a recognition uses, in the calibrated picture's pixels, as solveOverlay takes it.
export interface PlanRasterCalibration {
  pixelWidth: number;
  pixelHeight: number;
  ax: number;
  ay: number;
  bx: number;
  by: number;
  realDistanceMm: number;
  rotationDeg: number;
}

// A recognised wall in the calibrated picture's pixels from the top left (EditSession.Raster.cs PlanRasterWall).
export interface PlanRasterWall {
  ax: number;
  ay: number;
  bx: number;
  by: number;
  thicknessPx: number;
  thicknessMm: number;
}

// A door or window found in a recognised wall's gap, on its centre line in the calibrated picture's pixels
// (EditSession.Raster.cs PlanRasterOpening).
export interface PlanRasterOpening {
  wallIndex: number;
  kind: 'Door' | 'EntranceDoor' | 'Window' | 'BalconyWindow';
  ax: number;
  ay: number;
  bx: number;
  by: number;
  widthMm: number;
}

// A layer of a DWG/DXF drawing being imported (EditSession.Cad.cs PlanCadLayer).
export interface PlanCadLayer {
  name: string;
  ticked: boolean;
}

// A room finish mesh for the 3D view (EditApi PlanFinish) in Unity world space: positions x, y, z and uvs u, v per
// vertex, triangles wound as Unity draws them; ceilings carry their ceiling material code and wall finishes their
// wall material code (their UVs at 0.01 texture units per world unit).
export interface PlanFinish {
  kind: 'ceiling' | 'baseboard' | 'threshold' | 'wallFinish';
  roomIndex: number;
  textureCode: string;
  positions: number[];
  uvs: number[];
  triangles: number[];
}

// A wall, floor or ceiling material the pickers offer (EditApi.cs PlanSurfaceTexture); image is below public/.
export interface PlanSurfaceTexture {
  category: 'Wall' | 'Floor' | 'Ceiling';
  code: string;
  image: string;
  // The 3D view's picture, and how often it repeats over 100 world units.
  texture: string;
  tilingX: number;
  tilingY: number;
  // The editor's default for its category: surfaces with no code show it.
  isDefault: boolean;
}

// A Unity world vector (X, Y up, Z).
export interface PlanVector3 {
  x: number;
  y: number;
  z: number;
}

// A defect entry offered for an install location (EditSession.cs PlanDefectOption).
export interface PlanDefectOption {
  materialCode: string;
  name: string;
  selected: boolean;
}

// A catalog piece the furniture menu offers (EditApi.cs PlanFurnitureItem).
export interface PlanFurnitureItem {
  code: string;
  displayName: string;
  location: string;
  // The menu picture below public/, or empty.
  thumbnail: string;
}

// A door or window model from the catalog (EditApi.cs PlanOpeningType).
export interface PlanOpeningType {
  type: 'Door' | 'Window';
  key: string;
  displayName: string;
}

export interface PlanLoadResult {
  ok: boolean;
  error: string;
  plan: FloorPlan | null;
}
