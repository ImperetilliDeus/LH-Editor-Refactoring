import { useState } from 'react';
import type { LhEditor } from '../core/lhCore';
import { TexturePicker } from './TexturePicker';
import type { EditResult, PlanOpeningType, PlanSurfaceTexture, PlanWall } from './types';

export type OpeningKind = 'Door' | 'Window';

interface WallPanelProps {
  wall: PlanWall;
  editor: LhEditor;
  openingTypes: PlanOpeningType[];
  wallTextures: PlanSurfaceTexture[];
  // The model the Add buttons use for each kind; it stays chosen from one wall to the next.
  newOpeningKeys: Record<OpeningKind, string>;
  onNewOpeningKeyChange(kind: OpeningKind, key: string): void;
  onResult(result: EditResult): void;
}

// The selected wall's length (mm), height and thickness, as the editor's wall property panel edits them, its
// texture as the material panel paints it, and the door and window Add buttons of its detail panel. A value is
// applied with Enter or when the field loses focus.
export function WallPanel({ wall, editor, openingTypes, wallTextures, newOpeningKeys, onNewOpeningKeyChange, onResult }: WallPanelProps) {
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
      <TexturePicker label="벽 텍스처" textures={wallTextures} value={wall.textureCode} onPick={(code) => onResult(editor.setWallTexture(code))} />
      {(['Door', 'Window'] as const).map((kind) => (
        <AddOpeningRow
          key={kind}
          kind={kind}
          types={openingTypes.filter((type) => type.type === kind)}
          selectedKey={newOpeningKeys[kind]}
          onSelect={(key) => onNewOpeningKeyChange(kind, key)}
          onAdd={(key) => onResult(editor.addOpening(kind, key))}
        />
      ))}
      {wall.openings.length > 0 && <p className="hint">문·창 {wall.openings.length}개가 있는 벽입니다. 벽을 지우면 함께 지워집니다.</p>}
      <button type="button" className="danger-button" onClick={() => onResult(editor.deleteSelected())}>
        벽 삭제 (Delete)
      </button>
    </section>
  );
}

function AddOpeningRow({
  kind,
  types,
  selectedKey,
  onSelect,
  onAdd,
}: {
  kind: OpeningKind;
  types: PlanOpeningType[];
  selectedKey: string;
  onSelect(key: string): void;
  onAdd(key: string): void;
}) {
  const key = types.some((type) => type.key === selectedKey) ? selectedKey : (types[0]?.key ?? '');
  const label = kind === 'Door' ? '문' : '창';
  return (
    <div className="add-opening">
      <select value={key} onChange={(event) => onSelect(event.target.value)} disabled={types.length === 0} aria-label={`추가할 ${label} 모델`}>
        {types.map((type) => (
          <option key={type.key} value={type.key}>
            {modelName(type)}
          </option>
        ))}
      </select>
      <button type="button" className="add-button" disabled={key === ''} onClick={() => onAdd(key)}>
        {label} 추가
      </button>
    </div>
  );
}

export function modelName(type: PlanOpeningType): string {
  return type.displayName ? `${type.displayName} (${type.key})` : type.key;
}

export function NumberField({
  label,
  value,
  allowZero = false,
  onCommit,
}: {
  label: string;
  value: number;
  allowZero?: boolean;
  onCommit(value: number): void;
}) {
  const [text, setText] = useState<string | null>(null);
  const shown = text ?? String(value);

  const commit = () => {
    if (text === null) {
      return;
    }

    const parsed = Number(text);
    setText(null);
    if (Number.isFinite(parsed) && (allowZero ? parsed >= 0 : parsed > 0) && parsed !== value) {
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
