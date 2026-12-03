import { useCallback, useEffect, useRef, useState } from 'react';
import { modifierBits, type LhEditor } from '../core/lhCore';
import type { RoomWallTab } from './RoomWallList';
import type { OverlayPicture } from '../overlay/overlaySource';
import type { EditResult, FloorPlan, PlanOverlaySolution, PlanPoint, PlanSnap, SnappedPoint } from './types';

// Screen position = (x * scale + offsetX, -y * scale + offsetY): world +Z points up the screen, as in the editor's
// top view.
interface View {
  scale: number;
  offsetX: number;
  offsetY: number;
}

export type EditTool = 'select' | 'draw' | 'split' | 'room' | 'furniture';

const FitPadding = 40;
const MinWallPixels = 2;
const HandlePixels = 6;
const HandleHitPixels = 8;
const WallHitPixels = 5;
const DragThresholdPixels = 3;
// RoomCreateManager in SampleScene: a click this close to the first point closes a room outline (in world units,
// or in pixels), and a click closer than the minimum edge to the last point adds nothing.
const RoomCloseDistance = 0.2;
const RoomClosePixels = 32;
const RoomMinimumEdge = 0.1;
const RoomVertexPixels = 5;
const RoomVertexHitPixels = 8;
// Length of the tick that shows which way an opening's front faces, past the wall face.
const FrontTickPixels = 8;
// The Alt grid snap step (EditSession's GridSize), drawn from the world origin like the snap rounds.
const GridStep = 10;
const GridMajorEvery = 10;
const MinGridPixels = 8;
// Pixels per world unit. Bounded so zooming or a tiny canvas never reaches zero, which would stall the grid loop.
const MinScale = 1e-4;
const MaxScale = 1e4;
// How far, in screen pixels, a wall drawing point or a dragged handle reaches for something to snap to.
const DrawSnapPixels = 12;

const Colors = {
  background: '#f4f4f2',
  gridMinor: 'rgba(0, 0, 0, 0.07)',
  gridMajor: 'rgba(0, 0, 0, 0.16)',
  gridAxis: 'rgba(0, 0, 0, 0.3)',
  roomFill: 'rgba(120, 160, 210, 0.16)',
  roomStroke: 'rgba(80, 120, 170, 0.6)',
  roomLabel: '#3d5a80',
  wall: '#2b2b2b',
  selectedWall: '#e67e22',
  selectedOpening: '#e67e22',
  selectedRoom: '#e67e22',
  roomDraft: '#2f80ed',
  front: 'rgba(43, 43, 43, 0.55)',
  door: '#8a5a2b',
  window: '#3a8fd6',
  furniture: '#c0392b',
  furnitureFill: 'rgba(192, 57, 43, 0.14)',
  furnitureValid: 'rgba(39, 174, 96, 0.35)',
  furnitureInvalid: 'rgba(214, 69, 65, 0.35)',
  furnitureLabel: '#5a2a24',
  handle: '#ffffff',
  handleStroke: '#2b2b2b',
  splitHandle: '#d64541',
  preview: '#2f80ed',
  snapMark: '#e67e22',
  snapGuide: 'rgba(230, 126, 34, 0.75)',
  // The selected room's walls (or, in the baseboard tab, walls with its baseboard on), walls its baseboard could
  // follow but does not, and the wall under the pointer in the room wall list.
  roomWall: '#d4a20c',
  baseboardOff: '#a8a8a8',
  hoveredWall: '#2f80ed',
};

// A calibrated drawing picture under the plan, and how strongly it shows.
export interface PlanOverlayView {
  picture: OverlayPicture;
  solution: PlanOverlaySolution;
  opacity: number;
}

// How the selected room's wall lists show on the plan.
interface RoomWallView {
  tab: RoomWallTab;
  hoveredWall: number;
}

interface PlanCanvasProps {
  plan: FloorPlan | null;
  editor: LhEditor | null;
  tool: EditTool;
  // Changes when a document is opened or created; the view then fits the plan.
  fitKey: number;
  // A piece chosen in the furniture menu follows the pointer until it is placed or cancelled.
  placingFurniture: boolean;
  // The selected room's wall list tab; while picking, a click on a wall switches it in that tab instead of
  // selecting it. hoveredWall is the wall under the pointer in the list, or -1.
  roomWallTab: RoomWallTab;
  roomWallPicking: boolean;
  hoveredWall: number;
  // The drawing picture shown under the plan, or null.
  overlay: PlanOverlayView | null;
  onResult(result: EditResult): void;
  onFurniturePlacementEnded(): void;
}

// What the left button is doing in the select tool.
type Gesture =
  | { kind: 'pan'; x: number; y: number; startX: number; startY: number; moved: boolean }
  | { kind: 'handle'; vertexId: number; startX: number; startY: number; dragging: boolean }
  | { kind: 'opening'; wallIndex: number; openingIndex: number; startX: number; startY: number; dragging: boolean }
  | { kind: 'room'; roomIndex: number; start: PlanPoint; startX: number; startY: number; dragging: boolean }
  | { kind: 'roomVertex'; vertexIndex: number; startX: number; startY: number; dragging: boolean }
  | { kind: 'furniture'; index: number; start: PlanPoint; startX: number; startY: number; dragging: boolean };

