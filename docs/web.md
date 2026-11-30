# 웹 버전

웹 버전은 Unity WebGL을 쓰지 않습니다. 화면은 TypeScript(React)로 만들고, 계산·규칙·저장 형식은 Unity 편집기와 같은 .NET 코어(`Assets/Scripts/Core`)를 브라우저용 WebAssembly(.NET `browser-wasm`)로 빌드해 씁니다. 방향과 코어 분리 과정은 [architecture.md](architecture.md) 9절에 있습니다.

## 현재 단계: 웹 2 (평면도 뷰어 + 모바일 뷰어 export)

웹 1에서 만든 평면도 뷰어에 export를 더했습니다. 편집과 저장은 아직 없습니다.

### 평면도 (웹 1)

- 브라우저에서 `.lhscene` 작업 파일을 열어 2D 평면도를 보여 줍니다.
  - 벽: 문·창 주위로 나눈 조각까지 표시합니다. 나누는 계산은 편집기와 같은 `OpeningSegmentPlanner`를 씁니다.
  - 문은 갈색, 창은 파란색으로 표시합니다.
  - 방은 다각형과 "이름 (방 종류)", 가구는 배치된 것만 점과 그 아래 이름으로 표시합니다.
- 드래그로 이동, 휠로 확대·축소, "화면 맞춤" 버튼이 있습니다.

### export (웹 2)
- "내보내기 (legacy)"와 "내보내기 (extended)"는 편집기의 export와 같은 JSON을 `<파일명>.legacy.json`·`<파일명>.extended.json`으로 내려받습니다. legacy는 모바일 뷰어가 읽는 기본 형식입니다.
- legacy export 경고와 검증 결과는 오른쪽 패널에 보입니다. 검증에 실패하면 편집기처럼 파일을 만들지 않습니다.
- 동작 방식:
  - 코어의 `LhWorkStateExportSnapshotBuilder`가 편집기의 불러오기(edit 모드)를 데이터만으로 재현합니다. 검증, 겹친 벽 병합, 벽 이름 `wall{NN}`, 문·창 조각과 대표 조각 id, 수동 방만 남기기, 문·창 방향, 가구의 방과 하자 코드가 여기에 들어갑니다.
  - 그 결과로 편집기가 장면에서 읽는 것과 같은 `LhSceneExportSnapshot`을 만들고, 같은 `LhSceneExportAssembler`로 JSON을 씁니다.
- Unity 에셋에만 있는 값은 `web/data/lh-catalog.json`에서 읽습니다. 웹 빌드에 리소스로 들어갑니다.
  - 문·창 카탈로그
  - 가구 카탈로그와 프리팹 렌더러 범위
  - 방 종류 코드
  - SampleScene의 기본 텍스처·벽 높이·자동 방 설정

### 편집기 export와 다른 점
- 회전은 관리 코드(`LhExportRotationMath`)로 계산하므로 숫자 끝자리가 다를 수 있습니다. golden 기준 상대 오차는 1e-3 이내입니다.
- 가구가 속한 방은 프리팹 렌더러 범위를 카탈로그에 담아 같은 규칙으로 판정합니다. 메시가 바뀌면 카탈로그를 다시 뽑아야 합니다.
- golden export는 테스트에서 기본 텍스처가 없는 상태로 만들어졌습니다. 웹은 실제 편집기처럼 SampleScene의 기본값(`F001`, `W001 1`, `C001`)을 씁니다. 비교 테스트만 기본값을 끄고 돌립니다.
- 편집기 Play 모드에서만 생기는 차이는 재현하지 않습니다. 예를 들어 문·창이 있는 벽의 대표 조각이 프레임 끝 삭제 때문에 달라지는 경우가 있습니다.

## 카탈로그 데이터 다시 뽑기

문·창·가구 카탈로그, `RoomType.asset`, SampleScene의 RoomManager·DrawManager 값을 바꾸면 다음을 합니다.

1. Unity 메뉴 `LH/Web/Export Catalog Data`를 실행하면 `web/data/lh-catalog.json`이 갱신됩니다. Editor를 닫은 상태에서는 `Unity.exe -batchmode -quit -projectPath . -executeMethod LhWebCatalogExporter.ExportFromMenu`로도 됩니다.
2. 바뀐 파일을 커밋합니다. 잊으면 EditMode 테스트 `WebCatalogDataTests`가 실패해 알려 줍니다.
3. 웹은 `npm run build:core`로 다시 빌드합니다.

