import { useMemo, useState } from 'react';
import type { LhEditor } from '../core/lhCore';
import { catalogImageUrl } from './TexturePicker';
import type { EditResult, PlanDefectOption, PlanFurniture, PlanFurnitureItem } from './types';

// FurniturePlacementRules.LocationOptions: the install locations the editor's defect panel offers, in its order.
export const FurnitureLocations = [
  { code: '2', label: '벽' },
  { code: '1', label: '천장' },
  { code: '3', label: '바닥' },
];

interface FurnitureMenuProps {
  items: PlanFurnitureItem[];
  editor: LhEditor;
  // The piece picked last; its location and defects are shown and go in with the next placement.
  menuCode: string;
  placing: boolean;
  onPick(item: PlanFurnitureItem): void;
  onResult(result: EditResult): void;
}

// The furniture tool's menu: pick a piece, which then follows the pointer; its install location and the defects
// ticked here go in when it is placed.
export function FurnitureMenu({ items, editor, menuCode, placing, onPick, onResult }: FurnitureMenuProps) {
  const [location, setLocation] = useState<Record<string, string>>({});
  const [version, setVersion] = useState(0);
  const item = items.find((candidate) => candidate.code === menuCode);
  const itemLocation = item ? (location[item.code] ?? item.location) : '';
  // version changes after every tick, so the list is read again from the core.
  const options = useMemo(() => (item ? editor.furnitureDefects(item.code) : []), [editor, item, itemLocation, version]);

  const changeLocation = (next: string) => {
    if (!item) {
      return;
    }

    const result = editor.setPendingFurnitureLocation(item.code, next);
    onResult(result);
    if (result.ok) {
      setLocation((current) => ({ ...current, [item.code]: next }));
    }
  };

  const toggle = (option: PlanDefectOption, selected: boolean) => {
    if (item) {
      onResult(editor.setFurnitureDefect(item.code, option.materialCode, selected));
      setVersion((value) => value + 1);
    }
  };

  return (
    <section className="wall-panel">
      <h3>가구 배치</h3>
      <ul className="furniture-list">
        {items.map((candidate) => (
          <li key={candidate.code}>
            <button
              type="button"
              className={`furniture-item${candidate.code === menuCode ? ' active' : ''}`}
              onClick={() => onPick({ ...candidate, location: location[candidate.code] ?? candidate.location })}
            >
              {candidate.thumbnail && <img className="furniture-thumbnail" src={catalogImageUrl(candidate.thumbnail)} alt="" loading="lazy" />}
              <span className="furniture-name">{candidate.displayName || candidate.code}</span>
              <span className="furniture-code">{candidate.code}</span>
            </button>
          </li>
        ))}
      </ul>
      {item && (
        <>
          <LocationField value={itemLocation} onChange={changeLocation} />
          <DefectChecklist options={options} onToggle={toggle} />
        </>
      )}
      <p className="hint">
        {placing
          ? '고른 가구가 포인터를 따라다닙니다. 초록이면 클릭해 놓고, Q/E로 15°씩 돌리며, Esc나 오른쪽 클릭으로 취소합니다.'
          : '가구를 고르면 포인터를 따라다닙니다. 고르기 전후에 설치 위치와 하자를 정하면 놓을 때 들어갑니다.'}
      </p>
    </section>
  );
}

interface FurniturePanelProps {
  piece: PlanFurniture;
  editor: LhEditor;
  onResult(result: EditResult): void;
}

// The selected piece: what it is, where it stands, its install location and defects, and delete.
export function FurniturePanel({ piece, editor, onResult }: FurniturePanelProps) {
  const [version, setVersion] = useState(0);
  const options = useMemo(() => editor.furnitureDefects(''), [editor, piece.index, piece.locationCode, piece.defectCount, version]);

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
        <dt>하자</dt>
        <dd>{piece.defectCount}개</dd>
      </dl>
      <LocationField value={piece.locationCode} onChange={(next) => onResult(editor.setFurnitureLocation(next))} />
      <DefectChecklist
        options={options}
        onToggle={(option, selected) => {
          onResult(editor.setFurnitureDefect('', option.materialCode, selected));
          setVersion((value) => value + 1);
        }}
      />
      <p className="hint">끌어서 옮기고 Q/E로 15°씩 돌립니다. 방 밖이나 다른 가구 위에 놓으면 제자리로 돌아갑니다.</p>
      <button type="button" className="danger-button" onClick={() => onResult(editor.deleteSelectedFurniture())}>
        가구 삭제 (Delete)
      </button>
    </section>
  );
}

function LocationField({ value, onChange }: { value: string; onChange(location: string): void }) {
  return (
    <label className="field">
      <span>설치 위치</span>
      <select value={value} onChange={(event) => onChange(event.target.value)}>
        {!FurnitureLocations.some((option) => option.code === value) && <option value={value}>{value || '(없음)'}</option>}
        {FurnitureLocations.map((option) => (
          <option key={option.code} value={option.code}>
            {option.label}
          </option>
        ))}
      </select>
    </label>
  );
}

// The defect entries of the install location (FurnitureDefectRules.Options), filtered by name as typed.
function DefectChecklist({ options, onToggle }: { options: PlanDefectOption[]; onToggle(option: PlanDefectOption, selected: boolean): void }) {
  const [filter, setFilter] = useState('');
  const shown = filter.trim() === '' ? options : options.filter((option) => option.name.includes(filter.trim()) || option.materialCode.includes(filter.trim()));
  const ticked = options.filter((option) => option.selected).length;

  if (options.length === 0) {
    return <p className="hint">이 위치의 하자 목록이 없습니다. (web/data/lh-defect-codes.json)</p>;
  }

  return (
    <div className="defect-list">
      <div className="defect-list-head">
        <span>하자 {ticked}/{options.length}</span>
        <input type="search" placeholder="이름 검색" value={filter} onChange={(event) => setFilter(event.target.value)} />
      </div>
      <ul>
        {shown.map((option) => (
          <li key={option.materialCode}>
            <label>
              <input type="checkbox" checked={option.selected} onChange={(event) => onToggle(option, event.target.checked)} />
              {option.name}
            </label>
          </li>
        ))}
      </ul>
    </div>
  );
}
