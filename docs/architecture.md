# 시스템 아키텍처 설계서

## 1. 개요

LH Editor Refactoring은 Unity 기반 실내 공간 편집기입니다. 핵심 편집 모델은 벽, 방, 문/창 opening, 가구, 도면 오버레이이며, 최종 결과는 작업 상태 파일(`.lhscene`) 또는 모바일 뷰어용 JSON으로 저장됩니다.

설계의 중심은 다음 네 가지 경계입니다.

- 편집 입력 계층: 사용자 입력을 현재 편집 모드의 명령으로 변환합니다.
- 도메인 편집 계층: 벽, 방, opening, 가구를 씬 오브젝트와 데이터 모델로 유지합니다.
- 영속화 계층: 작업 상태 저장/로드와 외부 export를 분리합니다.
- 저작/연동 계층: DWG/PDF import와 FurnitureAuthoringTool 산출물을 편집 모델에 연결합니다.

## 2. 시스템 컨텍스트

```mermaid
flowchart LR
    User["사용자"] --> Unity["Unity LH Editor"]
    Dwg["DWG/DXF 파일"] --> Unity
    PdfImage["PDF/PNG/JPG 도면"] --> Unity
    FurnitureTool["FurnitureAuthoringTool"] --> Patch["가구 manifest/patch 산출물"]
    Patch --> Unity
    Unity --> WorkState[".lhscene 작업 상태"]
    Unity --> ExportJson["모바일 뷰어용 JSON"]
    ExportJson --> Viewer["Mobile Viewer / RN 연동"]
```

## 3. 주요 모듈

| 모듈 | 경로 | 책임 |
|---|---|---|
| 입력 | `Assets/Scripts/Input` | Unity Input System, 포인터/키보드 상태, UI hit 여부를 `EditorInputFrame`으로 변환합니다. |
| 코어 | `Assets/Scripts/Core` | asmdef `LH.Core`. Unity 밖(`core/LH.Core.sln`)에서도 빌드되는 백엔드입니다. `Geometry`(다각형·폴리라인·선분·Bounds XZ 계산, 벽 위 1D 구간 계산, 정점 정리, 허용 오차), `Wall`(`WallData`), `Room`(`RoomData`, 방 기하·검증, 방 그래프), `Opening`(문·창 데이터 `OpeningData`·벽 선 데이터 `OpeningContainerData`, 종류 `OpeningPlacementType`, 배치 제한·빈 구간·벽 분할 계산, 프로필 키와 판별, 앞면 방향, 난간 배치, 부품 늘림·크기 규칙, 모델별 배치 `*Geometry`)을 담습니다. `WallOpening`·`WallOpeningContainer`는 이 데이터를 들고 화면과 연결만 합니다. |
| 공용 | `Assets/Scripts/Common` | asmdef `LH.Common`. Unity 전용 `Platform`(`NativeFileDialog`: Editor 파일 패널과 Windows 빌드용 PowerShell 대화상자)을 기능 간에 공유합니다. |
| 모드 | `ModeManager.cs` | `EditorMode` 전환, 모드 버튼 바인딩, legacy room mode 정규화를 담당합니다. |
| 벽 편집 | `Assets/Scripts/Draw/Wall` | 벽 생성/선택/삭제, 스냅, 핸들(벽 이동의 유일한 경로), opening, Top view 렌더링을 담당합니다. 벽 선택은 `DetailEdit` 단일 선택입니다. Undo/Redo는 제거되었습니다. 핸들 이미지 뷰는 `Draw/Wall/View/VertexHandleViews`(`HandleManager` 소유), opening 마커 갱신 판단은 `Draw/Wall/View/OpeningMarkerViews`(`WallOpeningPlacementManager` 소유)가 맡습니다. |
| 방 편집 | `Assets/Scripts/Room` | 방 생성, 방 폴리곤 검증, 벽 연결, 가상 경계, 방 메타데이터를 담당합니다. |
| 도면 오버레이 | `Assets/Scripts/Overlay` | 이미지/PDF import, 보정, 월드 좌표 변환, 오버레이 표시를 담당합니다. |
| CAD import | `Assets/Scripts/Import` | ACadSharp 기반 DWG/DXF 파싱, 레이어 선택, 벽 오브젝트 생성을 담당합니다. |
| 가구 | `Assets/Scripts/Furniture` | 카탈로그 기반 가구 선택, 프리팹 배치, 방 귀속, defect tuple 보관을 담당합니다. |
| 저장/로드 | `Assets/Scripts/ProjectPersistence` | `.lhscene` 작업 상태 DTO 생성, 검증, 복원을 담당합니다. |
| Export | `Assets/Scripts/Export` | LH 모바일 뷰어용 legacy/extended JSON DTO 생성을 담당합니다. |
| UI | `Assets/Scripts/UI` | 씬 계층 트리, 재질 선택, 팝업, 단위 표시 등 편집 UI 보조 기능을 담당합니다. |
| 외부 도구 | `tools/FurnitureAuthoringTool` | 가구 manifest 작성/검증과 향후 patch build 파이프라인을 담당합니다. |

