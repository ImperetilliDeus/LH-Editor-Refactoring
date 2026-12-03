# LH Editor Refactoring

도면·CAD 자료를 기준으로 벽과 방을 만들고 문·창·가구를 배치한 뒤, 작업 상태(`.lhscene`)를 저장하거나 모바일 뷰어용 JSON으로 내보내는 Unity 실내 공간 편집기다.
작업 전 개요는 [README.md](README.md), 구조는 [docs/architecture.md](docs/architecture.md), 구현 규칙은 [docs/conventions.md](docs/conventions.md)를 본다.

## 응답 언어

- 사용자에게 하는 모든 답변(진행 상황, 결과 보고, 질문)은 한국어로 쓴다. 코드, 파일 경로, 명령어, 식별자는 원문 그대로 둔다.
- 영어 용어는 필요할 때만 쓰고, 처음 나올 때 한국어 설명을 붙인다.

## 모델 역할 분담

- 설계·사고·분석은 Opus가 맡는다. 비자명한 작업은 Plan 모드에서 설계를 확정한 뒤 실행한다 (`opusplan`: Plan 모드는 Opus, 실행은 Sonnet).
- 코드 탐색·검색은 `Explore` 서브에이전트(Sonnet)에 맡긴다.
- 설계가 확정된 구현은 서브에이전트에 넘길 수 있다. 넘길 때 변경 파일, 동작, 완료 기준을 명시한다.

## 구조

