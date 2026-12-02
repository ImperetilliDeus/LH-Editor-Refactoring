import { useState } from 'react';
import type { PlanCadLayer } from './types';

interface CadImportDialogProps {
  fileName: string;
  layers: PlanCadLayer[];
  // The CAD scale to start with (DwgWallImporter in SampleScene).
  scale: number;
  // Why the last import was refused, shown inside the dialog.
  error: string;
  onImport(scale: number, layers: string[]): void;
  onCancel(): void;
}

// The editor's DWG/DXF import popup: the CAD scale, a searchable layer list with the editor's default ticks, and
// Select all / Clear all for the rows the search shows.
export function CadImportDialog({ fileName, layers, scale, error, onImport, onCancel }: CadImportDialogProps) {
  const [scaleText, setScaleText] = useState(String(scale));
  const [filter, setFilter] = useState('');
  const [ticked, setTicked] = useState<Set<string>>(() => new Set(layers.filter((layer) => layer.ticked).map((layer) => layer.name)));
  const needle = filter.trim().toLowerCase();
  const shown = needle === '' ? layers : layers.filter((layer) => layer.name.toLowerCase().includes(needle));

  const setShown = (on: boolean) => {
    setTicked((current) => {
      const next = new Set(current);
      for (const layer of shown) {
        if (on) {
          next.add(layer.name);
        } else {
          next.delete(layer.name);
        }
      }

      return next;
    });
  };

  const toggle = (name: string, on: boolean) => {
    setTicked((current) => {
      const next = new Set(current);
      if (on) {
        next.add(name);
      } else {
        next.delete(name);
      }

      return next;
    });
  };

  return (
    <div className="modal-backdrop" role="presentation">
      <div className="modal" role="dialog" aria-modal="true" aria-label="DWG/DXF 가져오기">
        <h3>DWG/DXF 가져오기</h3>
        <p className="modal-file">{fileName}</p>
        <label className="field">
          <span>CAD 축척</span>
          <input type="number" min={0} step="any" value={scaleText} onChange={(event) => setScaleText(event.target.value)} />
        </label>
        <p className="hint">도면 단위 하나가 편집기 단위(100mm) 몇 개인지입니다. 편집기 기본값을 채워 두었습니다.</p>
        <div className="defect-list-head">
          <span>
            레이어 {ticked.size}/{layers.length}
          </span>
          <input type="search" placeholder="레이어 검색" value={filter} onChange={(event) => setFilter(event.target.value)} />
        </div>
        <div className="button-row">
          <button type="button" onClick={() => setShown(true)}>
            모두 선택
          </button>
          <button type="button" onClick={() => setShown(false)}>
            모두 해제
          </button>
        </div>
        <ul className="wall-check-list">
          {shown.map((layer) => (
            <li key={layer.name}>
              <label>
                <input type="checkbox" checked={ticked.has(layer.name)} onChange={(event) => toggle(layer.name, event.target.checked)} />
                <span className="wall-check-name">{layer.name}</span>
              </label>
            </li>
          ))}
        </ul>
        <p className="warning">가져오면 지금 문서의 벽과 방이 지워집니다. 가구는 남습니다.</p>
        {error && <p className="error">{error}</p>}
        <div className="button-row">
          <button type="button" onClick={onCancel}>
            취소
          </button>
          <button
            type="button"
            className="primary-button"
            onClick={() => onImport(Number(scaleText), layers.filter((layer) => ticked.has(layer.name)).map((layer) => layer.name))}
          >
            가져오기
          </button>
        </div>
      </div>
    </div>
  );
}