export function PlanCanvas({
  plan,
  editor,
  tool,
  fitKey,
  placingFurniture,
  roomWallTab,
  roomWallPicking,
  hoveredWall,
  overlay,
  onResult,
  onFurniturePlacementEnded,
}: PlanCanvasProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const gestureRef = useRef<Gesture | null>(null);
  const panRef = useRef<{ x: number; y: number } | null>(null);
  const [size, setSize] = useState({ width: 0, height: 0 });
  const [view, setView] = useState<View>({ scale: 1, offsetX: 0, offsetY: 0 });
  const [anchor, setAnchor] = useState<PlanPoint | null>(null);
  const [roomDraft, setRoomDraft] = useState<PlanPoint[]>([]);
  const [cursor, setCursor] = useState<PlanPoint | null>(null);
  // What the wall drawing cursor snapped to.
  const [drawSnap, setDrawSnap] = useState<PlanSnap | null>(null);
  // The first point of the wall line being drawn and how many walls it has so far, for closing it on that point.
  const [chain, setChain] = useState<{ start: PlanPoint; count: number } | null>(null);
  // The wall length being typed while drawing, in millimetres; empty when none.
  const [lengthText, setLengthText] = useState('');
  // Where the dragged handle snapped, while it is dragged.
  const [handleSnap, setHandleSnap] = useState<SnappedPoint | null>(null);
  const [pointerWall, setPointerWall] = useState(-1);
  const picking = roomWallPicking && tool === 'select' && plan !== null && plan.selectedRoom >= 0;

  useEffect(() => {
    const container = containerRef.current;
    if (!container) {
      return;
    }

    const observer = new ResizeObserver(([entry]) => {
      setSize({ width: entry.contentRect.width, height: entry.contentRect.height });
    });
    observer.observe(container);
    return () => observer.disconnect();
  }, []);

  const fitToPlan = useCallback(() => {
    if (!plan || plan.bounds.isEmpty || size.width === 0 || size.height === 0) {
      return;
    }

    const { minX, minY, maxX, maxY } = plan.bounds;
    const spanX = Math.max(maxX - minX, 1);
    const spanY = Math.max(maxY - minY, 1);
    const scale = clampScale(Math.min(Math.max(size.width - FitPadding * 2, 1) / spanX, Math.max(size.height - FitPadding * 2, 1) / spanY));
    setView({
      scale,
      offsetX: size.width / 2 - ((minX + maxX) / 2) * scale,
      offsetY: size.height / 2 + ((minY + maxY) / 2) * scale,
    });
  }, [plan, size]);

  // An empty document gets a view of about 200 units around the origin, so drawing can start right away.
  useEffect(() => {
    if (plan && !plan.bounds.isEmpty) {
      fitToPlan();
    } else if (size.width > 0 && size.height > 0) {
      const scale = Math.min(size.width, size.height) / 200;
      setView({ scale, offsetX: size.width / 2, offsetY: size.height / 2 });
    }
    // Only a new document refits; edits keep the view where it is.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [fitKey, size.width > 0 && size.height > 0]);

  // Leaving the draw tool, or a new document, ends the line being drawn.
  useEffect(() => {
    setAnchor(null);
    setCursor(null);
    setRoomDraft([]);
  }, [tool, fitKey]);

  // A typed length belongs to the line (or room edge) it was typed for.
  useEffect(() => {
    setLengthText('');
  }, [anchor, roomDraft.length, tool, fitKey]);

  // Ending the line forgets where it started.
  useEffect(() => {
    if (!anchor) {
      setChain(null);
    }
  }, [anchor]);

  // Adds the wall from the line's last point to end. Two walls or more in, ending on the line's first point closes
  // the line and ends drawing; otherwise drawing goes on from end.
  const continueLine = (from: PlanPoint, end: PlanPoint) => {
    if (!editor) {
      return;
    }

    const closes = closesChain(chain, end);
    if (!apply(editor.addWall(from, end)).ok) {
      return;
    }

    if (closes) {
      setAnchor(null);
      return;
    }

    setAnchor(end);
    setChain((current) => ({ start: current?.start ?? from, count: (current?.count ?? 0) + 1 }));
  };

  // Esc drops what is being drawn; Enter closes a room outline of three or more points. While a wall line or a room
  // outline is being drawn, digits type the next length (mm): Enter lays the wall or edge that long toward the
  // pointer, Backspace edits and Esc drops only the typed length. Keys typed into a page field are left alone.
  useEffect(() => {
    const handleKey = (event: KeyboardEvent) => {
      const target = event.target as HTMLElement | null;
      if (target && (target.tagName === 'INPUT' || target.tagName === 'TEXTAREA' || target.tagName === 'SELECT' || target.isContentEditable)) {
        return;
      }

      const lineStart = tool === 'draw' ? anchor : tool === 'room' && roomDraft.length > 0 ? roomDraft[roomDraft.length - 1] : null;
      if (lineStart && !event.ctrlKey && !event.altKey && !event.metaKey) {
        if (/^[0-9.]$/.test(event.key)) {
          event.preventDefault();
          setLengthText((current) => (current.length < 8 && !(event.key === '.' && current.includes('.')) ? current + event.key : current));
          return;
        }

        if (event.key === 'Backspace' && lengthText) {
          event.preventDefault();
          setLengthText(lengthText.slice(0, -1));
          return;
        }

        if (event.key === 'Escape' && lengthText) {
          setLengthText('');
          return;
        }

        if (event.key === 'Enter' && lengthText) {
          event.preventDefault();
          const end = cursor ? typedEnd(lineStart, cursor, lengthText) : null;
          if (end && tool === 'draw') {
            continueLine(lineStart, end);
            setCursor(end);
          } else if (end && Math.hypot(end.x - lineStart.x, end.y - lineStart.y) >= RoomMinimumEdge) {
            setRoomDraft([...roomDraft, end]);
            setCursor(end);
          }

          return;
        }
      }

      if (event.key === 'Escape') {
        setAnchor(null);
        setRoomDraft([]);
        if (tool === 'furniture' && placingFurniture && editor) {
          apply(editor.cancelFurniturePlacement());
          onFurniturePlacementEnded();
        }
      } else if (event.key === 'Enter' && tool === 'room' && editor && roomDraft.length >= 3) {
        if (apply(editor.addRoom(roomDraft)).ok) {
          setRoomDraft([]);
        }
      }
    };
    window.addEventListener('keydown', handleKey);
    return () => window.removeEventListener('keydown', handleKey);
  });

  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) {
      return;
    }

    const ratio = window.devicePixelRatio || 1;
    canvas.width = Math.round(size.width * ratio);
    canvas.height = Math.round(size.height * ratio);
    const context = canvas.getContext('2d');
    if (!context) {
      return;
    }

    context.setTransform(ratio, 0, 0, ratio, 0, 0);
    drawPlan(context, size.width, size.height, plan, view, { tab: roomWallTab, hoveredWall: hoveredWall >= 0 ? hoveredWall : picking ? pointerWall : -1 }, overlay);
    if (tool === 'draw' && cursor) {
      const typed = anchor ? typedEnd(anchor, cursor, lengthText) : null;
      const end = typed ?? cursor;
      drawPreview(context, view, anchor, end, typed ? null : drawSnap, lengthText, closesChain(chain, end));
    }

    if (handleSnap) {
      drawSnapMarks(context, view, handleSnap.point, handleSnap.snap);
    }

    if (tool === 'room') {
      const last = roomDraft.length > 0 ? roomDraft[roomDraft.length - 1] : null;
      const typed = last && cursor ? typedEnd(last, cursor, lengthText) : null;
      drawRoomDraft(context, view, roomDraft, typed ?? cursor, typed ? null : drawSnap, lengthText);
    }
  }, [plan, size, view, tool, anchor, cursor, chain, drawSnap, lengthText, handleSnap, roomDraft, roomWallTab, hoveredWall, picking, pointerWall, overlay]);

  const toPlan = (event: React.PointerEvent<HTMLCanvasElement>): PlanPoint => {
    const rect = event.currentTarget.getBoundingClientRect();
    return {
      x: (event.clientX - rect.left - view.offsetX) / view.scale,
      y: -(event.clientY - rect.top - view.offsetY) / view.scale,
    };
  };

  const apply = (result: EditResult) => {
    onResult(result);
    return result;
  };

  const handleWheel = (event: React.WheelEvent<HTMLCanvasElement>) => {
    const rect = event.currentTarget.getBoundingClientRect();
    const pointerX = event.clientX - rect.left;
    const pointerY = event.clientY - rect.top;
    setView((current) => {
      const factor = clampScale(current.scale * Math.exp(-event.deltaY * 0.0015)) / current.scale;
      return {
        scale: current.scale * factor,
        offsetX: pointerX - (pointerX - current.offsetX) * factor,
        offsetY: pointerY - (pointerY - current.offsetY) * factor,
      };
    });
  };

  const panBy = (dx: number, dy: number) => {
    setView((current) => ({ ...current, offsetX: current.offsetX + dx, offsetY: current.offsetY + dy }));
  };

  const handlePointerDown = (event: React.PointerEvent<HTMLCanvasElement>) => {
    event.currentTarget.setPointerCapture(event.pointerId);
    if (event.button === 1) {
      panRef.current = { x: event.clientX, y: event.clientY };
      return;
    }

    if (!editor) {
      if (event.button === 0) {
        gestureRef.current = { kind: 'pan', x: event.clientX, y: event.clientY, startX: event.clientX, startY: event.clientY, moved: false };
      }

      return;
    }

    const point = toPlan(event);
    if (tool === 'furniture') {
      if (!placingFurniture) {
        return;
      }

      if (event.button === 2) {
        apply(editor.cancelFurniturePlacement());
        onFurniturePlacementEnded();
        return;
      }

      if (event.button === 0) {
        apply(editor.previewFurniture(point));
        if (apply(editor.commitFurniture()).ok) {
          onFurniturePlacementEnded();
        }
      }

      return;
    }

    if (tool === 'room') {
      if (event.button === 2) {
        setRoomDraft([]);
        return;
      }

      if (event.button !== 0) {
        return;
      }

      const last = roomDraft.length > 0 ? roomDraft[roomDraft.length - 1] : null;
      const snapped = editor.snapRoomPoint(point, last, roomDraft, modifierBits(event), DrawSnapPixels / view.scale).point;
      if (roomDraft.length >= 3) {
        const first = roomDraft[0];
        const worldClose = Math.hypot(snapped.x - first.x, snapped.y - first.y) <= RoomCloseDistance;
        const pixelClose = Math.hypot(point.x - first.x, point.y - first.y) * view.scale <= RoomClosePixels;
        if (worldClose || pixelClose) {
          if (apply(editor.addRoom(roomDraft)).ok) {
            setRoomDraft([]);
          }

          return;
        }
      }

      if (last && Math.hypot(snapped.x - last.x, snapped.y - last.y) < RoomMinimumEdge) {
        return;
      }

      setRoomDraft([...roomDraft, snapped]);
      return;
    }

    if (tool === 'split') {
      // A click on a wall puts a split point where it projects onto the wall.
      if (event.button === 0 && plan) {
        const wallIndex = findWall(plan, point, view.scale);
        if (wallIndex >= 0) {
          apply(editor.splitWall(wallIndex, point));
        }
      }

      return;
    }

    if (tool === 'draw') {
      if (event.button === 2) {
        setAnchor(null);
        return;
      }

      if (event.button !== 0) {
        return;
      }

      const snapped = editor.snapDrawPoint(point, anchor, modifierBits(event), DrawSnapPixels / view.scale).point;
      if (!anchor) {
        setAnchor(snapped);
        setChain({ start: snapped, count: 0 });
        return;
      }

      continueLine(anchor, snapped);
      return;
    }

    if (event.button !== 0) {
      return;
    }

    // While picking the selected room's walls, a click on a wall switches it in the list's tab; in the baseboard tab
    // only walls the room's baseboard runs along switch.
    if (picking && plan) {
      const wallIndex = findWall(plan, point, view.scale);
      if (wallIndex >= 0) {
        if (roomWallTab === 'baseboard') {
          if (plan.roomBaseboardCandidateIndices.includes(wallIndex)) {
            apply(editor.setRoomWallBaseboard(wallIndex, !plan.roomBaseboardWallIndices.includes(wallIndex)));
          }
        } else {
          apply(editor.setRoomWall(wallIndex, !plan.roomWallIndices.includes(wallIndex)));
        }

        return;
      }
    }

    // A wall handle wins, then a corner of the selected room, an opening, a wall and last the smallest room under
    // the pointer; anywhere else the drag pans the view.
    const handle = plan ? findHandle(plan, point, view.scale) : null;
    const roomVertex = plan && !handle ? findRoomVertex(plan, point, view.scale) : -1;
    const opening = plan && !handle && roomVertex < 0 ? findOpening(plan, point, view.scale) : null;
    const piece = plan && !handle && roomVertex < 0 && !opening ? editor.furnitureAt(point) : -1;
    const onWall = plan && !handle && roomVertex < 0 && !opening && piece < 0 ? findWall(plan, point, view.scale) >= 0 : false;
    const roomIndex = plan && !handle && roomVertex < 0 && !opening && piece < 0 && !onWall ? editor.roomAt(point) : -1;
    const start = { startX: event.clientX, startY: event.clientY, dragging: false };
    if (handle) {
      gestureRef.current = { kind: 'handle', vertexId: handle.vertexId, ...start };
    } else if (roomVertex >= 0) {
      gestureRef.current = { kind: 'roomVertex', vertexIndex: roomVertex, ...start };
    } else if (opening) {
      gestureRef.current = { kind: 'opening', ...opening, ...start };
    } else if (piece >= 0) {
      gestureRef.current = { kind: 'furniture', index: piece, start: point, ...start };
    } else if (roomIndex >= 0) {
      gestureRef.current = { kind: 'room', roomIndex, start: point, ...start };
    } else {
      gestureRef.current = { kind: 'pan', x: event.clientX, y: event.clientY, startX: event.clientX, startY: event.clientY, moved: false };
    }
  };

  const handlePointerMove = (event: React.PointerEvent<HTMLCanvasElement>) => {
    const pan = panRef.current;
    if (pan) {
      panRef.current = { x: event.clientX, y: event.clientY };
      panBy(event.clientX - pan.x, event.clientY - pan.y);
      return;
    }

    if (tool === 'draw' && editor) {
      const snapped = editor.snapDrawPoint(toPlan(event), anchor, modifierBits(event), DrawSnapPixels / view.scale);
      setCursor(snapped.point);
      setDrawSnap(snapped.snap);
    }

    if (tool === 'room' && editor) {
      const last = roomDraft.length > 0 ? roomDraft[roomDraft.length - 1] : null;
      const snapped = editor.snapRoomPoint(toPlan(event), last, roomDraft, modifierBits(event), DrawSnapPixels / view.scale);
      setCursor(snapped.point);
      setDrawSnap(snapped.snap);
    }

    if (tool === 'furniture' && editor && placingFurniture) {
      apply(editor.previewFurniture(toPlan(event)));
    }

    if (picking && plan) {
      setPointerWall(findWall(plan, toPlan(event), view.scale));
    }

    const gesture = gestureRef.current;
    if (!gesture) {
      return;
    }

    const movedFar = Math.hypot(event.clientX - gesture.startX, event.clientY - gesture.startY) > DragThresholdPixels;
    if (gesture.kind === 'pan') {
      panBy(event.clientX - gesture.x, event.clientY - gesture.y);
      gestureRef.current = { ...gesture, x: event.clientX, y: event.clientY, moved: gesture.moved || movedFar };
      return;
    }

    if (!editor) {
      return;
    }

    if (!gesture.dragging) {
      if (!movedFar) {
        return;
      }

      const began =
        gesture.kind === 'handle'
          ? editor.beginDrag(gesture.vertexId)
          : gesture.kind === 'opening'
            ? editor.beginOpeningDrag(gesture.wallIndex, gesture.openingIndex)
            : gesture.kind === 'room'
              ? editor.beginRoomDrag(gesture.roomIndex, gesture.start, modifierBits(event))
              : gesture.kind === 'furniture'
                ? editor.beginFurnitureMove(gesture.index, gesture.start)
                : editor.beginRoomVertexDrag(gesture.vertexIndex);
      if (!apply(began).ok) {
        gestureRef.current = null;
        return;
      }

      gestureRef.current = { ...gesture, dragging: true };
    }

    if (gesture.kind === 'handle') {
      const result = apply(editor.drag(toPlan(event), modifierBits(event), DrawSnapPixels / view.scale));
      setHandleSnap(result.ok && result.point && result.snap ? { point: result.point, snap: result.snap } : null);
    } else if (gesture.kind === 'opening') {
      apply(editor.dragOpening(toPlan(event)));
    } else if (gesture.kind === 'room') {
      apply(editor.dragRoom(toPlan(event), modifierBits(event)));
    } else if (gesture.kind === 'furniture') {
      apply(editor.moveFurniture(toPlan(event)));
    } else {
      const result = apply(editor.dragRoomVertex(toPlan(event), modifierBits(event), DrawSnapPixels / view.scale));
      setHandleSnap(result.ok && result.point && result.snap ? { point: result.point, snap: result.snap } : null);
    }
  };

  const handlePointerUp = (event: React.PointerEvent<HTMLCanvasElement>) => {
    panRef.current = null;
    setHandleSnap(null);
    const gesture = gestureRef.current;
    gestureRef.current = null;
    if (!gesture || !editor) {
      return;
    }

    if (gesture.kind === 'handle' && gesture.dragging) {
      apply(editor.endDrag());
      return;
    }

    if (gesture.kind === 'opening') {
      apply(gesture.dragging ? editor.endOpeningDrag() : editor.selectOpening(gesture.wallIndex, gesture.openingIndex));
      return;
    }

    if (gesture.kind === 'room') {
      apply(gesture.dragging ? editor.endRoomDrag() : editor.selectRoom(gesture.roomIndex));
      return;
    }

    if (gesture.kind === 'furniture') {
      apply(gesture.dragging ? editor.endFurnitureMove() : editor.selectFurniture(gesture.index));
      return;
    }

    if (gesture.kind === 'roomVertex') {
      if (gesture.dragging) {
        apply(editor.endRoomDrag());
      }

      return;
    }

    // A click without movement selects the wall under the pointer, or clears the selection.
    if (gesture.kind === 'pan' && !gesture.moved && plan) {
      apply(editor.select(findWall(plan, toPlan(event), view.scale)));
    }
  };

  const handlePointerLeave = () => {
    setCursor(null);
    setPointerWall(-1);
  };

  return (
    <div className="plan-canvas" ref={containerRef}>
      <canvas
        ref={canvasRef}
        style={{ width: size.width, height: size.height, cursor: picking && pointerWall >= 0 ? 'pointer' : tool === 'select' ? 'default' : 'crosshair' }}
        onWheel={handleWheel}
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={handlePointerUp}
        onPointerCancel={handlePointerUp}
        onPointerLeave={handlePointerLeave}
        onContextMenu={(event) => event.preventDefault()}
      />
      {plan && !plan.bounds.isEmpty && (
        <button type="button" className="fit-button" onClick={fitToPlan}>
          화면 맞춤
        </button>
      )}
      {!plan && <div className="plan-empty">.lhscene 파일을 열거나 새 문서를 만드세요.</div>}
    </div>
  );
}