## 4. 컴포넌트 관계

```mermaid
flowchart LR
    Input["EditorInputManager"] --> Mode["ModeManager"]
    Mode --> WallEdit["Wall Editing"]
    Mode --> RoomEdit["Room Authoring"]
    Mode --> FurnitureEdit["Furniture Placement"]
    Mode --> OverlayEdit["Drawing Overlay"]
    Mode --> ViewMode["Top / Perspective View"]

    WallEdit --> WallCore["Wall / WallData / WallObjectFactory"]
    WallCore --> HandleSnapUndo["HandleManager / SnapManager"]
    WallCore --> Opening["Door / Window Opening"]
    WallCore --> TopView["TopViewRenderManager"]

    RoomEdit --> RoomCore["Room / RoomData / RoomGraphUtility"]
    WallCore --> RoomCore
    Opening --> WallCore

    FurnitureEdit --> Catalog["FurnitureCatalog"]
    Catalog --> Prefabs["Furniture Prefabs"]
    FurnitureEdit --> FurnitureInstance["FurnitureInstance"]
    RoomCore --> FurnitureEdit

    Dwg["DWG/DXF"] --> CadImport["CadWallImportService"]
    CadImport --> DwgImporter["DwgWallImporter"]
    DwgImporter --> WallCore

    Drawing["PDF/Image"] --> OverlayImport["DrawingOverlayImportController"]
    OverlayImport --> OverlayEdit
    OverlayEdit --> OverlayRuntime["DrawingOverlayRuntime"]

    WallCore --> WorkState["LhWorkStateBuilder"]
    RoomCore --> WorkState
    FurnitureInstance --> WorkState
    WorkState --> Loader["LhWorkStateLoader"]

    WallCore --> Export["LhSceneExportBuilder"]
    RoomCore --> Export
    FurnitureInstance --> Export
    Export --> Schema["LH.Schema DTO"]
```

## 5. 데이터 소유권

| 데이터 | 주 소유자 | 저장 대상 | Export 대상 |
|---|---|---|---|
| 벽 geometry, height, thickness, vertex id | `Wall`, `WallData` | 예 | 예 |
| 문/창 opening | `WallOpeningContainer`, `WallOpening` | 예 | 예 |
| 방 polygon, room code, texture code | `Room`, `RoomData` | 예 | 예 |
| 가구 배치 transform, code, defect tuple | `FurnitureInstance` | 예 | 예 |
| 도면 오버레이 문서/보정값 | `DrawingOverlayManager`, `DrawingOverlayRuntime`(계산은 `Core/Overlay`) | 아니오(결정) | 아니오 |
| 모바일 business element | Export adapter | 부분 구현 | 후속 과제 |

작업 상태(`.lhscene`)는 편집 재개를 위한 내부 상태이고, export JSON은 외부 모바일 뷰어 계약입니다. 두 계약은 같은 데이터에서 만들어지지만 서로 다른 목적을 가지므로 DTO를 분리해야 합니다.

## 6. 주요 흐름

### 6.1 입력 처리

