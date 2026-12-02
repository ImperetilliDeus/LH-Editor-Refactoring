import { useMemo } from 'react';
import type { LhEditor } from '../core/lhCore';
import type { EditResult, FloorPlan, PlanRoom } from './types';

export type RoomWallTab = 'walls' | 'baseboard';

interface RoomWallListProps {
  plan: FloorPlan;
  room: PlanRoom;
  editor: LhEditor;
  tab: RoomWallTab;
  picking: boolean;
  onTabChange(tab: RoomWallTab): void;
  onPickingChange(picking: boolean): void;
  // The wall under the pointer in the list, or -1; the plan highlights it.
  onHover(wallIndex: number): void;
  onResult(result: EditResult): void;
}

// The selected room's wall lists, as the editor's room wall authoring panel shows them: the walls the room uses
// (ticking one saves the list as picked by hand) and, in the baseboard tab, the walls its baseboard runs along.
export function RoomWallList({ plan, room, editor, tab, picking, onTabChange, onPickingChange, onHover, onResult }: RoomWallListProps) {
  // The rows are read again whenever the plan changes.
  const listing = useMemo(() => editor.roomWallRows(), [editor, plan]);
  const rows = listing.roomWallRows ?? [];
  const shown = tab === 'baseboard' ? rows.filter((row) => row.baseboardCandidate) : rows;
  const ticked = shown.filter((row) => (tab === 'baseboard' ? row.hasBaseboard : row.inRoom)).length;

  const toggle = (wallIndex: number, on: boolean) => {
    onResult(tab === 'baseboard' ? editor.setRoomWallBaseboard(wallIndex, on) : editor.setRoomWall(wallIndex, on));
  };

  return (
    <div className="room-walls">
      <div className="tab-row" role="tablist">
        <button type="button" role="tab" aria-selected={tab === 'walls'} className={`tab-button${tab === 'walls' ? ' active' : ''}`} onClick={() => onTabChange('walls')}>
          방 벽
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'baseboard'}
          className={`tab-button${tab === 'baseboard' ? ' active' : ''}`}
          onClick={() => onTabChange('baseboard')}
        >
          걸레받이
        </button>
      </div>
      {tab === 'walls' ? (
        <>
          <p className="hint">
            {room.manualWallSelection ? '직접 고른 벽' : '자동 벽'} · {ticked} / {rows.length}
          </p>
          <div className="button-row">
            <button type="button" onClick={() => onResult(editor.findRoomPerimeterWalls())}>
              둘레 벽 찾기
            </button>
            <button type="button" disabled={!room.manualWallSelection} onClick={() => onResult(editor.useAutomaticRoomWalls())}>
              자동으로
            </button>
          </div>
        </>
      ) : (
        <>
          <p className="hint">
            걸레받이 켜짐 {ticked} / {shown.length}
          </p>
          {!plan.roomBaseboardEligible && (
            <p className="warning">
              {listing.baseboardExcludingKeyword
                ? `방 종류에 "${listing.baseboardExcludingKeyword}"이(가) 있어 걸레받이가 없습니다. 걸레받이 설정을 "항상 설치"로 바꾸면 생깁니다.`
                : room.baseboardMode === 2
                  ? '걸레받이 설정이 "설치 안 함"입니다.'
                  : '방 종류를 고르기 전에는 걸레받이가 없습니다.'}
            </p>
          )}
        </>
      )}
      <label className="check-field">
        <input type="checkbox" checked={picking} onChange={(event) => onPickingChange(event.target.checked)} />
        평면도에서 벽 클릭으로 켜고 끄기
      </label>
      {shown.length === 0 ? (
        <p className="hint">{tab === 'baseboard' ? '이 방의 걸레받이가 지나가는 벽이 없습니다.' : '벽이 없습니다.'}</p>
      ) : (
        <ul className="wall-check-list" onMouseLeave={() => onHover(-1)}>
          {shown.map((row) => (
            <li key={row.wallIndex} onMouseEnter={() => onHover(row.wallIndex)}>
              <label>
                <input
                  type="checkbox"
                  checked={tab === 'baseboard' ? row.hasBaseboard : row.inRoom}
                  onChange={(event) => toggle(row.wallIndex, event.target.checked)}
                />
                <span className="wall-check-name">{row.name}</span>
                <span className="wall-check-meta">
                  {Math.round(row.length * 100)} mm
                  {row.openingCount > 0 && ` · 문·창 ${row.openingCount}`}
                  {row.otherRoomCount > 0 && ` · 다른 방 ${row.otherRoomCount}`}
                </span>
              </label>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