function findHandle(plan: FloorPlan, point: PlanPoint, scale: number) {
  const limit = HandleHitPixels / scale;
  let best: FloorPlan['handles'][number] | null = null;
  let bestDistance = limit;
  for (const handle of plan.handles) {
    const distance = Math.hypot(handle.point.x - point.x, handle.point.y - point.y);
    if (distance <= bestDistance) {
      best = handle;
      bestDistance = distance;
    }
  }

  return best;
}

// The wall whose drawn line is under the point: within half its thickness, and never less than a few pixels.
function findWall(plan: FloorPlan, point: PlanPoint, scale: number): number {
  let best = -1;
  let bestDistance = Number.POSITIVE_INFINITY;
  plan.walls.forEach((wall, index) => {
    const limit = Math.max(wall.thickness / 2, WallHitPixels / scale);
    for (const segment of wall.segments) {
      const distance = distanceToSegment(point, segment.start, segment.end);
      if (distance <= limit && distance < bestDistance) {
        best = index;
        bestDistance = distance;
      }
    }
  });

  return best;
}

function fillOutline(context: CanvasRenderingContext2D, points: PlanPoint[], fill: string, stroke: string, width: number) {
  context.beginPath();
  points.forEach((point, index) => {
    if (index === 0) {
      context.moveTo(point.x, point.y);
    } else {
      context.lineTo(point.x, point.y);
    }
  });
  context.closePath();
  context.fillStyle = fill;
  context.fill();
  context.strokeStyle = stroke;
  context.lineWidth = width;
  context.stroke();
}

