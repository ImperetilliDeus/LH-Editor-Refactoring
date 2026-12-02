import { useState } from 'react';
import type { LhEditor } from '../core/lhCore';
import { RoomWallList, type RoomWallTab } from './RoomWallList';
import { TexturePicker } from './TexturePicker';
import type { EditResult, FloorPlan, PlanRoom, PlanSurfaceTexture } from './types';

interface RoomPanelProps {
  plan: FloorPlan;
  room: PlanRoom;
  editor: LhEditor;
  roomTypes: string[];
  surfaceTextures: PlanSurfaceTexture[];
  wallTab: RoomWallTab;
  pickingWalls: boolean;
  onWallTabChange(tab: RoomWallTab): void;
  onPickingWallsChange(picking: boolean): void;
  onHoverWall(wallIndex: number): void;
  onResult(result: EditResult): void;
}

const BaseboardModes = [
  { value: 0, label: '자동' },
  { value: 1, label: '항상 설치' },
  { value: 2, label: '설치 안 함' },
];

// The selected room, as the editor's room panel edits it: name, type (which writes its code), codes, floor and
// ceiling texture codes, the baseboard mode and the room's wall lists. Blank texture codes fall back to the defaults.
// Text is applied with Enter or when the field loses focus.
export function RoomPanel({
  plan,
  room,
  editor,
  roomTypes,
  surfaceTextures,
  wallTab,
  pickingWalls,
  onWallTabChange,
  onPickingWallsChange,
  onHoverWall,
  onResult,
}: RoomPanelProps) {
  const knownType = roomTypes.includes(room.roomTypeKey);
  const setMetadata = (changes: Partial<Pick<PlanRoom, 'name' | 'roomCode' | 'nativeCode' | 'floorTextureCode' | 'ceilingTextureCode'>>) => {
    const next = { ...room, ...changes };
    onResult(editor.setRoomMetadata(next.name, next.roomCode, next.nativeCode, next.floorTextureCode, next.ceilingTextureCode));
  };

  return (
    <section className="wall-panel">
      <h3>선택한 방 · {room.name}</h3>
      <TextField label="이름" value={room.name} onCommit={(name) => setMetadata({ name })} />
      <label className="field">
        <span>종류</span>
        <select value={knownType ? room.roomTypeKey : ''} onChange={(event) => onResult(editor.setRoomType(event.target.value))}>
          {!knownType && <option value="">{room.roomTypeKey || '(없음)'}</option>}
          {roomTypes.map((type) => (
            <option key={type} value={type}>
              {type}
            </option>
          ))}
        </select>
      </label>
      <TextField label="방 코드" value={room.roomCode} onCommit={(roomCode) => setMetadata({ roomCode })} />
      <TextField label="고유 코드" value={room.nativeCode} onCommit={(nativeCode) => setMetadata({ nativeCode })} />
      <TexturePicker
        label="바닥 텍스처"
        textures={surfaceTextures.filter((texture) => texture.category === 'Floor')}
        value={room.floorTextureCode}
        onPick={(floorTextureCode) => setMetadata({ floorTextureCode })}
      />
      <TexturePicker
        label="천장 텍스처"
        textures={surfaceTextures.filter((texture) => texture.category === 'Ceiling')}
        value={room.ceilingTextureCode}
        onPick={(ceilingTextureCode) => setMetadata({ ceilingTextureCode })}
      />
      <label className="field">
        <span>걸레받이</span>
        <select value={room.baseboardMode} onChange={(event) => onResult(editor.setRoomBaseboardMode(Number(event.target.value)))}>
          {BaseboardModes.map((mode) => (
            <option key={mode.value} value={mode.value}>
              {mode.label}
            </option>
          ))}
        </select>
      </label>
      <p className="hint">넓이 {room.area.toFixed(2)} m²</p>
      <RoomWallList
        plan={plan}
        room={room}
        editor={editor}
        tab={wallTab}
        picking={pickingWalls}
        onTabChange={onWallTabChange}
        onPickingChange={onPickingWallsChange}
        onHover={onHoverWall}
        onResult={onResult}
      />
      <button type="button" className="danger-button" onClick={() => onResult(editor.deleteSelectedRoom())}>
        방 삭제 (Delete)
      </button>
    </section>
  );
}

function TextField({ label, value, onCommit }: { label: string; value: string; onCommit(value: string): void }) {
  const [text, setText] = useState<string | null>(null);

  const commit = () => {
    if (text === null) {
      return;
    }

    setText(null);
    if (text !== value) {
      onCommit(text);
    }
  };

  return (
    <label className="field">
      <span>{label}</span>
      <input
        type="text"
        value={text ?? value}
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
