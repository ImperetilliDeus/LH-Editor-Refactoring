import { useCallback, useEffect, useRef, useState } from 'react';
import type { FloorPlan, PlanPoint } from './types';

// Screen position = (x * scale + offsetX, -y * scale + offsetY): world +Z points up the screen, as in the editor's
// top view.
interface View {
  scale: number;
  offsetX: number;
  offsetY: number;
}

const FitPadding = 40;
const MinWallPixels = 2;
const Colors = {
  background: '#f4f4f2',
  roomFill: 'rgba(120, 160, 210, 0.16)',
  roomStroke: 'rgba(80, 120, 170, 0.6)',
  roomLabel: '#3d5a80',
  wall: '#2b2b2b',
  door: '#8a5a2b',
  window: '#3a8fd6',
  furniture: '#c0392b',
  furnitureLabel: '#5a2a24',
};

interface PlanCanvasProps {
  plan: FloorPlan | null;
}

export function PlanCanvas({ plan }: PlanCanvasProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const dragRef = useRef<{ x: number; y: number } | null>(null);
  const [size, setSize] = useState({ width: 0, height: 0 });
  const [view, setView] = useState<View>({ scale: 1, offsetX: 0, offsetY: 0 });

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
    const scale = Math.min((size.width - FitPadding * 2) / spanX, (size.height - FitPadding * 2) / spanY);
    setView({
      scale,
      offsetX: size.width / 2 - ((minX + maxX) / 2) * scale,
      offsetY: size.height / 2 + ((minY + maxY) / 2) * scale,
    });
  }, [plan, size]);

  useEffect(fitToPlan, [plan, size.width > 0 && size.height > 0]);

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
    drawPlan(context, size.width, size.height, plan, view);
  }, [plan, size, view]);

  const handleWheel = (event: React.WheelEvent<HTMLCanvasElement>) => {
    const rect = event.currentTarget.getBoundingClientRect();
    const pointerX = event.clientX - rect.left;
    const pointerY = event.clientY - rect.top;
    const factor = Math.exp(-event.deltaY * 0.0015);
    setView((current) => ({
      scale: current.scale * factor,
      offsetX: pointerX - (pointerX - current.offsetX) * factor,
      offsetY: pointerY - (pointerY - current.offsetY) * factor,
    }));
  };

  const handlePointerDown = (event: React.PointerEvent<HTMLCanvasElement>) => {
    event.currentTarget.setPointerCapture(event.pointerId);
    dragRef.current = { x: event.clientX, y: event.clientY };
  };

  const handlePointerMove = (event: React.PointerEvent<HTMLCanvasElement>) => {
    const last = dragRef.current;
    if (!last) {
      return;
    }

    dragRef.current = { x: event.clientX, y: event.clientY };
    setView((current) => ({
      ...current,
      offsetX: current.offsetX + event.clientX - last.x,
      offsetY: current.offsetY + event.clientY - last.y,
    }));
  };

  const handlePointerUp = () => {
    dragRef.current = null;
  };

  return (
    <div className="plan-canvas" ref={containerRef}>
      <canvas
        ref={canvasRef}
        style={{ width: size.width, height: size.height }}
        onWheel={handleWheel}
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={handlePointerUp}
        onPointerCancel={handlePointerUp}
      />
      {plan && (
        <button type="button" className="fit-button" onClick={fitToPlan}>
          화면 맞춤
        </button>
      )}
      {!plan && <div className="plan-empty">.lhscene 파일을 열면 평면도가 표시됩니다.</div>}
    </div>
  );
}

function drawPlan(context: CanvasRenderingContext2D, width: number, height: number, plan: FloorPlan | null, view: View) {
  context.fillStyle = Colors.background;
  context.fillRect(0, 0, width, height);
  if (!plan) {
    return;
  }

  const toScreen = (point: PlanPoint) => ({ x: point.x * view.scale + view.offsetX, y: -point.y * view.scale + view.offsetY });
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

  for (const wall of plan.walls) {
    const wallPixels = Math.max(wall.thickness * view.scale, MinWallPixels);
    for (const segment of wall.segments) {
      const start = toScreen(segment.start);
      const end = toScreen(segment.end);
      if (!segment.isOpeningSpan) {
        strokeLine(context, start, end, Colors.wall, wallPixels);
        continue;
      }

      const opening = wall.openings[segment.openingIndex];
      if (opening?.type === 'Window') {
        strokeLine(context, start, end, Colors.window, Math.max(wallPixels * 0.5, 1.5));
      } else {
        strokeLine(context, start, end, Colors.door, Math.max(wallPixels * 0.25, 1.5));
      }
    }
  }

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
    context.beginPath();
    context.arc(position.x, position.y, 4, 0, Math.PI * 2);
    context.fillStyle = Colors.furniture;
    context.fill();
    context.fillStyle = Colors.furnitureLabel;
    context.fillText(item.name || item.catalogCode, position.x, position.y + 6);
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