```text
Unity Input System
-> UnityEditorInputProvider
-> EditorInputManager
-> EditorInputFrame
-> 현재 EditorMode의 IEditorModeInputHandler
```

### 6.2 벽 작성

```text
Default 모드
-> DrawManager
-> WallToolController / WallToolRuntime
-> SnapManager
-> WallObjectFactory
-> Wall / WallData 생성
-> HandleManager 등록
-> TopViewRenderManager 갱신
```

### 6.3 DWG/DXF 가져오기

```text
파일 선택
-> CadWallImportService.LoadAvailableLayers (경로 확인, FileStream -> CadWallParser)
-> 레이어/스케일 선택
-> CadWallImportService.Parse (FileStream -> CadWallParser.Parse, 도면을 한 번만 읽음)
-> CadWallSegment 목록 (CadWallSegments.CenterAtOrigin)
-> DwgWallImportSceneApplier
-> WallObjectFactory로 벽 생성
-> HandleManager / RoomManager 갱신
```

### 6.4 도면 오버레이

```text
DrawingOverlayImportController
-> 이미지 로드 또는 PDF 첫 페이지 렌더링
-> DrawingOverlayManager.BeginCalibration
-> OverlayCalibrationPanel / Preview
-> DrawingOverlayCalibrationService.TrySolve
-> DrawingOverlayRuntime.SetDocument
```

- 보정 데이터(`DrawingOverlayData`)와 계산(`DrawingOverlayCalibrationService`)은 `Core/Overlay`에 있어 웹도 같은 계산을 씁니다. 그림 읽기·PDF 그리기·화면은 프론트(편집기는 Paroxe, 웹은 pdf.js)입니다.

### 6.5 저장/로드

```text
저장: LhWorkStateBuilder(씬 -> LhWorkStateSceneSnapshot) -> LhWorkStateAssembler -> LhWorkStateDto -> LhWorkStateJson.Write(Stream) -> .lhscene
로드: .lhscene -> LhWorkStateJson.Read(Stream) -> LhWorkStateLoader -> 벽/방/가구 복원 -> UI 갱신
파일 텍스트: LhJsonText (UTF-8 + BOM으로 쓰고, BOM 유무와 관계없이 읽음)
```

### 6.6 Export

```text
LhSceneExporter
-> WallHierarchyUtility.CollectWalls
-> RoomManager.RefreshAllRooms
-> LhSceneExportBuilder (씬 -> LhSceneExportSnapshot)
-> LhSceneExportAssembler (회전: UnityExportRotationMath)
-> LH.Schema DTO
-> LhJson
-> JSON 파일
```

## 7. 외부 의존성

| 의존성 | 용도 |
|---|---|
| Unity Input System `1.17.0` | 편집 입력 처리 |
| Unity UGUI `2.0.0` | 런타임 UI |
| URP `17.0.4` | 렌더링 파이프라인 |
| Unity Test Framework `1.6.0` | Editor 테스트 |
| ACadSharp | DWG/DXF 파싱 |
| Paroxe PDFRenderer | PDF 도면 렌더링 |
| TextMesh Pro | UI 텍스트 |
| .NET 7 WPF | FurnitureAuthoringTool |

## 8. 현재 한계

- Export v2의 `elements`, `defectCatalog`, 명시적 room-owned selectable target은 아직 구현 근거가 부족합니다.
- 도면 오버레이는 보정 결과가 work state에 저장되지 않습니다.
- `DrawingOverlaySceneBootstrap`, `DwgWallImporter`는 UI, OS interop, 처리, scene apply 책임이 커서 분리 필요성이 있습니다.
- FurnitureAuthoringTool은 manifest 작성까지는 가능하지만 Unity Build Worker와 LH Editor 런타임 패치 로더가 미완입니다.
- 복잡한 3D wall join/miter mesh는 후속 설계가 필요합니다.
- 자동 room split/merge는 현재 주요 사용자 흐름이 아니므로 보류 또는 feature flag 대상입니다.

## 9. 웹 버전 방향과 코어 분리

