import { useEffect, useState } from 'react';
import type { LhEditor } from '../core/lhCore';
import { NumberField } from './WallPanel';

interface NewWallPanelProps {
  editor: LhEditor;
  onError(message: string): void;
}

// The thickness and height (mm) walls drawn from now on get, shown while the wall drawing tool is on. They start at
// the editor's new-wall values (150 mm, 2200 mm) and stay for the session.
export function NewWallPanel({ editor, onError }: NewWallPanelProps) {
  const [size, setSize] = useState<{ thicknessMm: number; heightMm: number } | null>(null);

  useEffect(() => {
    setSize(editor.newWallSize().newWall);
  }, [editor]);

  if (!size) {
    return null;
  }

  const commit = (thicknessMm: number, heightMm: number) => {
    const result = editor.setNewWallSize(thicknessMm, heightMm);
    if (result.ok && result.newWall) {
      setSize(result.newWall);
      onError('');
    } else {
      onError(result.error);
    }
  };

  return (
    <section className="wall-panel">
      <h3>새 벽</h3>
      <NumberField label="두께 (mm)" value={size.thicknessMm} onCommit={(value) => commit(value, size.heightMm)} />
      <NumberField label="높이 (mm)" value={size.heightMm} onCommit={(value) => commit(size.thicknessMm, value)} />
      <p className="hint">이제부터 그리는 벽에 적용됩니다. 이미 그린 벽은 선택해서 고칩니다.</p>
    </section>
  );
}