// The corner of the selected room under the point, or -1.
function findRoomVertex(plan: FloorPlan, point: PlanPoint, scale: number): number {
  const room = plan.selectedRoom >= 0 ? plan.rooms[plan.selectedRoom] : undefined;
  if (!room) {
    return -1;
  }

  const limit = RoomVertexHitPixels / scale;
  let best = -1;
  let bestDistance = limit;
  room.outline.forEach((corner, index) => {
    const distance = Math.hypot(corner.x - point.x, corner.y - point.y);
    if (distance <= bestDistance) {
      best = index;
      bestDistance = distance;
    }
  });

  return best;
}

// The outline drawn so far, the edge to the pointer with its length (or the length being typed), and what the
// pointer snapped to.
function drawRoomDraft(context: CanvasRenderingContext2D, view: View, draft: PlanPoint[], cursor: PlanPoint | null, snap: PlanSnap | null, lengthText: string) {
  if (cursor && snap) {
    drawSnapMarks(context, view, cursor, snap);
  }

  if (draft.length === 0) {
    if (cursor) {
      const end = screenOf(view, cursor);
      context.beginPath();
      context.arc(end.x, end.y, 4, 0, Math.PI * 2);
      context.fillStyle = Colors.roomDraft;
      context.fill();
    }

    return;
  }

  const points = cursor ? [...draft, cursor] : draft;
  context.beginPath();
  points.forEach((point, index) => {
    const screen = screenOf(view, point);
    if (index === 0) {
      context.moveTo(screen.x, screen.y);
    } else {
      context.lineTo(screen.x, screen.y);
    }
  });
  context.strokeStyle = Colors.roomDraft;
  context.lineWidth = 2;
  context.stroke();
  if (points.length >= 3) {
    const first = screenOf(view, draft[0]);
    const last = screenOf(view, points[points.length - 1]);
    context.setLineDash([6, 4]);
    strokeLine(context, last, first, Colors.roomDraft, 1);
    context.setLineDash([]);
  }

  draft.forEach((point, index) => {
    const screen = screenOf(view, point);
    context.beginPath();
    context.arc(screen.x, screen.y, index === 0 ? 6 : 3, 0, Math.PI * 2);
    context.fillStyle = index === 0 ? '#ffffff' : Colors.roomDraft;
    context.fill();
    context.strokeStyle = Colors.roomDraft;
    context.lineWidth = 1.5;
    context.stroke();
  });

  if (cursor) {
    const last = draft[draft.length - 1];
    const closing = draft.length >= 3 && Math.hypot(cursor.x - draft[0].x, cursor.y - draft[0].y) < 1e-3;
    drawLengthLabel(context, screenOf(view, cursor), Math.hypot(cursor.x - last.x, cursor.y - last.y) * 100, lengthText, closing, Colors.roomDraft);
  }
}