웹 버전은 Unity WebGL을 쓰지 않습니다. 화면·입력·편집 상호작용은 TypeScript로 새로 만들고, 기하 계산·규칙·저장/export는 Unity에 의존하지 않는 .NET 코어 하나로 모아 데스크톱(Unity)과 웹(.NET `browser-wasm` + `[JSExport]`)이 함께 씁니다. 규칙을 두 언어로 따로 유지하지 않기 위해서입니다.

코어 분리는 기능 단위로 진행합니다. 각 단계에서 그 기능의 죽은 코드·중복을 먼저 지우고, 데이터와 순수 규칙을 백엔드로 옮기고, Unity 쪽에는 화면·입력·변환 어댑터만 남깁니다. 단계마다 `.lhscene`과 export 출력이 바뀌지 않아야 합니다.

| 단계 | 내용 | 상태 |
|---|---|---|
| 1 | 기준 출력(golden) 테스트 | 완료 |
| 2 | 코어 asmdef(`LH.Core`)와 Unity 밖 빌드(`core/`), Unity 호환 shim | 완료 |
| 3 | 방 + 벽 데이터: `WallData`, `RoomData`, 방 기하·검증, 방 그래프(`RoomBoundaryGraph`·`RoomPlanarGraph`)를 백엔드로 | 완료 |
| 4a | 벽·opening 1차: 죽은 코드 제거, 동일 중복 통합(`SegmentXZ.ClosestPoint`, `ParametricOpeningProfiles`), 이미 순수한 opening 규칙을 `Core/Opening`으로 이동 | 완료 |
| 4b | opening 데이터 모델(`OpeningData`)과 벽 선 데이터(`OpeningContainerData`) 도입, opening 종류 enum(`OpeningPlacementType`) 독립, 레이아웃·분할 계산(`OpeningLayoutService`, `OpeningContainerSplitPlanner`, `OpeningSizeLimits`)을 백엔드로 | 완료 |
| 4c-1 | 벽 선을 문·창 주위 세그먼트로 나누는 계획(`OpeningSegmentPlanner`)을 백엔드로. 재구성과 드래그 미리보기가 같은 계산을 씀 | 완료 |
| 4c-2 | 문·창 모델 부품 배치를 데이터(`ParametricPartPlacement` 목록)로: 흰 문 3종, 현관문, 흰 두 짝 창, 환기창 2형, 팬트리, 입면 분할 창, 3연동 미닫이 | 완료 |
| 4c-3 | 루버 환기창 2종·난간·일반 부품 늘림의 계산을 백엔드로(`ParametricPartSnapshot`, `ParametricPartStretch`, `ApartmentVent*OpeningLayout`, `RailingBarLayout`). 부품 복제·캐시·Transform 쓰기·재질은 프론트 | 완료 |
| 4c-4 | `WallOpeningPlacementManager`의 순수 판단을 백엔드로: 인접 벽과의 재분배 분할·끝점 선택과 바깥 분할점 제약(`OpeningContainerSplitPlanner`), 새 문·창 크기(`OpeningNewSizeRules`, 카탈로그 값은 `OpeningSizeDefinition`), 방향 판정(`OpeningFacing.ResolveFlipped`), 벽 중점 거리(`SegmentXZ.MidpointDistanceAlong`). 오브젝트 생성·파괴·레이캐스트·UI·핸들 갱신은 프론트. partial을 협력 클래스로 쪼개는 구조 분해는 하지 않음 | 완료 |
| 4c-5 | `HandleManager`: 드래그 특성 테스트(`HandleManagerDragTests`, 19개)를 먼저 고정한 뒤 순수 판단을 백엔드로. 점 검사(`PointXZ`, `SegmentXZ.ConstrainToInterior`), 분할 벽 사슬 요소와 분할점 이동 구간(`LinearChainElementData`, `LinearSplitChainPlanner`), 컨테이너 끝 드래그(`OpeningContainerEndpointDrag`). 가까운 꼭짓점 찾기 3벌을 하나로. 핸들 UI·입력·씬 순회·적용은 프론트 | 완료 |
| 5 | 가구: 특성 테스트(`FurnitureBehaviourTests`)를 먼저 고정한 뒤, 하자 코드 규칙(`FurnitureDefects`, 저장·로드·export·패널·배치의 복사본 통합), 카탈로그 규칙(`FurnitureCatalogRules`), 배치 계산(`FurniturePlacementMath`), 방 바닥 다각형·포함 규칙(`FurnitureRoomMembership`)을 `Core/Furniture`로. 하자 코드 모델과 `FurnitureDefectCatalogEntry`도 Core로 이동. 레이캐스트·물리·UI·상태 머신은 프론트 | 완료 |
| 6a | 직렬화: `JsonUtility`와 바이트 단위로 같은 JSON을 쓰고 읽는 `LhJson`(`Core/Serialization`)으로 저장·export를 교체. 저장·export DTO(`LhWorkStateSchema`, `LhSceneSchema`)를 `Core/Persistence`·`Core/Export`로 이동. `LhJsonCompatibilityTests`가 golden·난수 float 26만 개·문자열·null·읽기 규칙을 `JsonUtility`와 비교 | 완료 |
| 6b | 작업 상태 저장: `LhWorkStateBuilder`는 씬을 `LhWorkStateSceneSnapshot`으로 읽기만 하고, 저장 규칙(벽 선 대표 id, 짧은 벽 제외, 텍스처, opening 정렬, 하자 방 코드)은 `LhWorkStateAssembler`, 저장 다각형 기준 가구 방 보정은 `LhWorkStateFurnitureRooms`가 맡음 | 완료 |
| 6c | export: 특성 테스트(`LhSceneExportBehaviourTests`, 50개)를 먼저 고정한 뒤, `LhSceneExportBuilder`는 씬을 `LhSceneExportSnapshot`으로 읽기만 하고 규칙은 `LhSceneExportAssembler`·`LhSurfaceMesh`(`Core/Export`)가 맡음. 회전은 `ILhExportRotationMath`로 주입(데스크톱 `UnityExportRotationMath`, 웹용 관리 구현 `LhExportRotationMath`). `LhSceneExportValidator`, `RoomSurfaceOverlapUtility`(방 인덱스 기반), 텍스처 기본값 규칙(`RoomTextureCodes`)도 Core로. 죽은 코드 약 330줄 삭제. 프론트 export 빌더 2,083 -> 357줄 | 완료 |
| 7 | 입력을 경로 대신 `Stream`으로: 특성 테스트(`CadWallImportServiceTests` 46개, `WorkStateFileBytesTests` 6개)를 먼저 고정한 뒤, DWG/DXF 해석을 `Core/Import`(`CadWallParser`, `CadWallSegments`)로 옮기고 `Stream`으로 읽음. `.lhscene`·export 파일 텍스트는 `LhJsonText`·`LhWorkStateJson.Read/Write(Stream)`. 프론트 `CadWallImportService`·저장 컨트롤러·exporter는 경로 확인과 파일 열기만 함. 파일 바이트(UTF-8 BOM)는 그대로. 도면 오버레이(이미지·PDF) 파일 읽기는 프론트에 남음(보정 계산은 웹 단계에서 `Core/Overlay`로) | 완료 |

