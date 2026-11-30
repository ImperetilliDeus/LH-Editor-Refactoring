import { useState } from 'react';
import type { LhEditor } from '../core/lhCore';
import type { EditResult, PlanWall } from './types';

interface WallPanelProps {
  wall: PlanWall;
  editor: LhEditor;
  onResult(result: EditResult): void;
}

// The selected wall's length (mm), height and thickness, as the editor's wall property panel edits them. A value
// is applied with Enter or when the field loses focus.
export function WallPanel({ wall, editor, onResult }: WallPanelProps) {
  const [keepsStartFixed, setKeepsStartFixed] = useState(true);

  return (
    <section className="wall-panel">
      <h3>선택한 벽 · {wall.name}</h3>
      <NumberField
        label="길이 (mm)"
        value={Math.round(wall.length * 100)}
        onCommit={(value) => onResult(editor.setLength(value, keepsStartFixed))}
      />
      <label className="field">
        <span>고정할 쪽</span>
        <select value={keepsStartFixed ? 'start' : 'end'} onChange={(event) => setKeepsStartFixed(event.target.value === 'start')}>
          <option value="start">시작점 고정</option>
          <option value="end">끝점 고정</option>
        </select>
      </label>
      <NumberField label="높이" value={round(wall.height)} onCommit={(value) => onResult(editor.setHeight(value))} />
      <NumberField label="두께" value={round(wall.thickness)} onCommit={(value) => onResult(editor.setThickness(value))} />
      {wall.openings.length > 0 && <p className="hint">문·창 {wall.openings.length}개가 있는 벽입니다. 함께 지워집니다.</p>}
      <button type="button" className="danger-button" onClick={() => onResult(editor.deleteSelected())}>
        벽 삭제 (Delete)
      </button>
    </section>
  );
}

function NumberField({ label, value, onCommit }: { label: string; value: number; onCommit(value: number): void }) {
  const [text, setText] = useState<string | null>(null);
  const shown = text ?? String(value);

  const commit = () => {
    if (text === null) {
      return;
    }

    const parsed = Number(text);
    setText(null);
    if (Number.isFinite(parsed) && parsed > 0 && parsed !== value) {
      onCommit(parsed);
    }
  };

  return (
    <label className="field">
      <span>{label}</span>
      <input
        type="number"
        min={0}
        step="any"
        value={shown}
        onChange={(event) => setText(event.target.value)}
        onBlur={commit}
        onKeyDown={(event) => {
          if (event.key === 'Enter') {
            commit();
          } else if (event.key === 'Escape') {
            setText(null);
          }
        }}
      />
    </label>
  );
}

function round(value: number): number {
  return Math.round(value * 1000) / 1000;
}
