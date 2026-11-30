import type { LhEditor } from '../core/lhCore';
import type { EditResult, PlanOpening, PlanOpeningType, PlanWall } from './types';
import { modelName, NumberField } from './WallPanel';

interface OpeningPanelProps {
  wall: PlanWall;
  opening: PlanOpening;
  editor: LhEditor;
  openingTypes: PlanOpeningType[];
  onResult(result: EditResult): void;
}

const FacingLabels: Record<string, string> = {
  Auto: '자동 (방 반대쪽)',
  Normal: '그린 방향 오른쪽',
  Flipped: '그린 방향 왼쪽',
};

// The selected door or window, as the editor's door and window detail panels edit it: model, sizes in
// millimetres, bottom height above the wall bottom, the front flip and delete.
export function OpeningPanel({ wall, opening, editor, openingTypes, onResult }: OpeningPanelProps) {
  const label = opening.type === 'Door' ? '문' : '창';
  const types = openingTypes.filter((type) => type.type === opening.type);
  const known = types.some((type) => type.key === opening.typeKey);

  return (
    <section className="wall-panel">
      <h3>
        선택한 {label} · {wall.name}
      </h3>
      <label className="field">
        <span>모델</span>
        <select value={opening.typeKey} onChange={(event) => onResult(editor.setOpeningModel(event.target.value))}>
          {!known && <option value={opening.typeKey}>{opening.typeKey || '(없음)'}</option>}
          {types.map((type) => (
            <option key={type.key} value={type.key}>
              {modelName(type)}
            </option>
          ))}
        </select>
      </label>
      <NumberField label="폭 (mm)" value={millimetres(opening.width)} onCommit={(value) => onResult(editor.setOpeningWidth(value))} />
      <NumberField label="높이 (mm)" value={millimetres(opening.height)} onCommit={(value) => onResult(editor.setOpeningHeight(value))} />
      <NumberField label="깊이 (mm)" value={millimetres(opening.depth)} onCommit={(value) => onResult(editor.setOpeningDepth(value))} />
      <NumberField
        label="하단 높이 (mm)"
        value={millimetres(opening.bottomY - wall.bottomY)}
        allowZero
        onCommit={(value) => onResult(editor.setOpeningBottomOffset(value))}
      />
      <p className="hint">앞면: {FacingLabels[opening.facingMode] ?? opening.facingMode}. 평면도의 짧은 선이 앞면 쪽입니다.</p>
      <button type="button" className="export-button" onClick={() => onResult(editor.flipOpening())}>
        방향 뒤집기
      </button>
      <button type="button" className="danger-button" onClick={() => onResult(editor.deleteSelectedOpening())}>
        {label} 삭제 (Delete)
      </button>
    </section>
  );
}

function millimetres(units: number): number {
  return Math.round(units * 1000) / 10;
}