웹 쪽 단계(자세한 내용은 [web.md](web.md)):

| 단계 | 내용 | 상태 |
|---|---|---|
| 웹 1 | 기반 + 읽기 전용 뷰어: 코어를 .NET 10 `browser-wasm`으로 빌드(`web/LH.Web.Interop`, `[JSExport]`), `.lhscene` → 평면도 데이터(`web/LH.Web.Plan`, 벽 조각은 `OpeningSegmentPlanner`), Vite + React 화면(`web/app`) | 완료 |
| 웹 2 | export: 불러오기 전처리를 코어로(`LhWorkStateNormalizer`, `LhWorkStateOpenings`, `WallNames`), 카탈로그 데이터 추출(`LhWebCatalogData`, 메뉴 `LH/Web/Export Catalog Data`, `web/data/lh-catalog.json`), 작업 상태 → export 스냅샷(`LhWorkStateExportSnapshotBuilder`), 관리 `Euler`·`LookRotation`, 웹 `ExportScene`. golden legacy·extended와 1e-3 이내 일치 | 완료 |
| 웹 3a | 벽 편집 + 저장: 편집 규칙을 코어로(`WallSnapRules`, `WallVertexGraph`, `LinearSplitChainPlanner.TryBuildChain`, `OpeningSpanChange`, `WallPropertyRules`, 편집기는 이것을 호출), 불러오기 재현을 export·저장이 함께 씀(`LhWorkStateLoadReplay`), 작업 상태 → 저장 스냅샷(`LhWorkStateSaveSnapshotBuilder`, golden `*.resaved.lhscene`과 일치), 웹 편집 세션(`EditSession`, `EditApi`)과 화면(그리기·선택 도구, 속성 패널, 저장) | 완료 |
| 웹 3b-1 | 문·창 편집: 편집기 문·창 패널의 규칙을 코어로(`OpeningEditRules`: 추가, 폭·높이·깊이·하단 높이, 모델 변경, 앞면 뒤집기, 편집기는 이것을 호출), 웹 카탈로그에 문·창 크기 정보와 SampleScene 기본값, 웹 세션·화면(추가, 드래그 이동, 문·창 패널, 앞면 표시) | 완료 |
| 웹 3b-2 | 분할점: 드래그 제한·검증(`SplitPointDragRules`), 분할·재분배의 꼭짓점 id·분할 표시(`OpeningContainerSplitPlanner.PlanSplit`·`TryPlanRepartition`, `WallSplitSide`), 방 벽 id 교체(`RoomData.ReplaceWallIds`, `LhWorkStateRoomWallIds`)를 코어로(편집기 `HandleManager`·`WallOpeningPlacementManager`는 이것을 호출), 웹 세션·"분할점" 도구 | 완료 |
| 웹 3c-1 | 방 편집: 그리기·선택·이동·꼭짓점·메타데이터 규칙을 코어로(`RoomEditRules`, 편집기 `RoomManager`·`RoomCreateManager`·`RoomHandleManager`·`RoomAuthoringPanelManager`는 이것을 호출), 웹 카탈로그에 방 도구 값(`roomDefaults`), 웹 세션·"방 그리기" 도구·방 패널, 웹 전용 방 삭제 | 완료 |
| 웹 3c-2 | 가구 편집: 배치 규칙을 코어로(`FurniturePlacementRules`, 편집기 `FurniturePlacementManager`·`FurnitureDefectPanelController`는 이것을 호출), 카탈로그 렌더러 상자로 바운드·바닥 사각형·겹침(`LhWebFurnitureGeometry`), 웹 카탈로그에 가구 배치 값(`displayName`, `placementOffset`, `rootScale`, `scaleMultiplier`, `furnitureDefaults`), 웹 세션·"가구" 도구·가구 패널 | 완료 |
| 웹 가구 하자 | 하자 패널 규칙을 코어로(`FurnitureDefectRules`, 편집기 `FurnitureDefectPanelController`는 이것을 호출), LH 서버 하자 목록 스냅샷(`npm run fetch:defects` → `web/data/lh-defect-codes.json`, 서버가 브라우저 요청을 막음), 놓기 전·후 하자 체크 목록 | 완료 |
| 웹 방 벽 목록 | 벽 목록 규칙을 코어로(`RoomWallListRules`, 편집기 `RoomWallAuthoringPanelController`는 이것을 호출), 걸레받이 후보·방 자격·문 구간을 코어로(`BaseboardLayoutXZ.CollectCandidateWallIds`, `BaseboardRules`, 편집기 `BaseboardManager`·`BaseboardInputCollector`·`BaseboardSettings`는 이것을 호출), 카탈로그 `baseboardDefaults`, 방 패널의 "방 벽"·"걸레받이" 탭과 평면도 클릭, 웹 전용 "둘레 벽 찾기" | 완료 |
| 웹 작은 일 묶음 | 벽 곧게 펴기(코어 `LhWorkStateWallStraightener`를 문서에 적용), 벽·바닥·천장 재질 그림 선택(카탈로그 `surfaceTextures`, 편집기 `SelectMaterialPanelController.FindThumbnailTexture`와 같은 그림), 가구 썸네일(카탈로그 `thumbnail`), 그림은 `web/app/public/catalog`에 128px로 | 완료 |
| 웹 도면 그림 | 오버레이 보정 데이터·계산을 `Core/Overlay`로(편집기 동작 그대로, shim에 `Rad2Deg`·`DeltaAngle`·`Repeat`·`Floor`·`RangeAttribute`), 카탈로그 `overlayDefaults`, 웹 보정 창(PDF 쪽 고르기는 웹만)·평면도 아래 그림·불투명도 막대, 저장하지 않음 | 완료 |
| 웹 DWG/DXF 가져오기 | 코어 `CadWallParser`를 웹 세션에서 호출(도면은 한 번 해석해 보관), 카탈로그 `cadImportDefaults`(SampleScene `DwgWallImporter`), wasm에 ACadSharp 보존(`TrimmerRootAssembly`), `byte[]` JSExport, 가져오기 창(축척·레이어 검색·체크) | 완료 |