| 위치 | 역할 |
|---|---|
| `Assets/Scenes/SampleScene.unity` | 주 편집 씬 |
| `Assets/Scripts/ModeManager.cs` | 편집 모드 상태(`EditorMode`)만 관리 |
| `Assets/Scripts/Core` | Unity 밖에서도 빌드되는 백엔드 (asmdef `LH.Core`, 테스트가 직접 참조). `Geometry`: 다각형·폴리라인·선분·Bounds XZ 계산, 벽 위 1D 구간 계산, 정점 정리, 허용 오차 상수. `Wall`: `WallData`, 분할 벽 사슬(`LinearSplitChainPlanner`), 분할점 드래그 제한·검증(`SplitPointDragRules`), 스냅(`WallSnapRules`, 웹 그리기의 수정키 없는 스냅 `WallDrawSnap`), 꼭짓점 id·병합(`WallVertexGraph`), 길이·높이 입력(`WallPropertyRules`). `Room`: `RoomData`, 방 기하·검증, 방 그리기·고르기·이동·메타데이터 규칙(`RoomEditRules`), 방 벽 목록·걸레받이 제외 규칙(`RoomWallListRules`), 벽으로 닫힌 영역에서 방 외곽선 찾기(`RoomAutoDetect`), 걸레받이 방 자격·문 구간(`BaseboardRules`), 방 그래프(`RoomBoundaryGraph`·`RoomPlanarGraph`). `Opening`: 문·창 데이터(`OpeningData`, `OpeningContainerData`, `OpeningPlacementType`), 배치 제한·벽 분할·재분배 계산(`OpeningLayoutService`, `OpeningContainerSplitPlanner`: 분할·재분배 결과 `WallSplitSide`), 새 문·창 크기(`OpeningNewSizeRules`), 문·창 추가·크기 입력·모델 변경·앞면 뒤집기 규칙(`OpeningEditRules`), 컨테이너 끝 드래그(`OpeningContainerEndpointDrag`), 길이가 바뀐 벽의 span과 문·창 재배치(`OpeningSpanChange`), 벽 세그먼트 계획(`OpeningSegmentPlanner`), 모델 부품 배치(`*OpeningLayout` → `ParametricPartPlacement`, 부품 스냅샷·늘림 `ParametricPartSnapshot`·`ParametricPartStretch`), 프로필 키·판별(`ParametricOpeningProfiles`), 프로필별 부품 재질(`ParametricOpeningPartMaterials`), 프리팹 원래 부품에서 부품 자세 계산(`ParametricOpeningSolver`, 웹 3D용), 앞면 방향(`OpeningFacing`), 난간 배치, 부품 늘림·크기 규칙, 모델별 배치(`*Geometry`). `Furniture`: 하자 코드 데이터·규칙(`FurnitureDefects`, `LhDefectCodeModels`), 카탈로그 규칙, 배치 계산, 배치 규칙(`FurniturePlacementRules`: 위치 목록, 새 가구 크기·위치, 방 선택, 유효성), 하자 패널 규칙(`FurnitureDefectRules`), 방 포함 규칙. `Overlay`: 도면 그림 보정 데이터·계산(`DrawingOverlayData`, `DrawingOverlayCalibrationService`). `Serialization`: `JsonUtility`와 같은 텍스트를 쓰고 읽는 `LhJson`(숫자 표기 `JsonNumberFormat`), 파일 텍스트 `LhJsonText`(UTF-8 BOM). `Import`: DWG/DXF를 `Stream`으로 읽어 벽 선분을 만드는 `CadWallParser`(ACadSharp 사용), `CadWallSegments`, 평면도 그림의 밝기 배열에서 벽 중심선·두께와 문·창 틈을 찾는 `RasterWallRecognizer`. `Persistence`: `.lhscene` DTO(`LhWorkStateSchema`), 씬 스냅샷(`LhWorkStateSceneSnapshot`)에서 저장 상태를 만드는 `LhWorkStateAssembler`, 장면 없이 편집기의 불러오기를 재현하는 `LhWorkStateLoadReplay`와 그것으로 저장 스냅샷을 만드는 `LhWorkStateSaveSnapshotBuilder`(웹 저장용), 가구 방 보정(`LhWorkStateFurnitureRooms`), 벽이 바뀔 때 방 벽 id 교체(`LhWorkStateRoomWallIds`), 불러오기 전처리(`LhWorkStateNormalizer`: 겹친 벽 병합·방 벽 id·꼭짓점 id, `LhWorkStateOpenings`: 문·창 종류·키). `Export`(네임스페이스 `LH.Export`·`LH.Schema`): 모바일 뷰어 export DTO(`LhSceneSchema`), 씬 스냅샷(`LhSceneExportSnapshot`)에서 export를 만드는 `LhSceneExportAssembler`·`LhSurfaceMesh`, 회전 주입(`ILhExportRotationMath`, 관리 구현 `LhExportRotationMath`), 검증(`LhSceneExportValidator`), 카탈로그 렌더러 상자로 가구 바운드·바닥 사각형·겹침(`LhWebFurnitureGeometry`), 장면 없이 작업 상태에서 스냅샷을 만드는 `LhWorkStateExportSnapshotBuilder`(웹 export용, 카탈로그 데이터 `LhWebCatalogData`), 웹 가구 모델용 GLB 쓰기 `LhGlbWriter` |
| `Assets/Scripts/Common` | Unity 전용 공용 계층 (asmdef `LH.Common`). `Platform`: 파일 열기·저장 대화상자(`NativeFileDialog`) |
| `Assets/Scripts/Input` | Unity Input System 입력을 편집 입력 프레임으로 변환 |
| `Assets/Scripts/Draw/Wall` | 벽 작성·편집, 핸들, 스냅, opening(문·창) |
| `Assets/Scripts/Room` | 방 생성·편집 화면, 매니저, 패널, 방 그래프 어댑터(`RoomGraphUtility`). 계산은 `Core/Room` |
| `Assets/Scripts/Overlay` | 이미지·PDF 도면 오버레이 import·보정 화면·표시. 보정 계산은 `Core/Overlay` |
| `Assets/Scripts/Import` | DWG/DXF 가져오기 화면·팝업, 파일 열기(`CadWallImportService`), 선분으로 벽 생성. 도면 해석은 `Core/Import` |
| `Assets/Scripts/Furniture` | 가구 카탈로그·배치·인스턴스 메타데이터 |
| `Assets/Scripts/ProjectPersistence` | `.lhscene` 작업 상태 저장·로드 |
| `Assets/Scripts/Export` | 모바일 뷰어용 JSON export |
| `Assets/Editor` | 프리팹 생성기 등 Editor 전용 도구 |
| `Assets/Tests/Editor` | EditMode 테스트 (asmdef `LH.Editor.Tests`, 고정 데이터는 `Fixtures`) |
| `Assets/ThirdParty` | ACadSharp, CSUtilities, Paroxe PDFRenderer 등 외부 라이브러리 |
| `core/` | `Assets/Scripts/Core`를 Unity 없이 빌드하는 .NET 솔루션. `UnityShim`(코어가 쓰는 `Vector2`·`Vector3`·`Mathf`·`Bounds`만 Unity와 같은 계산식으로 구현), `LH.Core`, `LH.Core.Tests`(Unity 기하 EditMode 테스트를 .NET에서 실행) |
| `tools/FurnitureAuthoringTool` | 가구 manifest 작성 WPF 도구 (자체 sln·tests) |
| `web/` | 웹 버전(`docs/web.md`). `data/lh-defect-codes.json`: LH 서버 하자 코드 스냅샷(`npm run fetch:defects`). `data/lh-catalog.json`: Unity 에셋에서 뽑은 카탈로그(메뉴 `LH/Web/Export Catalog Data`, `WebCatalogDataTests`가 동기화 확인). `app/public/catalog`: 같은 내보내기가 쓰는 가구 썸네일·재질 그림. `LH.Web.Plan`: `.lhscene` → 평면도 데이터·export(`SceneExporter`), 벽·문·창 편집 세션(`EditSession`, 명령 `EditApi`), `LH.Web.Interop`: 코어의 브라우저 wasm 빌드(`[JSExport]`, ACadSharp 포함), `LH.Web.Tests`, `LH.Web.Bench`: `RecognitionSamples/`의 평가 자료로 벽 인식 정확도 채점, `app`: Vite + React + TypeScript 화면(3D 보기는 three.js, 가구 모델은 카탈로그 내보내기가 만든 `public/catalog/models/*.glb`). `global.json`으로 .NET 10 SDK 고정. `Assets` 밖이라 Unity가 가져오지 않음 |
| `docs/` | 요구사항·아키텍처·인터페이스·스키마 문서. `docs/superpowers`, `.agents`는 설계·계획 기록 |

