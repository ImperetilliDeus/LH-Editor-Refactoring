import type { LhEditor } from '../core/lhCore';
import type { EditResult, PlanFurniture, PlanFurnitureItem } from './types';

// FurniturePlacementRules.LocationOptions: the install locations the editor's defect panel offers, in its order.
export const FurnitureLocations = [
  { code: '2', label: '벽' },
  { code: '1', label: '천장' },
  { code: '3', label: '바닥' },
];

interface FurnitureMenuProps {
  items: PlanFurnitureItem[];
  location: string;
  activeCode: string;
  onLocationChange(location: string): void;
  onPick(item: PlanFurnitureItem): void;
}

// The furniture tool's menu: pick the install location, then a piece; it then follows the pointer.
export function FurnitureMenu({ items, location, activeCode, onLocationChange, onPick }: FurnitureMenuProps) {
  return (
    <section className="wall-panel">
      <h3>가구 배치</h3>
      <label className="field">
        <span>설치 위치</span>
        <select value={location} onChange={(event) => onLocationChange(event.target.value)}>
          {FurnitureLocations.map((option) => (
            <option key={option.code} value={option.code}>
              {option.label}
            </option>
          ))}
        </select>
      </label>
      <ul className="furniture-list">
        {items.map((item) => (
          <li key={item.code}>
            <button type="button" className={`furniture-item${item.code === activeCode ? ' active' : ''}`} onClick={() => onPick(item)}>
              {item.displayName || item.code}
              <span className="furniture-code">{item.code}</span>
            </button>
          </li>
        ))}
      </ul>
      <p className="hint">고른 가구가 포인터를 따라다닙니다. 초록이면 클릭해 놓고, Q/E로 15°씩 돌리며, Esc나 오른쪽 클릭으로 취소합니다.</p>
    </section>
  );
}

interface FurniturePanelProps {
  piece: PlanFurniture;
  editor: LhEditor;
  onResult(result: EditResult): void;
}

// The selected piece: what it is, where it stands, its install location, and delete.
export function FurniturePanel({ piece, editor, onResult }: FurniturePanelProps) {
  return (
    <section className="wall-panel">
      <h3>선택한 가구 · {piece.displayName || piece.name}</h3>
      <dl className="summary">
        <dt>코드</dt>
        <dd>{piece.catalogCode}</dd>
        <dt>내보내기 코드</dt>
        <dd>{piece.exportCode}</dd>
        <dt>방</dt>
        <dd>{piece.roomName || '(없음)'}</dd>
        <dt>회전</dt>
        <dd>{Math.round(piece.rotationY * 10) / 10}°</dd>
      </dl>
      <label className="field">
        <span>설치 위치</span>
        <select value={piece.locationCode} onChange={(event) => onResult(editor.setFurnitureLocation(event.target.value))}>
          {!FurnitureLocations.some((option) => option.code === piece.locationCode) && <option value={piece.locationCode}>{piece.locationCode || '(없음)'}</option>}
          {FurnitureLocations.map((option) => (
            <option key={option.code} value={option.code}>
              {option.label}
            </option>
          ))}
        </select>
      </label>
      <p className="hint">끌어서 옮기고 Q/E로 15°씩 돌립니다. 방 밖이나 다른 가구 위에 놓으면 제자리로 돌아갑니다.</p>
      <button type="button" className="danger-button" onClick={() => onResult(editor.deleteSelectedFurniture())}>
        가구 삭제 (Delete)
      </button>
    </section>
  );
}