### 프론트와 백엔드

- 백엔드는 `Assets/Scripts/Core/<기능>/`입니다. 데이터 클래스와 순수 규칙·계산을 두고, 입력과 출력은 데이터(id, `Vector3`, DTO)입니다. MonoBehaviour·`Transform`·`GameObject`를 받지 않습니다.
- 프론트는 기존 `Assets/Scripts/<기능>/`입니다. MonoBehaviour(뷰·매니저·패널·입력)와, 씬 오브젝트를 백엔드 데이터로 바꾸는 어댑터를 둡니다.
- 백엔드가 호출자의 객체를 결과에 실어 돌려줘야 할 때는 제네릭 payload로 받습니다. 예: `RoomBoundaryGraph<TWall, TBoundary>`는 `Wall`·`VirtualBoundary`를 모른 채 같은지만 비교하고, 프론트 `RoomGraphUtility`가 `RoomBoundaryGraph<Wall, VirtualBoundary>`로 호출합니다.
- 프론트의 공개 API와 이름은 가능하면 유지해 호출부와 기존 테스트를 바꾸지 않습니다.

### 코어 빌드와 Unity 호환 shim

코어 코드는 `UnityEngine.Vector3`·`Mathf`를 그대로 씁니다. Unity에서는 진짜 엔진 타입을, `core/LH.Core.sln` 빌드에서는 `core/UnityShim`의 대체 구현을 컴파일합니다. 코어로 옮길 코드(기하·방 그래프·export·opening 규칙, 약 8,300줄)가 `Vector2/3`를 약 900곳, `Mathf`를 약 220곳에서 쓰기 때문에, 자체 벡터 타입으로 바꾸면 전부 다시 쓰고 Unity 경계마다 변환해야 합니다. shim을 쓰면 이후 단계는 MonoBehaviour·Transform 의존을 걷어내고 파일을 옮기는 작업이 됩니다.