- Unity `6000.0.66f2`, URP 17.0.4, Input System 1.17.0, Unity Test Framework 1.6.0.
- `WorkStates/`, `RecognitionSamples/`(웹 벽 인식 평가 자료), `_library_backups/`, `.worktrees/`, `.superpowers/`는 Git 제외 대상인 로컬 작업물이다.

## 실행·검증

| 목적 | 방법 |
|---|---|
| Editor 실행 | Unity Hub에서 `6000.0.66f2`로 열고 `Assets/Scenes/SampleScene.unity` Play |
| 빠른 컴파일 확인 | `dotnet build Assembly-CSharp.csproj -nologo` (csproj는 Unity가 생성하므로 Editor에서 한 번 연 뒤 사용) |
| 코어의 Unity 비의존 확인 | `dotnet build core/LH.Core.sln -nologo`, `dotnet test core/LH.Core.Tests -nologo` (Editor를 열어 둔 채로도 실행 가능) |
| EditMode 테스트 (GUI) | Window > General > Test Runner > EditMode > Run All |
| EditMode 테스트 (CLI, Editor를 닫은 상태) | `& "C:\Program Files\Unity\Hub\Editor\6000.0.66f2\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs\EditModeResults.xml -logFile Logs\EditModeTests.log` |
| FurnitureAuthoringTool | `tools/FurnitureAuthoringTool/README.md` 참고 |
| 웹 버전 빌드·테스트 | `dotnet build web/LH.Web.sln -nologo`, `dotnet test web/LH.Web.Tests -nologo`, `web/app`에서 `npm run build:core`, `npm run smoke`, `npm run build` (실행은 `npm run dev`). 코어 파일을 바꾸면 이것도 돌린다 |