// The opening whose drawn span is under the point, with the same reach as a wall.
function findOpening(plan: FloorPlan, point: PlanPoint, scale: number): { wallIndex: number; openingIndex: number } | null {
  let best: { wallIndex: number; openingIndex: number } | null = null;
  let bestDistance = Number.POSITIVE_INFINITY;
  plan.walls.forEach((wall, wallIndex) => {
    const limit = Math.max(wall.thickness / 2, WallHitPixels / scale);
    for (const segment of wall.segments) {
      if (!segment.isOpeningSpan || segment.openingIndex < 0) {
        continue;
      }

      const distance = distanceToSegment(point, segment.start, segment.end);
      if (distance <= limit && distance < bestDistance) {
        best = { wallIndex, openingIndex: segment.openingIndex };
        bestDistance = distance;
      }
    }
  });

  return best;
}

function distanceToSegment(point: PlanPoint, start: PlanPoint, end: PlanPoint): number {
  const dx = end.x - start.x;
  const dy = end.y - start.y;
  const lengthSquared = dx * dx + dy * dy;
  const t = lengthSquared > 0 ? Math.max(0, Math.min(1, ((point.x - start.x) * dx + (point.y - start.y) * dy) / lengthSquared)) : 0;
  return Math.hypot(point.x - (start.x + dx * t), point.y - (start.y + dy * t));
}

