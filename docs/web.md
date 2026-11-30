# 웹 버전

웹 버전은 Unity WebGL을 쓰지 않습니다. 화면은 TypeScript(React)로 만들고, 계산·규칙·저장 형식은 Unity 편집기와 같은 .NET 코어(`Assets/Scripts/Core`)를 브라우저용 WebAssembly(.NET `browser-wasm`)로 빌드해 씁니다. 방향과 코어 분리 과정은 [architecture.md](architecture.md) 9절에 있습니다.

## 현재 단계: 웹 1 (읽기 전용 평면도 뷰어)

- 브라우저에서 `.lhscene` 작업 파일을 열어 2D 평면도를 보여 줍니다.
  - 벽: 문·창 주위로 나눈 조각까지 표시합니다. 나누는 계산은 편집기와 같은 `OpeningSegmentPlanner`를 씁니다.
  - 문은 갈색, 창은 파란색으로 표시합니다.
  - 방은 다각형과 이름, 가구는 배치된 것만 점과 이름으로 표시합니다.
- 드래그로 이동, 휠로 확대·축소, "화면 맞춤" 버튼이 있습니다.
- 편집, 저장, 모바일 뷰어 export는 아직 없습니다.

## 구조

| 위치 | 역할 |
|---|---|
| `web/LH.Web.Plan` | `.lhscene`(`LhWorkStateDto`)을 평면도 데이터(`FloorPlan`)로 바꾸는 .NET 라이브러리. 코어(`core/LH.Core`)를 참조하고, JSON은 System.Text.Json 소스 생성으로 씁니다 |
| `web/LH.Web.Interop` | 브라우저용 .NET wasm 앱. `[JSExport]`로 `CoreVersion()`, `LoadPlan(text)`를 엽니다. 문자열만 주고받습니다 |
| `web/LH.Web.Tests` | `LH.Web.Plan`을 편집기의 golden 작업 파일로 검증하는 NUnit 테스트 |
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

- `npm run smoke`는 publish한 wasm 코어를 Node에서 띄워 golden 작업 파일 두 개를 읽고 벽·방·가구·문창 수를 확인합니다. 트리밍으로 코어가 깨지면 여기서 실패합니다.

## 다음 단계

- **웹 2: export** — `.lhscene`에서 모바일 뷰어 JSON을 웹에서 만듭니다. 필요한 것:
  - 문·창 카탈로그와 방 종류를 Unity 에셋에서 JSON으로 뽑는 도구
  - 불러오기 해석의 코어 이전: 벽 id, 방-벽 연결, 가구의 방 기준 상대 좌표. 지금은 `ProjectPersistence/LhWorkStateLoader.cs`와 export 프론트에 있습니다
  - golden export와 비교. 회전은 `LhExportRotationMath`라 숫자 끝자리가 다를 수 있습니다(architecture.md 9절)
- **웹 3: 편집** — 벽 그리기, 손잡이 드래그, 문·창 배치, 저장. 이미 코어로 옮긴 드래그·배치 규칙(`LinearSplitChainPlanner`, `OpeningContainerEndpointDrag`, `OpeningContainerSplitPlanner` 등)을 씁니다.
