import { useEffect, useState } from 'react';
import { loadCore, type LhCore } from './core/lhCore';
import { PlanCanvas } from './plan/PlanCanvas';
import type { FloorPlan } from './plan/types';

type CoreState = { status: 'loading' } | { status: 'ready'; core: LhCore } | { status: 'failed'; message: string };

export function App() {
  const [coreState, setCoreState] = useState<CoreState>({ status: 'loading' });
  const [plan, setPlan] = useState<FloorPlan | null>(null);
  const [fileName, setFileName] = useState('');
  const [error, setError] = useState('');

  useEffect(() => {
    loadCore()
      .then((core) => setCoreState({ status: 'ready', core }))
      .catch((reason: unknown) => setCoreState({ status: 'failed', message: String(reason) }));
  }, []);

  const handleFile = async (event: React.ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';
    if (!file || coreState.status !== 'ready') {
      return;
    }

    const result = coreState.core.loadPlan(await file.text());
    setFileName(file.name);
    setError(result.ok ? '' : result.error);
    setPlan(result.ok ? result.plan : null);
  };

  const openingCount = plan ? plan.walls.reduce((sum, wall) => sum + wall.openings.length, 0) : 0;

  return (
    <div className="app">
      <header className="toolbar">
        <h1>LH 웹 뷰어</h1>
        <span className="badge">읽기 전용</span>
        <label className={`open-button${coreState.status === 'ready' ? '' : ' disabled'}`}>
          .lhscene 열기
          <input type="file" accept=".lhscene,.json" onChange={handleFile} disabled={coreState.status !== 'ready'} />
        </label>
        <span className="core-status">
          {coreState.status === 'loading' && '코어 불러오는 중…'}
          {coreState.status === 'ready' && `코어 ${coreState.core.version}`}
          {coreState.status === 'failed' && `코어를 불러오지 못했습니다: ${coreState.message}`}
        </span>
      </header>
      <main className="workspace">
        <PlanCanvas plan={plan} />
        <aside className="side-panel">
          {fileName && <h2>{fileName}</h2>}
          {error && <p className="error">{error}</p>}
          {plan && (
            <>
              <dl className="summary">
                <dt>벽</dt>
                <dd>{plan.walls.length}</dd>
                <dt>문·창</dt>
                <dd>{openingCount}</dd>
                <dt>방</dt>
                <dd>{plan.rooms.length}</dd>
                <dt>가구</dt>
                <dd>{plan.furniture.length}</dd>
              </dl>
              {plan.warnings.length > 0 && (
                <ul className="warnings">
                  {plan.warnings.map((warning, index) => (
                    <li key={index}>{warning}</li>
                  ))}
                </ul>
              )}
              <ul className="legend">
                <li><span className="swatch wall" />벽</li>
                <li><span className="swatch door" />문</li>
                <li><span className="swatch window" />창</li>
                <li><span className="swatch room" />방</li>
                <li><span className="swatch furniture" />가구</li>
              </ul>
              <p className="hint">드래그로 이동, 휠로 확대·축소</p>
            </>
          )}
        </aside>
      </main>
    </div>
  );
}