- Unity 비의존은 asmdef `noEngineReferences`가 아니라 `core` 빌드로 강제합니다. shim에 없는 엔진 타입을 쓰면 빌드가 실패합니다.
- shim은 코어가 실제로 쓰는 멤버만, Unity 공개 C# 소스와 같은 계산식으로 구현합니다.
- 계산이 같은지는 같은 테스트를 양쪽에서 돌려 확인합니다. `core/LH.Core.Tests`가 Unity의 기하 EditMode 테스트 파일을 그대로 링크해 .NET에서 실행합니다.
- `netstandard2.1`과 C# 9로 빌드해, Unity Mono에서 쓸 수 없는 API나 문법이 코어에 들어오지 않게 합니다.

### 기준 출력 테스트

`Assets/Tests/Editor/WorkStateGoldenTests.cs`가 `Assets/Tests/Editor/Fixtures/Golden/`의 입력(`real-0805.lhscene`: 실제 작업 파일, `synthetic-current.lhscene`: facing mode·걸레받이 설정을 쓰는 합성 파일)을 에디터와 같은 방식으로 불러옵니다. `WallOpeningPlacementManager`의 벽 분할과 방향 계산까지 거친 뒤, 재저장한 `.lhscene`과 legacy·extended export를 커밋된 기대 파일과 바이트 단위로 비교합니다. 같은 입력을 두 번 불러 결과가 같은지도 확인합니다.