function screenOf(view: View, point: PlanPoint) {
  return { x: point.x * view.scale + view.offsetX, y: -point.y * view.scale + view.offsetY };
}

// The line being drawn with its length, and what its end snapped to: guide lines from what it lined up with, a
// square on a wall end and a diamond on a wall line.
// The end of a wall the typed length (mm) long from the line start toward the pointer, or null when the text is not a
// length above zero or the pointer sits on the start.
function typedEnd(anchor: PlanPoint, cursor: PlanPoint, lengthText: string): PlanPoint | null {
  const millimetres = Number(lengthText);
  const dx = cursor.x - anchor.x;
  const dy = cursor.y - anchor.y;
  const span = Math.hypot(dx, dy);
  if (!lengthText || !Number.isFinite(millimetres) || millimetres <= 0 || span < 1e-6) {
    return null;
  }

  const units = millimetres / 100;
  return { x: anchor.x + (dx / span) * units, y: anchor.y + (dy / span) * units };
}

// Whether a wall ending at end closes the line: two walls or more in and back on its first point.
function closesChain(chain: { start: PlanPoint; count: number } | null, end: PlanPoint): boolean {
  return chain !== null && chain.count >= 2 && Math.hypot(end.x - chain.start.x, end.y - chain.start.y) < 1e-3;
}

// lengthText, while typed, shows in a box in place of the measured length; closing adds a note that the click ends
// the line.
function drawPreview(
  context: CanvasRenderingContext2D,
  view: View,
  anchor: PlanPoint | null,
  cursor: PlanPoint,
  snap: PlanSnap | null,
  lengthText = '',
  closing = false,
) {
  const end = screenOf(view, cursor);
  if (snap) {
    drawSnapMarks(context, view, cursor, snap);
  }

  if (anchor) {
    const start = screenOf(view, anchor);
    context.setLineDash([6, 4]);
    strokeLine(context, start, end, Colors.preview, 2);
    context.setLineDash([]);
    const length = Math.hypot(cursor.x - anchor.x, cursor.y - anchor.y) * 100;
    drawLengthLabel(context, end, length, lengthText, closing, Colors.preview);
  }

  context.beginPath();
  context.arc(end.x, end.y, 4, 0, Math.PI * 2);
  context.fillStyle = Colors.preview;
  context.fill();
}

// The length (mm) beside a line end, or the length being typed in a box; closing adds that the click closes.
function drawLengthLabel(context: CanvasRenderingContext2D, end: { x: number; y: number }, lengthMm: number, lengthText: string, closing: boolean, color: string) {
  context.font = '12px sans-serif';
  context.textAlign = 'left';
  context.textBaseline = 'bottom';
  if (lengthText) {
    const label = `${lengthText}| mm (Enter)`;
    const width = context.measureText(label).width;
    context.fillStyle = '#ffffff';
    context.fillRect(end.x + 4, end.y - 24, width + 10, 20);
    context.strokeStyle = color;
    context.lineWidth = 1;
    context.strokeRect(end.x + 4.5, end.y - 23.5, width + 9, 19);
    context.fillStyle = color;
    context.fillText(label, end.x + 9, end.y - 8);
  } else {
    context.fillStyle = color;
    context.fillText(closing ? `${Math.round(lengthMm)} mm · 닫기` : `${Math.round(lengthMm)} mm`, end.x + 8, end.y - 6);
  }
}