- 방 종류 코드는 편집기가 실행 중 LH 서버에서 받아 `RoomType.asset`에 덮어씁니다. 웹은 커밋된 에셋 값을 씁니다.

## 구조

| 위치 | 역할 |
|---|---|
| `web/LH.Web.Plan` | `.lhscene`(`LhWorkStateDto`)을 평면도 데이터(`FloorPlan`)로 바꾸는 .NET 라이브러리. 코어(`core/LH.Core`)를 참조하고, JSON은 System.Text.Json 소스 생성으로 씁니다 |
| `web/LH.Web.Plan/SceneExporter.cs` | `.lhscene` → legacy/extended export. 카탈로그 데이터는 임베디드 리소스 |
| `web/LH.Web.Interop` | 브라우저용 .NET wasm 앱. `[JSExport]`로 `CoreVersion()`, `LoadPlan(text)`, `ExportScene(text, mode)`를 엽니다. 문자열만 주고받습니다 |
| `web/LH.Web.Tests` | 평면도와 export를 편집기의 golden 작업 파일·export로 검증하는 NUnit 테스트 |
| `web/data/lh-catalog.json` | Unity 에셋에서 뽑은 카탈로그 데이터(`LhWebCatalogData`) |
| `web/app` | Vite + React + TypeScript 화면. `src/core/lhCore.ts`가 wasm 코어를 한 번만 띄우고, `src/plan/PlanCanvas.tsx`가 Canvas로 그립니다 |
| `web/global.json` | `web/` 아래에서만 .NET 10 SDK를 쓰게 고정합니다. `core/`와 Unity에는 영향이 없습니다 |

- `web/`는 `Assets` 밖에 있어 Unity가 가져오지 않습니다. 코어 파일은 `core/LH.Core` 프로젝트를 거쳐 링크로만 씁니다.
- 코어의 `LhJson`이 DTO 필드를 리플렉션으로 읽기 때문에, wasm 빌드는 `LH.Core`·`LH.UnityShim`을 트리밍(사용하지 않는 코드 제거)에서 통째로 보존합니다.

## 준비

- .NET 10 SDK (`winget install Microsoft.DotNet.SDK.10`), wasm 도구 (`dotnet workload install wasm-tools`)
- Node.js 22 이상 (현재 24.22에서 확인)

## 빌드·실행

```powershell
cd web/app
npm install          # 처음 한 번
npm run build:core   # .NET wasm 코어를 publish 해 public/lhcore 에 복사 (코어나 web/*.cs 를 바꾼 뒤마다)
npm run dev          # 개발 서버 (표시되는 주소를 브라우저로 열기)
npm run build        # 타입 검사 + 배포용 빌드 (dist/)
```

- PowerShell에서 "스크립트를 실행할 수 없으므로 npm.ps1 파일을 로드할 수 없습니다"가 나오면 실행 정책 때문입니다. `npm.cmd run dev`처럼 `npm.cmd`로 실행하거나, `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`로 현재 사용자만 허용합니다.
- `npm run dev` 뒤 화면 위쪽 ".lhscene 열기"로 파일을 고릅니다. 예제는 `Assets/Tests/Editor/Fixtures/Golden/real-0805.lhscene`.
- `dist/`는 정적 파일만이라 아무 정적 웹 서버에 올려도 됩니다. `.wasm`은 `application/wasm`으로 내보내야 합니다.

## 검증

```powershell
dotnet build web/LH.Web.sln -nologo
dotnet test web/LH.Web.Tests -nologo
cd web/app; npm run build:core; npm run smoke; npm run build
```

- `npm run smoke`는 publish한 wasm 코어를 Node에서 띄워 golden 작업 파일 두 개를 읽고, 벽·방·가구·문창 수와 legacy·extended 내보내기를 확인합니다. 트리밍으로 코어가 깨지면 여기서 실패합니다.
- 코어 쪽 `WorkStateExportFromDataTests`(Unity EditMode와 `core/LH.Core.Tests` 양쪽에서 실행)와 웹 `SceneExporterTests`가 데이터만으로 만든 export를 golden과 비교합니다.

## 다음 단계

- **웹 3: 편집** — 벽 그리기, 손잡이 드래그, 문·창 배치, 저장. 이미 코어로 옮긴 드래그·배치 규칙(`LinearSplitChainPlanner`, `OpeningContainerEndpointDrag`, `OpeningContainerSplitPlanner` 등)을 씁니다.