현재 기대 파일에 그대로 담긴 기존 동작:

- 로드할 때 벽 이름을 `wall01`부터 빈 번호 없이 다시 매깁니다.
- `real-0805`의 opening 벽 16개는 입력 파일에 이미 텍스처 코드가 빈 값으로 저장돼 있습니다. 예전에는 세그먼트를 다시 만들 때마다 코드가 사라졌기 때문입니다. 지금은 컨테이너(`OpeningContainerData.TextureCode`)가 코드를 갖고 재구성 때 세그먼트에 복사하므로, `synthetic-current`의 wall01·wall07은 `W002`를 유지합니다(2026-11-27 기대 파일 갱신).

`ParametricOpeningLayoutGoldenTests`는 카탈로그의 문·창 모델 11종을 한 인스턴스에서 다섯 크기로 차례로 바꾸며 모든 부품의 표시 여부·위치·회전·스케일을 `Fixtures/Golden/parametric-<종류>.txt`와 비교합니다. 숨겨진 부품은 마지막으로 보였을 때의 위치를 그대로 가지므로, 같은 크기로 돌아와도 숨김 부품 값은 처음과 다를 수 있습니다(화면 결과는 같음).

### 코어 이식 시 주의

- 경계값 float 비교는 Unity(Mono)와 .NET에서 결과가 다를 수 있습니다. 예: 폭이 최소 길이와 정확히 같은 opening의 `e <= s + 0.01` 비교가 .NET에서는 참, Unity에서는 거짓이었습니다. 웹(wasm)에서 같은 코어를 쓸 때 정확히 경계인 입력은 데스크톱과 다르게 판정될 수 있으니, 경계 동작에 의존하는 테스트를 두지 않습니다.
- `JsonUtility`의 숫자 표기는 RapidJSON 구버전 Grisu2입니다. 소수 10번째 자리에서 끝나는 값은 마지막 자리 보정에서 표 범위 밖 메모리를 읽기 때문에, 같은 값도 그 프로세스에서 앞서 무엇을 직렬화했느냐에 따라 마지막 자리가 1 다르게 나옵니다(같은 float로 읽힘). `LhJson`(`JsonNumberFormat`)은 새 Unity 프로세스가 쓰는 값을 항상 똑같이 씁니다. Unity가 쓴 약 80만 개 값과 golden의 모든 숫자로 확인했습니다. 그래서 `LhJsonCompatibilityTests`는 이 경우에만 마지막 자리 1 차이를 허용합니다.
- export 회전: Unity의 `FromToRotation`·`Inverse`·`eulerAngles`는 네이티브 구현이라 관리 코드로 비트 단위 재현이 안 됩니다. 데스크톱은 `UnityExportRotationMath`로 바이트 동일을 유지하고, 웹은 `LhExportRotationMath`를 씁니다. golden 두 fixture를 관리 구현으로 export하면 구조·텍스트는 같고 숫자의 최대 상대 차이는 2.4e-6입니다(`WorkStateGoldenTests.ManagedRotationExports_StayWithinFloatNoiseOfGolden`). 웹 export는 데스크톱과 바이트 단위로는 다를 수 있습니다.
- 가구의 방 기준 상대 Transform(`LhExportFurnitureSource`)은 아직 프론트가 Unity Transform으로 계산합니다. 웹은 자체 데이터 모델에서 같은 값을 만들어 넣어야 합니다.
- `draggingGroup` 재연결 의심(4c-5에서 확인): 흔한 사슬 드래그와 컨테이너 두 개 사이 분할점 드래그에서는 재현되지 않았습니다(`HandleManagerDragTests`가 고정). 이웃 벽 끝점이 그룹을 살려 두기 때문입니다. 드래그 중에 외부에서 `RefreshRegisteredWalls`로 그룹을 모두 다시 만드는 경우만 남은 위험이며, 놓을 때 id로 다시 연결되므로 최종 상태는 정상입니다.
