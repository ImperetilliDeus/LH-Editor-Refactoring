import { useEffect, useMemo, useRef, useState } from 'react';
import type { EditResult, PlanRasterOpening, PlanRasterSettings, PlanRasterWall } from '../plan/types';
import type { OverlayPicture } from './overlaySource';
import { pictureLuminance, type PictureLuminance } from './wallRecognition';

interface WallRecognitionDialogProps {
  picture: OverlayPicture;
  name: string;
  initialSettings: PlanRasterSettings;
  // Why the last apply was refused, shown inside the dialog.
  error: string;
  onRecognize(luminance: PictureLuminance, settings: PlanRasterSettings): EditResult;
  onApply(createRooms: boolean): void;
  onCancel(): void;
}

const PreviewWidth = 640;
const PreviewHeight = 420;
const MaxZoom = 8;

type Status = { busy: boolean; walls: PlanRasterWall[]; openings: PlanRasterOpening[]; message: string; warnings: string[]; error: string };

const OpeningColors: Record<PlanRasterOpening['kind'], string> = { Door: '#c2185b', EntranceDoor: '#2e7d32', Window: '#00a3d9', BalconyWindow: '#f08c00' };

// Recognises the walls in the calibrated drawing picture and previews them over it (wheel zooms, dragging moves);
// the settings can be changed and recognised again before the walls replace the plan's walls and rooms.
export function WallRecognitionDialog({ picture, name, initialSettings, error, onRecognize, onApply, onCancel }: WallRecognitionDialogProps) {
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const dragRef = useRef<{ x: number; y: number } | null>(null);
  const [settings, setSettings] = useState(initialSettings);
  const [createRooms, setCreateRooms] = useState(true);
  const [status, setStatus] = useState<Status>({ busy: true, walls: [], openings: [], message: '', warnings: [], error: '' });
  const [zoom, setZoom] = useState(1);
  const [pan, setPan] = useState({ x: 0, y: 0 });
  const luminance = useMemo(() => {
    try {
      return pictureLuminance(picture);
    } catch (reason) {
      return String(reason);
    }
  }, [picture]);
  const fit = Math.min(PreviewWidth / picture.width, PreviewHeight / picture.height);
  const scale = fit * zoom;
  const originX = PreviewWidth / 2 - (picture.width / 2) * scale + pan.x;
  const originY = PreviewHeight / 2 - (picture.height / 2) * scale + pan.y;

  const recognize = (next: PlanRasterSettings) => {
    if (typeof luminance === 'string') {
      setStatus({ busy: false, walls: [], openings: [], message: '', warnings: [], error: `그림을 읽지 못했습니다: ${luminance}` });
      return;
    }

    setStatus((current) => ({ ...current, busy: true }));
    // Lets the "recognising" line paint before the core blocks the page.
    window.setTimeout(() => {
      const result = onRecognize(luminance, next);
      setStatus({
        busy: false,
        walls: result.ok ? (result.rasterWalls ?? []) : [],
        openings: result.ok ? (result.rasterOpenings ?? []) : [],
        message: result.ok ? result.message : '',
        warnings: result.ok ? (result.warnings ?? []) : [],
        error: result.ok ? '' : result.error,
      });
    }, 30);
  };

  useEffect(() => {
    recognize(initialSettings);
    // Recognises once on opening; later runs come from the button.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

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
    context.globalAlpha = 0.45;
    context.drawImage(picture.image, originX, originY, picture.width * scale, picture.height * scale);
    context.globalAlpha = 1;

    context.lineCap = 'butt';
    for (const wall of status.walls) {
      const ax = originX + wall.ax * scale;
      const ay = originY + wall.ay * scale;
      const bx = originX + wall.bx * scale;
      const by = originY + wall.by * scale;
      context.strokeStyle = 'rgba(47, 128, 237, 0.45)';
      context.lineWidth = Math.max(1, wall.thicknessPx * scale);
      context.beginPath();
      context.moveTo(ax, ay);
      context.lineTo(bx, by);
      context.stroke();
      context.strokeStyle = '#d93025';
      context.lineWidth = 1.5;
      context.beginPath();
      context.moveTo(ax, ay);
      context.lineTo(bx, by);
      context.stroke();
      context.fillStyle = '#1e8e3e';
      for (const [x, y] of [
        [ax, ay],
        [bx, by],
      ]) {
        context.beginPath();
        context.arc(x, y, 3, 0, Math.PI * 2);
        context.fill();
      }
    }

    context.lineWidth = 6;
    for (const opening of status.openings) {
      context.strokeStyle = OpeningColors[opening.kind] ?? '#555';
      context.beginPath();
      context.moveTo(originX + opening.ax * scale, originY + opening.ay * scale);
      context.lineTo(originX + opening.bx * scale, originY + opening.by * scale);
      context.stroke();
    }
  }, [picture, status.walls, status.openings, originX, originY, scale]);

  const handleWheel = (event: React.WheelEvent<HTMLCanvasElement>) => {
    const rect = event.currentTarget.getBoundingClientRect();
    const pointer = { x: event.clientX - rect.left, y: event.clientY - rect.top };
    const nextZoom = Math.min(MaxZoom, Math.max(1, zoom * Math.exp(-event.deltaY * 0.0015)));
    const factor = nextZoom / zoom;
    // Keeps the picture point under the pointer where it is.
    setPan({ x: pointer.x - PreviewWidth / 2 - (pointer.x - PreviewWidth / 2 - pan.x) * factor, y: pointer.y - PreviewHeight / 2 - (pointer.y - PreviewHeight / 2 - pan.y) * factor });
    setZoom(nextZoom);
  };

  const numberField = (label: string, key: 'darkThreshold' | 'minThicknessMm' | 'maxThicknessMm' | 'minLengthMm' | 'maxGapMm', step: number, disabled = false) => (
    <label className="field">
      <span>{label}</span>
      <input
        type="number"
        min={0}
        step={step}
        disabled={disabled}
        value={settings[key]}
        onChange={(event) => setSettings({ ...settings, [key]: Number(event.target.value) })}
        onKeyDown={(event) => {
          if (event.key === 'Enter') {
            recognize(settings);
          }
        }}
      />
    </label>
  );

  return (
    <div className="modal-backdrop" role="presentation">
      <div className="modal modal-wide" role="dialog" aria-modal="true" aria-label="벽 자동 인식">
        <h3>벽 자동 인식</h3>
        <p className="modal-file">
          {name} · {picture.width}×{picture.height}px
        </p>
        <canvas
          ref={canvasRef}
          className="overlay-preview"
          style={{ width: PreviewWidth, height: PreviewHeight }}
          onWheel={handleWheel}
          onPointerDown={(event) => {
            event.currentTarget.setPointerCapture(event.pointerId);
            dragRef.current = { x: event.clientX, y: event.clientY };
          }}
          onPointerMove={(event) => {
            const drag = dragRef.current;
            if (drag) {
              setPan((current) => ({ x: current.x + event.clientX - drag.x, y: current.y + event.clientY - drag.y }));
              dragRef.current = { x: event.clientX, y: event.clientY };
            }
          }}
          onPointerUp={() => (dragRef.current = null)}
          onPointerCancel={() => (dragRef.current = null)}
        />
        <p className="hint">
          파란 띠가 인식한 벽(두께), 빨간 선이 벽 중심선입니다. 굵은 선은 문(<span style={{ color: OpeningColors.Door }}>■</span>), 현관문(<span style={{ color: OpeningColors.EntranceDoor }}>■</span>), 창(
          <span style={{ color: OpeningColors.Window }}>■</span>), 발코니 창호(<span style={{ color: OpeningColors.BalconyWindow }}>■</span>)입니다. 휠로 확대, 끌어서 이동합니다.
        </p>
        {status.busy ? <p className="hint">인식하는 중…</p> : status.message && <p className="hint">{status.message}</p>}
        {status.warnings.map((warning, index) => (
          <p key={index} className="warning">
            {warning}
          </p>
        ))}
        {numberField('어두움 기준 (0~255)', 'darkThreshold', 5)}
        {numberField('최소 벽 두께 (mm)', 'minThicknessMm', 10)}
        {numberField('최대 벽 두께 (mm)', 'maxThicknessMm', 50)}
        {numberField('최소 벽 길이 (mm)', 'minLengthMm', 50)}
        <label className="field">
          <span>문·창 틈 메우기</span>
          <input type="checkbox" checked={settings.bridgeGaps} onChange={(event) => setSettings({ ...settings, bridgeGaps: event.target.checked })} />
        </label>
        {numberField('메울 최대 틈 (mm)', 'maxGapMm', 100, !settings.bridgeGaps)}
        <label className="field">
          <span>틈에 문·창 놓기</span>
          <input
            type="checkbox"
            checked={settings.placeOpenings}
            disabled={!settings.bridgeGaps}
            onChange={(event) => setSettings({ ...settings, placeOpenings: event.target.checked })}
          />
        </label>
        <p className="hint">
          어두움 기준보다 어두운 픽셀을 벽으로 봅니다. 최소 두께보다 얇은 글자·치수선은 지우고, 최대 두께보다 두꺼운 덩어리는 벽이 아닌 것으로 봅니다. 틈 메우기를 켜면 같은 줄·같은 두께의 벽 사이 밝은 틈(문·창 자리)을 한 벽으로 잇습니다. 이은 틈 중 바깥벽에 있는 것은 창, 안쪽 벽의 1.5m 이하는 문, 그보다 넓고 창틀 선이 보이는 것은 발코니 창호가 됩니다. 창틀 없이 넓은 통로에는 아무것도 놓지 않습니다. 문·창 놓기를 켜면 다른 벽에 닿지 않은 벽 끝은 1.5m 안의 직각 벽까지 늘여 그 사이에 문을 놓고, 바깥벽 끝의 틈 밖에 문짝 선이 그려져 있으면 현관문으로 놓습니다.
        </p>
        <label className="field">
          <span>방도 만들기</span>
          <input type="checkbox" checked={createRooms} onChange={(event) => setCreateRooms(event.target.checked)} />
        </label>
        <p className="hint">벽으로 닫힌 영역마다 방을 만듭니다. 2.4m 이하 문 자리는 닫힌 것으로 봅니다. 이름과 종류는 나중에 정합니다.</p>
        <p className="warning">적용하면 지금 문서의 벽과 방이 지워집니다. 가구와 도면 그림은 남습니다.</p>
        {(status.error || error) && <p className="error">{status.error || error}</p>}
        <div className="button-row">
          <button type="button" disabled={status.busy} onClick={() => recognize(settings)}>
            다시 인식
          </button>
          <button type="button" onClick={() => setSettings(initialSettings)}>
            기본값
          </button>
        </div>
        <div className="button-row">
          <button type="button" onClick={onCancel}>
            취소
          </button>
          <button type="button" className="primary-button" disabled={status.busy || status.walls.length === 0} onClick={() => onApply(createRooms)}>
            적용
          </button>
        </div>
      </div>
    </div>
  );
}