// Guide lines from what the point lined up with, a square on a wall end and a diamond on a wall line.
function drawSnapMarks(context: CanvasRenderingContext2D, view: View, point: PlanPoint, snap: PlanSnap) {
  const at = screenOf(view, point);
  context.setLineDash([3, 4]);
  for (const guide of snap.guides) {
    strokeLine(context, screenOf(view, guide.from), screenOf(view, guide.to), Colors.snapGuide, 1);
  }

  context.setLineDash([]);
  context.strokeStyle = Colors.snapMark;
  context.lineWidth = 2;
  if (snap.kind === 'Vertex') {
    context.strokeRect(at.x - 6, at.y - 6, 12, 12);
  } else if (snap.kind === 'Wall') {
    context.beginPath();
    context.moveTo(at.x, at.y - 7);
    context.lineTo(at.x + 7, at.y);
    context.lineTo(at.x, at.y + 7);
    context.lineTo(at.x - 7, at.y);
    context.closePath();
    context.stroke();
  }
}

function clampScale(scale: number): number {
  return Number.isFinite(scale) ? Math.min(Math.max(scale, MinScale), MaxScale) : 1;
}

// Lines every grid step; zoomed out until they crowd, every tenth one instead. Every tenth drawn line is darker and
// the world axes darkest.
function drawGrid(context: CanvasRenderingContext2D, width: number, height: number, view: View) {
  if (!(view.scale >= MinScale) || !Number.isFinite(view.scale)) {
    return;
  }

  let step = GridStep;
  while (step * view.scale < MinGridPixels) {
    step *= GridMajorEvery;
  }

  const left = -view.offsetX / view.scale;
  const right = (width - view.offsetX) / view.scale;
  const top = view.offsetY / view.scale;
  const bottom = (view.offsetY - height) / view.scale;
  const colorOf = (value: number) => {
    const index = Math.round(value / step);
    if (index === 0) {
      return Colors.gridAxis;
    }

    return index % GridMajorEvery === 0 ? Colors.gridMajor : Colors.gridMinor;
  };

  context.lineWidth = 1;
  for (let x = Math.ceil(left / step) * step; x <= right; x += step) {
    const screenX = Math.round(x * view.scale + view.offsetX) + 0.5;
    context.strokeStyle = colorOf(x);
    context.beginPath();
    context.moveTo(screenX, 0);
    context.lineTo(screenX, height);
    context.stroke();
  }

  for (let y = Math.ceil(bottom / step) * step; y <= top; y += step) {
    const screenY = Math.round(-y * view.scale + view.offsetY) + 0.5;
    context.strokeStyle = colorOf(y);
    context.beginPath();
    context.moveTo(0, screenY);
    context.lineTo(width, screenY);
    context.stroke();
  }
}

// The picture's centre sits at the solved world point; a turn counter-clockwise seen from above is clockwise in
// canvas terms, whose y axis points down, so the canvas turns by its negative.
function drawOverlay(context: CanvasRenderingContext2D, view: View, overlay: PlanOverlayView) {
  const { picture, solution } = overlay;
  const centre = screenOf(view, { x: solution.centerX, y: solution.centerZ });
  const pixel = solution.unitPerPixel * view.scale;
  context.save();
  context.globalAlpha = Math.max(0, Math.min(1, overlay.opacity));
  context.translate(centre.x, centre.y);
  context.rotate((-solution.totalRotationDeg * Math.PI) / 180);
  context.drawImage(picture.image, (-picture.width / 2) * pixel, (-picture.height / 2) * pixel, picture.width * pixel, picture.height * pixel);
  context.restore();
}

