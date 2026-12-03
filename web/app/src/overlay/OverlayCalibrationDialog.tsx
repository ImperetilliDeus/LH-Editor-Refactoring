import { useEffect, useRef, useState } from 'react';
import type { PlanPoint } from '../plan/types';
import type { OverlayPicture, OverlaySource } from './overlaySource';

// The two picked pixels (from the picture's top left), the real distance between them and the fine turn.
export interface OverlayCalibration {
  a: PlanPoint | null;
  b: PlanPoint | null;
  distanceMeters: number;
  rotationDeg: number;
}

interface OverlayCalibrationDialogProps {
  picture: OverlayPicture;
  source: OverlaySource;
  calibration: OverlayCalibration;
  rotationLimit: number;
  // Whether the calibration shown is already on the plan.
  applied: boolean;
  error: string;
  onChange(calibration: OverlayCalibration): void;
  onPage(page: number): void;
  onApply(): void;
  onDone(): void;
  onCancel(): void;
}

const PreviewWidth = 640;
const PreviewHeight = 420;
const MaxZoom = 8;
const DragThresholdPixels = 3;

type Picking = 'a' | 'b' | null;

// The editor's overlay calibration panel: pick point 1 and point 2 on the picture (wheel zooms up to 8x, dragging
// moves it), type the real distance between them in metres and turn it finely, then apply the scale.
export function OverlayCalibrationDialog({
  picture,
  source,
  calibration,
  rotationLimit,
  applied,
  error,
  onChange,
  onPage,
  onApply,
  onDone,
  onCancel,
}: OverlayCalibrationDialogProps) {
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const gestureRef = useRef<{ x: number; y: number; startX: number; startY: number; moved: boolean } | null>(null);
  const [picking, setPicking] = useState<Picking>(null);
  const [zoom, setZoom] = useState(1);
  const [pan, setPan] = useState({ x: 0, y: 0 });
  const [distanceText, setDistanceText] = useState(String(calibration.distanceMeters));
  const fit = Math.min(PreviewWidth / picture.width, PreviewHeight / picture.height);
  const scale = fit * zoom;
  const originX = PreviewWidth / 2 - (picture.width / 2) * scale + pan.x;
  const originY = PreviewHeight / 2 - (picture.height / 2) * scale + pan.y;

  // A new page or picture starts unzoomed.
  useEffect(() => {
    setZoom(1);
    setPan({ x: 0, y: 0 });
  }, [picture]);

  useEffect(() => {
    const canvas = canvasRef.current;
    const context = canvas?.getContext('2d');
    if (!canvas || !context) {
      return;
    }

    const ratio = window.devicePixelRatio || 1;
    canvas.width = Math.round(PreviewWidth * ratio);
    canvas.height = Math.round(PreviewHeight * ratio);
    context.setTransform(ratio, 0, 0, ratio, 0, 0);
    context.fillStyle = '#e9e9e6';
    context.fillRect(0, 0, PreviewWidth, PreviewHeight);
    context.drawImage(picture.image, originX, originY, picture.width * scale, picture.height * scale);

    const toScreen = (point: PlanPoint) => ({ x: originX + point.x * scale, y: originY + point.y * scale });
    const centre = toScreen({ x: picture.width / 2, y: picture.height / 2 });
    context.strokeStyle = 'rgba(47, 128, 237, 0.8)';
    context.lineWidth = 1;
    context.beginPath();
    context.moveTo(centre.x - 10, centre.y);
    context.lineTo(centre.x + 10, centre.y);
    context.moveTo(centre.x, centre.y - 10);
    context.lineTo(centre.x, centre.y + 10);
    context.stroke();

    if (calibration.a && calibration.b) {
      const a = toScreen(calibration.a);
      const b = toScreen(calibration.b);
      context.strokeStyle = '#e6a23c';
      context.lineWidth = 2;
      context.beginPath();
      context.moveTo(a.x, a.y);
      context.lineTo(b.x, b.y);
      context.stroke();
      context.fillStyle = '#8a5a00';
      context.font = '12px sans-serif';
      context.fillText(`${calibration.distanceMeters} m`, (a.x + b.x) / 2 + 6, (a.y + b.y) / 2 - 6);
    }

    for (const [label, point] of [
      ['1', calibration.a],
      ['2', calibration.b],
    ] as const) {
      if (!point) {
        continue;
      }

      const screen = toScreen(point);
      context.fillStyle = '#e6a23c';
      context.beginPath();
      context.arc(screen.x, screen.y, 5, 0, Math.PI * 2);
      context.fill();
      context.fillStyle = '#000';
      context.font = 'bold 12px sans-serif';
      context.fillText(label, screen.x + 7, screen.y - 7);
    }
  }, [picture, calibration, originX, originY, scale]);

  const localPoint = (event: React.PointerEvent<HTMLCanvasElement> | React.WheelEvent<HTMLCanvasElement>) => {
    const rect = event.currentTarget.getBoundingClientRect();
    return { x: event.clientX - rect.left, y: event.clientY - rect.top };
  };

  const handleWheel = (event: React.WheelEvent<HTMLCanvasElement>) => {
    const pointer = localPoint(event);
    const nextZoom = Math.min(MaxZoom, Math.max(1, zoom * Math.exp(-event.deltaY * 0.0015)));
    const factor = nextZoom / zoom;
    // Keeps the picture point under the pointer where it is.
    setPan({ x: pointer.x - PreviewWidth / 2 - (pointer.x - PreviewWidth / 2 - pan.x) * factor, y: pointer.y - PreviewHeight / 2 - (pointer.y - PreviewHeight / 2 - pan.y) * factor });
    setZoom(nextZoom);
  };

  const handlePointerDown = (event: React.PointerEvent<HTMLCanvasElement>) => {
    event.currentTarget.setPointerCapture(event.pointerId);
    gestureRef.current = { x: event.clientX, y: event.clientY, startX: event.clientX, startY: event.clientY, moved: false };
  };

  const handlePointerMove = (event: React.PointerEvent<HTMLCanvasElement>) => {
    const gesture = gestureRef.current;
    if (!gesture) {
      return;
    }

    const moved = gesture.moved || Math.hypot(event.clientX - gesture.startX, event.clientY - gesture.startY) > DragThresholdPixels;
    if (moved) {
      setPan((current) => ({ x: current.x + event.clientX - gesture.x, y: current.y + event.clientY - gesture.y }));
    }

    gestureRef.current = { ...gesture, x: event.clientX, y: event.clientY, moved };
  };

  const handlePointerUp = (event: React.PointerEvent<HTMLCanvasElement>) => {
    const gesture = gestureRef.current;
    gestureRef.current = null;
    if (!gesture || gesture.moved || !picking) {
      return;
    }

    const pointer = localPoint(event);
    const pixel = { x: (pointer.x - originX) / scale, y: (pointer.y - originY) / scale };
    if (pixel.x < 0 || pixel.y < 0 || pixel.x > picture.width || pixel.y > picture.height) {
      return;
    }

    onChange({ ...calibration, [picking]: pixel });
    setPicking(null);
  };

  const commitDistance = () => {
    const meters = Number(distanceText);
    if (Number.isFinite(meters) && meters > 0) {
      onChange({ ...calibration, distanceMeters: meters });
    } else {
      setDistanceText(String(calibration.distanceMeters));
    }
  };

  const setRotation = (value: number) => {
    if (Number.isFinite(value)) {
      onChange({ ...calibration, rotationDeg: Math.min(rotationLimit, Math.max(-rotationLimit, value)) });
    }
  };

  return (
    <div className="modal-backdrop" role="presentation">
      <div className="modal modal-wide" role="dialog" aria-modal="true" aria-label="도면 그림 보정">
        <h3>도면 그림 보정</h3>
        <p className="modal-file">
          {source.name} · {picture.width}×{picture.height}px
        </p>
        {source.kind === 'pdf' && source.pageCount > 1 && (
          <label className="field">
            <span>쪽 (1~{source.pageCount})</span>
            <input
              type="number"
              min={1}
              max={source.pageCount}
              value={source.page}
              onChange={(event) => {
                const page = Math.round(Number(event.target.value));
                if (page >= 1 && page <= source.pageCount && page !== source.page) {
                  onPage(page);
                }
              }}
            />
          </label>
        )}
        <canvas
          ref={canvasRef}
          className={`overlay-preview${picking ? ' picking' : ''}`}
          style={{ width: PreviewWidth, height: PreviewHeight }}
          onWheel={handleWheel}
          onPointerDown={handlePointerDown}
          onPointerMove={handlePointerMove}
          onPointerUp={handlePointerUp}
          onPointerCancel={() => (gestureRef.current = null)}
        />
        <p className="hint">
          {picking
            ? `그림에서 기준점 ${picking === 'a' ? '1' : '2'}을(를) 클릭하세요.`
            : '휠로 확대(최대 8배), 끌어서 이동합니다. 길이를 아는 두 점을 찍고 실제 거리를 넣으세요.'}
        </p>
        <div className="button-row">
          <button type="button" className={picking === 'a' ? 'active' : ''} onClick={() => setPicking(picking === 'a' ? null : 'a')}>
            기준점 1 찍기{calibration.a ? ' ✓' : ''}
          </button>
          <button type="button" className={picking === 'b' ? 'active' : ''} onClick={() => setPicking(picking === 'b' ? null : 'b')}>
            기준점 2 찍기{calibration.b ? ' ✓' : ''}
          </button>
        </div>
        <label className="field">
          <span>실제 거리 (m)</span>
          <input
            type="number"
            min={0}
            step="any"
            value={distanceText}
            onChange={(event) => setDistanceText(event.target.value)}
            onBlur={commitDistance}
            onKeyDown={(event) => {
              if (event.key === 'Enter') {
                commitDistance();
              }
            }}
          />
        </label>
        <label className="field">
          <span>미세 회전 (°)</span>
          <span className="rotation-field">
            <input
              type="range"
              min={-rotationLimit}
              max={rotationLimit}
              step={0.1}
              value={calibration.rotationDeg}
              onChange={(event) => setRotation(Number(event.target.value))}
            />
            <input type="number" step={0.1} value={calibration.rotationDeg} onChange={(event) => setRotation(Number(event.target.value))} />
          </span>
        </label>
        {error && <p className="error">{error}</p>}
        <div className="button-row">
          <button
            type="button"
            onClick={() => {
              setPicking(null);
              setDistanceText(String(calibration.distanceMeters));
              onChange({ a: null, b: null, distanceMeters: calibration.distanceMeters, rotationDeg: 0 });
            }}
          >
            설정 초기화
          </button>
          <button type="button" className="primary-button" disabled={!calibration.a || !calibration.b} onClick={onApply}>
            스케일 적용
          </button>
        </div>
        <div className="button-row">
          <button type="button" onClick={onCancel}>
            {applied ? '닫기' : '취소'}
          </button>
          <button type="button" disabled={!applied} onClick={onDone}>
            완료
          </button>
        </div>
      </div>
    </div>
  );
}
