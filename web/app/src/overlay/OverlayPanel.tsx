interface OverlayPanelProps {
  name: string;
  opacity: number;
  visible: boolean;
  onOpacity(opacity: number): void;
  onVisible(visible: boolean): void;
  onRecalibrate(): void;
  onRecognizeWalls(): void;
  onClear(): void;
}

// The editor's overlay toolbar: the opacity in percent, hide or show, and here also calibrate again, recognise the
// walls in it and remove. The overlay is not saved with the document, as in the editor.
export function OverlayPanel({ name, opacity, visible, onOpacity, onVisible, onRecalibrate, onRecognizeWalls, onClear }: OverlayPanelProps) {
  return (
    <section className="wall-panel overlay-panel">
      <h3>
        도면 그림 · {Math.round(opacity * 100)}%
      </h3>
      <p className="modal-file">{name}</p>
      <label className="field">
        <span>불투명도</span>
        <input type="range" min={0} max={1} step={0.01} value={opacity} onChange={(event) => onOpacity(Number(event.target.value))} />
      </label>
      <div className="button-row">
        <button type="button" onClick={() => onVisible(!visible)}>
          {visible ? '숨김' : '표시'}
        </button>
        <button type="button" onClick={onRecalibrate}>
          다시 보정
        </button>
        <button type="button" onClick={onClear}>
          지우기
        </button>
      </div>
      <div className="button-row">
        <button type="button" onClick={onRecognizeWalls}>
          벽 자동 인식
        </button>
      </div>
      <p className="hint">도면 그림은 작업 파일에 저장되지 않습니다(편집기와 같음).</p>
    </section>
  );
}
