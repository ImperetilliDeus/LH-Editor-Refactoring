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
  bottomY: number;
  center: PlanPoint;
  facingMode: string;
}

export interface PlanWall {
  id: string;
  name: string;
  thickness: number;
  height: number;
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
  floorTextureCode: string;
  ceilingTextureCode: string;
  isManual: boolean;
  outline: PlanPoint[];
}

export interface PlanFurniture {
  name: string;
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
}

export interface PlanHandle {
  vertexId: number;
  point: PlanPoint;
  isSplitPoint: boolean;
}

// web/LH.Web.Plan/EditApi.cs EditResult.
export interface EditResult {
  ok: boolean;
  error: string;
  plan: FloorPlan | null;
  point: PlanPoint | null;
  text: string;
}

export interface PlanLoadResult {
  ok: boolean;
  error: string;
  plan: FloorPlan | null;
}