function drawPlan(
  context: CanvasRenderingContext2D,
  width: number,
  height: number,
  plan: FloorPlan | null,
  view: View,
  roomWalls: RoomWallView,
  overlay: PlanOverlayView | null,
) {
  context.fillStyle = Colors.background;
  context.fillRect(0, 0, width, height);
  if (overlay) {
    drawOverlay(context, view, overlay);
  }

  if (!plan) {
    return;
  }

  drawGrid(context, width, height, view);
  const toScreen = (point: PlanPoint) => screenOf(view, point);
  context.lineCap = 'butt';
  context.lineJoin = 'miter';

  for (const room of plan.rooms) {
    if (room.outline.length < 3) {
      continue;
    }

    context.beginPath();
    room.outline.forEach((point, index) => {
      const screen = toScreen(point);
      if (index === 0) {
        context.moveTo(screen.x, screen.y);
      } else {
        context.lineTo(screen.x, screen.y);
      }
    });
    context.closePath();
    context.fillStyle = Colors.roomFill;
    context.fill();
    context.strokeStyle = Colors.roomStroke;
    context.lineWidth = 1;
    context.stroke();
  }

  const selectedRoom = plan.selectedRoom >= 0 ? plan.rooms[plan.selectedRoom] : undefined;
  if (selectedRoom && selectedRoom.outline.length >= 3) {
    context.beginPath();
    selectedRoom.outline.forEach((point, index) => {
      const screen = toScreen(point);
      if (index === 0) {
        context.moveTo(screen.x, screen.y);
      } else {
        context.lineTo(screen.x, screen.y);
      }
    });
    context.closePath();
    context.strokeStyle = Colors.selectedRoom;
    context.lineWidth = 2.5;
    context.stroke();
  }

  const wallColorOf = (index: number): string => {
    if (index === plan.selectedWall) {
      return Colors.selectedWall;
    }

    if (!selectedRoom) {
      return Colors.wall;
    }

    if (index === roomWalls.hoveredWall) {
      return Colors.hoveredWall;
    }

    if (roomWalls.tab === 'baseboard') {
      return plan.roomBaseboardWallIndices.includes(index)
        ? Colors.roomWall
        : plan.roomBaseboardCandidateIndices.includes(index)
          ? Colors.baseboardOff
          : Colors.wall;
    }

    return plan.roomWallIndices.includes(index) ? Colors.roomWall : Colors.wall;
  };

  plan.walls.forEach((wall, index) => {
    const wallPixels = Math.max(wall.thickness * view.scale, MinWallPixels);
    const wallColor = wallColorOf(index);
    for (const segment of wall.segments) {
      const start = toScreen(segment.start);
      const end = toScreen(segment.end);
      if (!segment.isOpeningSpan) {
        strokeLine(context, start, end, wallColor, wallPixels);
        continue;
      }

      const opening = wall.openings[segment.openingIndex];
      const selected = index === plan.selectedWall && segment.openingIndex === plan.selectedOpening;
      const isWindow = opening?.type === 'Window';
      const openingPixels = Math.max(wallPixels * (isWindow ? 0.5 : 0.25), 1.5);
      if (selected) {
        strokeLine(context, start, end, Colors.selectedOpening, Math.max(wallPixels, openingPixels + 4));
      }

      strokeLine(context, start, end, isWindow ? Colors.window : Colors.door, openingPixels);
    }

    // A tick from each opening's middle past the wall face shows the side its front faces.
    wall.openings.forEach((opening, openingIndex) => {
      const center = toScreen(opening.center);
      const reach = wallPixels / 2 + FrontTickPixels;
      const tip = { x: center.x + opening.front.x * reach, y: center.y - opening.front.y * reach };
      const selected = index === plan.selectedWall && openingIndex === plan.selectedOpening;
      strokeLine(context, center, tip, selected ? Colors.selectedOpening : Colors.front, selected ? 2 : 1.5);
    });
  });

  context.font = '12px sans-serif';
  context.textAlign = 'center';
  context.textBaseline = 'middle';
  for (const room of plan.rooms) {
    if (room.outline.length === 0) {
      continue;
    }

    const center = toScreen(averagePoint(room.outline));
    context.fillStyle = Colors.roomLabel;
    context.fillText(room.name, center.x, center.y - 8);
    if (room.roomTypeKey && room.roomTypeKey !== room.name) {
      context.fillText(`(${room.roomTypeKey})`, center.x, center.y + 8);
    }
  }

  // Furniture names sit below their dot so they do not cover the room names drawn at room centres.
  context.textAlign = 'center';
  context.textBaseline = 'top';
  for (const item of plan.furniture) {
    if (!item.isPlaced) {
      continue;
    }

    const position = toScreen(item.position);
    const selected = item.index === plan.selectedFurniture;
    if (item.footprint.length >= 3) {
      fillOutline(context, item.footprint.map(toScreen), Colors.furnitureFill, selected ? Colors.selectedRoom : Colors.furniture, selected ? 2.5 : 1);
    } else {
      context.beginPath();
      context.arc(position.x, position.y, 4, 0, Math.PI * 2);
      context.fillStyle = Colors.furniture;
      context.fill();
    }

    context.fillStyle = Colors.furnitureLabel;
    context.fillText(item.displayName || item.name || item.catalogCode, position.x, position.y + 6);
  }

  if (plan.furniturePreview && plan.furniturePreview.footprint.length >= 3) {
    const valid = plan.furniturePreview.valid;
    fillOutline(context, plan.furniturePreview.footprint.map(toScreen), valid ? Colors.furnitureValid : Colors.furnitureInvalid, valid ? '#27ae60' : '#d64541', 2);
  }

  // Corners of the selected room, round to tell them from the square wall handles.
  if (selectedRoom) {
    for (const corner of selectedRoom.outline) {
      const position = toScreen(corner);
      context.beginPath();
      context.arc(position.x, position.y, RoomVertexPixels, 0, Math.PI * 2);
      context.fillStyle = Colors.handle;
      context.fill();
      context.strokeStyle = Colors.selectedRoom;
      context.lineWidth = 1.5;
      context.stroke();
    }
  }

  for (const handle of plan.handles) {
    const position = toScreen(handle.point);
    context.fillStyle = handle.isSplitPoint ? Colors.splitHandle : Colors.handle;
    context.strokeStyle = Colors.handleStroke;
    context.lineWidth = 1;
    context.fillRect(position.x - HandlePixels / 2, position.y - HandlePixels / 2, HandlePixels, HandlePixels);
    context.strokeRect(position.x - HandlePixels / 2, position.y - HandlePixels / 2, HandlePixels, HandlePixels);
  }
}

function strokeLine(context: CanvasRenderingContext2D, start: PlanPoint, end: PlanPoint, color: string, width: number) {
  context.beginPath();
  context.moveTo(start.x, start.y);
  context.lineTo(end.x, end.y);
  context.strokeStyle = color;
  context.lineWidth = width;
  context.stroke();
}

function averagePoint(points: PlanPoint[]): PlanPoint {
  const sum = points.reduce((total, point) => ({ x: total.x + point.x, y: total.y + point.y }), { x: 0, y: 0 });
  return { x: sum.x / points.length, y: sum.y / points.length };
}