- 같은 프로젝트를 Editor로 열어 둔 채 batchmode를 실행하면 잠금 때문에 실패한다.
- `WorkStateGoldenTests`는 `.lhscene` 재저장과 export 출력을, `ParametricOpeningLayoutGoldenTests`는 문·창 모델 11종의 크기 조정 결과(부품 표시 여부·위치·회전·스케일)를 `Assets/Tests/Editor/Fixtures/Golden/`의 기대 파일과 바이트 단위로 비교한다. 실패하면 실제 출력이 `Logs/GoldenActual/`에 남는다. 출력 변경이 의도된 것일 때만 기대 파일을 지우고 다시 실행해 새로 만든 뒤, Git diff를 검토하고 커밋한다. 리팩터링 중의 golden 실패는 동작이 바뀌었다는 뜻이다.
- `Assets/Scripts/Core`의 코드는 `UnityEngine` 중 shim(`core/UnityShim`)이 제공하는 멤버만 쓴다. `Transform`, `Debug`, `MonoBehaviour` 같은 엔진 타입을 쓰면 `core` 빌드가 깨진다. shim에 멤버를 추가할 때는 Unity 공개 C# 소스와 같은 계산식으로 구현하고, 해당 코드의 테스트를 `LH.Core.Tests`에도 링크해 양쪽 결과를 맞춘다. 코어 파일을 바꾸면 위 `core` 빌드·테스트도 돌린다.
- 기능은 프론트(`Assets/Scripts/<기능>`: MonoBehaviour·화면·입력·어댑터)와 백엔드(`Assets/Scripts/Core/<기능>`: 데이터·순수 규칙)로 나눈다. 새 계산 로직은 MonoBehaviour가 아니라 데이터를 받게 만들어 백엔드에 둔다. 자세한 규칙은 `docs/architecture.md` 9절.
- 작업을 마치면 컴파일 결과(오류·경고 수)와 관련 EditMode 테스트 결과를 보고한다. 실행하지 못한 검증은 하지 못했다고 명시한다.

## 코딩 규칙

기존 코드의 관례를 따른다. 주변 파일과 다르게 쓰지 않는다.

- 여는 중괄호는 다음 줄(Allman), 들여쓰기 4칸(JSON·YAML 2칸). 기존 파일의 줄끝과 인코딩을 유지하고, 새 파일은 LF·UTF-8로 만든다.
- 이름: private 필드·`[SerializeField]` 필드는 접두사 없는 camelCase(`registeredButtons`, `initialMode`), 타입·메서드·속성·이벤트는 PascalCase, 상수는 PascalCase. 문자열 비교는 리터럴을 왼쪽에 둔다.
- 코드 주석은 주변 파일의 언어를 따른다(현재 코드 주석은 대부분 영어). 이유가 비자명한 곳에만 단다.
- 단계 번호(Step 1, 2…) 같은 작업 이력성 주석은 넣지 않는다.
- 책임 분리와 이벤트 규칙은 [docs/conventions.md](docs/conventions.md)를 따른다: geometry 계산과 UI 반영 분리, 구독은 `Awake`·초기화에서 하고 해제는 `OnDestroy`에서, 큰 갱신은 dirty flag·`MarkDirty()` 우선.

## 문서

- 장기 산출물 문서는 한국어로 쓴다. `docs/superpowers`의 specs·plans는 근거 자료일 뿐 최종 산출물이 아니다.
- 사용자 체감 변경이 있으면 최소한 `README.md`, `docs/workflows.md`, `docs/operations.md`를 함께 갱신한다.
- 저장(`.lhscene`)·export 스키마를 바꾸면 `docs/work-state-save-load.md`, `docs/export.md`, `docs/mobile-viewer-schema-v2*.md`도 맞춘다.

## Unity 작업 시 주의

- 에셋을 만들거나 옮기거나 지울 때 `.meta` 파일도 함께 처리한다. 기존 `.meta`의 GUID를 바꾸면 씬·프리팹 참조가 끊어진다.
- 씬(`.unity`)·프리팹(`.prefab`)·에셋 YAML은 직접 편집을 최소화하고, 필요하면 변경 내용을 설명해 Editor에서 확인하도록 안내한다.
- `Library/`, `Temp/`, `Logs/`, `*.csproj`, `*.slnx` 등 Unity가 생성하는 파일은 수정하지 않는다.
- 작업 트리에 사용자가 작업 중인 미커밋 변경이 있을 수 있다. 맡은 범위 밖의 변경은 되돌리거나 덮어쓰지 않는다.

## 하지 말 것

- `Assets/ThirdParty`(ACadSharp, CSUtilities, Paroxe, Plugins)와 `Assets/TextMesh Pro`는 수정하지 않는다. 필요하면 변경 요청 사항으로 보고한다.
- `.lhscene` 저장 형식과 모바일 뷰어 export JSON 계약을 하위 호환 없이 바꾸지 않는다. 기존 작업 파일과 모바일 뷰어가 읽을 수 있어야 하며, 바꿔야 하면 먼저 보고한다.
- 뷰어 쪽 프리팹이 참조하는 스크립트의 `.meta` GUID를 바꾸지 않는다.
- 비밀값(서버 인증 정보, 토큰 등)을 소스·로그·Git에 남기지 않는다.
