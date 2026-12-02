import type { PlanSurfaceTexture } from './types';

// The address of a catalog picture written below public/ by the Unity catalog export.
export function catalogImageUrl(path: string): string {
  return import.meta.env.BASE_URL + path.split('/').map(encodeURIComponent).join('/');
}

interface TexturePickerProps {
  label: string;
  textures: PlanSurfaceTexture[];
  // The code in use; '' when none is set (the export then uses the scene default).
  value: string;
  onPick(code: string): void;
}

// Picture buttons for one category of materials, as the editor's material panel shows them; the code in use is
// highlighted, and a code the catalog does not list is named so it is not lost silently.
export function TexturePicker({ label, textures, value, onPick }: TexturePickerProps) {
  const known = value === '' || textures.some((texture) => texture.code === value);
  return (
    <div className="texture-picker">
      <div className="texture-picker-head">
        <span>{label}</span>
        <span className="texture-picker-value">{value === '' ? '(기본값)' : known ? value : `(목록에 없음: ${value})`}</span>
      </div>
      {textures.length === 0 ? (
        <p className="hint">카탈로그에 재질 목록이 없습니다. (web/data/lh-catalog.json)</p>
      ) : (
        <div className="texture-grid">
          {textures.map((texture) => (
            <button
              key={texture.code}
              type="button"
              className={`texture-button${texture.code === value ? ' active' : ''}`}
              title={texture.code}
              onClick={() => onPick(texture.code)}
            >
              {texture.image ? <img src={catalogImageUrl(texture.image)} alt="" loading="lazy" /> : <span className="texture-swatch" />}
              <span className="texture-code">{texture.code}</span>
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
