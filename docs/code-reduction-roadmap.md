# Code Reduction Roadmap

이 프로젝트의 현재 목표는 `DWG/PDF/이미지`를 바탕으로 `실측과 완전히 일치하지 않아도 되는 3D 공간`을 빠르게 만드는 것이다.

따라서 아래 원칙으로 코드를 줄이는 것이 맞다.

- 정밀 위상 복원보다 수동 보정 가능한 근사 배치를 우선한다.
- 런타임 편집기 구조 분해보다 기능 단순화와 유지보수 비용 절감을 우선한다.
- 파일 수가 많은 얇은 래퍼는 합친다.
- 외부 보관용 코드와 샘플 코드는 제품 코드 탐색 경로에서 뺀다.

## 1. 즉시 삭제 후보

### 1-1. 사용되지 않는 Room cycle 탐색 API (완료)

`BuildLargestCycleVerticesFromBoundaryGraph`, `TryFindContainingCycle`, `BuildBoundaryCycles`, `BuildBoundaryFaces`, `FindBoundaryCyclesDepthFirst`는 이미 삭제되었다.

- `RoomGraphUtility.Cycle.cs`(현재 `Core/Room/RoomBoundaryGraph.Cycle.cs`)에 남은 메서드는 모두 `BuildPlanarGraph` 경로에서 쓰인다.
- 이 파일에 따로 있던 정점 정리 함수는 2026-11 `PolygonXZ`로 통합되었다.

### 1-2. 저장소 내 미사용/외부 보관 코드 (완료)

- `Unused/`와 `tools/_external/`는 저장소에서 정리되었다.
- `Assets/ThirdParty/Paroxe/PDFRenderer/Examples/`는 ThirdParty 수정 금지 규칙(CLAUDE.md)에 따라 남긴다. 정리가 필요하면 별도로 보고한다.

### 1-3. 방·벽 데이터 슬라이스의 미사용 코드 (2026-11 완료)

프론트/백엔드 분리 3단계에서 호출처가 없는 코드(코드·테스트·씬과 프리팹의 UnityEvent 연결까지 확인)를 지웠다. 357줄이다.

- `RoomGraphUtility.BuildVerticesFromVertexIds`, `BuildVerticesByEndpointDistance`, `BuildVertexAdjacency`, `AddWallToAdjacency`
- `RoomCreateGeometryService`의 `BoundsContainBoundsXZ`, `AreBoundsNearlyEqual`, `BuildSplitBounds`, `BuildPolygonFromBounds`, `SegmentIntersectsBoundsXZ`와 이들만 쓰던 도우미
- `RoomCreateManager.CancelRectangleDrag`, `SetRectangleCreationMode`, `SetPolygonCreationMode`, `SetCreationShapeMode`
- 읽는 곳이 없던 `WallData.openings`와 빈 `WallOpeningData`

### 1-4. 벽·opening 1차 정리 (2026-11 완료)

프론트/백엔드 분리 4a단계에서 같은 기준(코드·테스트·씬/프리팹/에셋 전체 텍스트 검색으로 참조 0건)으로 지웠다.

- `SnapManager`: 쓰이지 않는 `GetSnappedHandlePoint` 3~6인자 오버로드, `GetSnappedHandleDragPoint(Vector3)`, `TryGetClosestWallSegmentSnapPoint`
- `HandleManager.RefreshHandleVisuals`, `HandleGeometryUtility.ResolveContainerEndpoint`, `WallMeshReferenceUtility.ApplyDefaultMeshIfMissing`, `Wall.HasValidVertexIds`
- `WallSelectionManager`의 선택 proxy 판단·대표 벽 메서드(호출처가 이들끼리뿐), `ApplyMaterialToSelectedWalls(Material)` 1인자 오버로드
- `WallPropertyInputManager`의 `…FromCurrentInput` 3개, 한 번도 켜지지 않던 `WallSelectionUIProxy` 임시 스타일
- `ParametricOpeningModel.ApplyOpeningSize(Vector3, Vector3, bool)`, `PartState.OriginalActive`

같은 본문의 중복은 하나로 모았다.

- 선분 위 최근접점(`SnapManager`, `RoomHandleManager`) → `SegmentXZ.ClosestPoint`
- 문·창 프로필 판별과 `ContainsAny`(모델, 부품 늘림 규칙, 재질 규칙, 부품 크기 규칙 3종) → `ParametricOpeningProfiles`

주의: 씬 안 프리팹 인스턴스의 이벤트 연결은 `m_MethodName:` 줄이 아니라 `value: <메서드 이름>` 줄로 저장된다. `WallPropertyInputManager.ApplySelectedWall…FromInput` 3개가 이렇게 연결돼 있어 남겼다. 미사용 판정은 씬·프리팹 전체 텍스트로 한다.

## 2. 가장 먼저 합칠 후보

### 2-1. DWG import popup 분해 구조 (완료)

popup 보조 클래스(Binder, Presenter, Validation, Coordinator, Controller, State, Facade)는 병합되었다. 현재 구조는 다음과 같다.

- `DwgWallImporter`
- `DwgWallImportPopupView`
- `DwgWallImportExecutionBuilder`
- `DwgWallImportProcessingService`
- `DwgWallImportApplyService`
- `DwgWallImportSceneApplier`

### 2-2. Wall selection 얇은 서비스 래퍼 (완료)

- `WallSelectionViewSyncService`, `WallSelectionEnvironmentService`, `WallSelectionQueryService`, `WallSelectionUndoRecorder`, `WallSelectionMutationService`는 삭제되었다.
- `WallSelectionDragController`, `WallSelectionInputController`와 각 state 클래스는 2026-11 벽 선택 단순화(단일 선택, 본체 드래그·박스 선택 제거)로 삭제되었다.
- `WallSelectionPresentationController`는 선택 UI proxy의 생성·삭제·위치 갱신만 남겼다. 단순 전달 메서드는 `WallSelectionManager`로 회수했다.

## 3. 기능 단순화 우선 후보

### 3-1. Room 자동 정밀 매칭 낮추기

핵심 파일:

- `Assets/Scripts/Room/RoomCreateManager.cs`
- `Assets/Scripts/Room/RoomManager.cs`

낮출 대상:

- `autoWallMatchMaxAngleDegrees`
- `autoWallMatchDistanceThreshold`
- `autoWallMatchMinOverlapRatio`
- `autoWallMatchMinOverlapLength`
- `CollectWallsMatchingPolygon`
- `TrySplitContainingRoom`
- room centroid 기반 자동 room 재매칭

근거:

- 현재 로직은 방 경계와 기존 벽의 정합성을 비교적 엄밀하게 추적한다.
- 사각형 분할, 벽 경계 overlap, centroid 기반 재매칭은 “도면 근사 재현”보다 “구조 정합 유지” 쪽 설계다.

권장 방향:

- 방은 수동 폴리곤 우선
- 벽 매칭은 optional
- 자동 room 재생성은 꺼두거나 editor 메뉴에서만 수동 실행

최소 변경안:

- `allowAutomaticRoomGeneration`를 사실상 비활성 정책으로 고정
- `TrySplitContainingRoom` 제거 또는 feature flag 뒤로 이동
- `CollectWallsMatchingPolygon` 실패 시 room 생성이 계속 되도록 단순화

강한 변경안:

- room 생성 시 `wallSet` 의존도를 낮추고 수동 room만 유지
- `RefreshAllRooms()`의 자동 face 매칭 경로 축소

예상 효과:

- 오버엔지니어링 제거
- room 생성 실패 케이스 감소
- 사용자가 약간 틀린 도면에도 작업 지속 가능

### 3-2. Snap 기능 줄이기

파일:

- `Assets/Scripts/Draw/Wall/Core/SnapManager.cs`

유지 추천:

- grid snap
- endpoint snap

축소 추천:

- wall segment snap
- pixel distance 기반 handle snap
- spatial hash 기반 과한 근접 탐색 튜닝

근거:

- 현재 제품에서는 빠른 벽 배치가 더 중요하다.
- 세그먼트 정합 스냅은 정교하지만 예기치 않은 흡착을 만들 수 있다.

권장 방향:

- 기본값은 단순 snap
- 고급 snap은 필요 시 옵션으로만 유지

## 4. 파일 분리 과한 구간

### 4-1. Overlay giant bootstrap

파일:

- `Assets/Scripts/Overlay/DrawingOverlaySceneBootstrap.cs`

현재 포함 책임:

- overlay system bootstrap
- calibration panel 생성
- import controller
- 파일 다이얼로그
- PowerShell 인코딩 스크립트 생성
- PDF thumbnail fallback
- Windows Shell interop

문제:

- 한 파일이 런타임 진입점, UI 생성기, OS interop, PDF fallback까지 가진다.
- 수정 범위가 너무 넓다.

권장 구조:

- `DrawingOverlaySceneBootstrap`
- `DrawingOverlayImportController`
- `OverlayCalibrationPanelFactory`
- `PdfThumbnailLoader`

파일 대화상자는 2026-11에 `Common/Platform/NativeFileDialog`로 공통화되었다. DWG import, 오버레이 import, 작업 상태 저장·불러오기, JSON export가 이것을 함께 쓴다.

추가 단순화:

- 가능하면 패널은 코드 생성 대신 prefab 기반으로 전환
- PDF thumbnail은 Paroxe 한 경로만 유지하고 Shell fallback 제거 검토

### 4-2. HandleManager (1차 완료)

파일:

- `Assets/Scripts/Draw/Wall/Core/HandleManager.*.cs` (partial 5개)

2026-11 1차 정리:

- 호출부 없는 split-chain·container drag 메서드 5개와 미사용 필드를 삭제했다.
- 체인 끝점 드래그의 비율 재배치와 컨테이너 최소 길이 clamp를 `Common/Geometry/PolylineXZ`(현재 `Core/Geometry`)로 옮기고 EditMode 테스트를 붙였다.
- 핸들 이미지 생성·배치·hit test·파괴를 `Draw/Wall/View/VertexHandleViews`로 분리했다.

남은 후보 (2차):

- 드래그 상태 머신과 split-point·linear-chain·container 드래그를 plain 클래스로 분리. `WallOpeningPlacementManager`의 재빌드가 벽을 다시 등록하는 재진입 결합(`suppressActiveDragCancellationDepth`)부터 정리해야 한다.
- 체인 탐색 2벌(`TryBuildSplitChainFromWall`, `TryBuildLinearSplitChainFromElement`)과 "가장 가까운 vertex group" 검색 3벌 통합
- `RoomHandleManager`의 핸들 이미지·원형 스프라이트 생성 중복을 `VertexHandleViews`로 통합
- 쓰이지 않는 직렬화 필드 `roomManager` 제거 (씬 저장 필요)

### 4-3. WallOpeningPlacementManager (1차 완료)

파일:

- `Assets/Scripts/Draw/Wall/Opening/WallOpeningPlacementManager.*.cs` (partial 12개)

2026-11 1차 정리:

- 호출부 없는 `SplitSelectedWall`, `CreateCubeObject`, `OpeningWallLookup`의 최근접 벽 검색, 쓰기만 하던 `WallGeometryData` 필드를 삭제했다.
- 항상 `false`였던 `isDragging` 인자와, `yield` 없이 끝나던 레지스트리 갱신 코루틴을 일반 메서드로 정리했다.
- 점-선분 거리, 내부 분할점 투영, 바깥 분할점 최소 길이 보정은 `Common/Geometry/SegmentXZ`로 옮겼다. opening 구간 판정·밀어내기와 span 변경 후 중심 재계산은 `Common/Geometry/LinearSpan`으로 옮겼다(둘 다 현재 `Core/Geometry`). 모두 EditMode 테스트를 붙였다.
- 마커 등록·갱신, 카메라·화면·캔버스 상태 캐시, opening geometry hash를 `Draw/Wall/View/OpeningMarkerViews`로 분리했다.

남은 후보 (2차):

- 컨테이너 레이아웃 루프 중복: `BuildContainerPreviewSegments`와 `WallOpeningLayoutRebuildController.RebuildContainer` (2026-11 완료: 둘 다 `OpeningSegmentPlanner` 사용, 차이는 미리보기 규칙으로만 남김)
- 벽 세그먼트 생성 3벌(`CreateWallSegment`, `WallOpeningGeometryFactory.CreateStandaloneWallSegment`, `CreateRestoredWall`) 통합
- `OpeningStateSnapshot` 생성 2벌 통합 (2026-11 완료: `OpeningData`로 승격, `opening.Data`로 대체)
- "보이는 벽" 필터 5벌, 벽 중점 투영 5벌 통합
- opening 생성 코드를 `LayoutSnapshots.cs`에서 분리
- `SnapManager`·`RoomHandleManager`의 점-선분 함수를 `SegmentXZ`로 통합 (2026-11 완료, `SegmentXZ.ClosestPoint`)
- 카메라 상태 캐시 중복(`HandleManager`, `TopViewRenderManager`, `OpeningMarkerViews`) 통합
- 쓰이지 않는 직렬화 필드 `roomManager` 제거 (씬 저장 필요)

동작 결함으로 보고된 것 (이번에 바꾸지 않음):

- 문 상세 패널의 열림 방향·상하 반전 버튼은 B 묶음(2026-11-27)에서 빈 처리 코드와 직렬화 필드를 지웠다. 버튼 오브젝트는 씬에 꺼진 채 남아 있고, 데이터(`doorOpensRight`, `doorVerticalFlip`)와 저장·불러오기는 유지한다.
- `RefreshRestoredOpeningVisuals`가 dirty flag를 세운 뒤 즉시 갱신하고 flag를 지우지 않아, 다음 프레임에 마커를 한 번 더 갱신한다.

## 5. 실제 실행 순서

### Phase 1 (완료)

- `Unused/` 제거, `tools/_external/` 분리
- `RoomGraphUtility.Cycle.cs` unused API 제거

### Phase 2 (완료)

- `DwgWallImporter` popup 보조 클래스 병합
- Wall selection 서비스 래퍼 회수

### Phase 3

- `RoomCreateManager`의 `TrySplitContainingRoom` 제거 여부 결정
- `CollectWallsMatchingPolygon`를 optional 경로로 축소
- `RoomManager.RefreshAllRooms()` 자동 재구성 범위 축소

### Phase 4

- `DrawingOverlaySceneBootstrap.cs` 분해
- PDF fallback 단일화
- 런타임 파일 다이얼로그 공통화 (완료, `NativeFileDialog`)

## 6. 바로 작업 시작하기 좋은 항목

1~2절의 즉시 삭제·병합 후보는 모두 처리되었다. 남은 후보는 3절(기능 단순화)과 4절(Overlay bootstrap 분해)이며, 둘 다 동작이 바뀌므로 범위를 먼저 정한 뒤 진행한다.

## 7. 보류하는 것이 나은 항목

- `RoomPlanarGraph` 자체 삭제
- `RoomManager` 전체 재설계
- `SnapManager`의 spatial hash 제거

이 항목들은 실제 편집 품질 저하 가능성이 있어, 먼저 상위 레이어를 정리한 뒤 판단하는 편이 안전하다.

## 8. 리팩터링 뒤 제안할 동작 변경 후보

웹 코어 분리(4~7단계) 중에 코드 판독과 특성 테스트로 찾은 항목이다. 지금 동작은 테스트로 고정해 두었고, 바꾸려면 사용자 승인을 먼저 받는다.

1차 묶음(2026-11-27)으로 해결: opening 벽 텍스처 소실과 불러오기 재질 미적용, CAD 블록 삽입 변환·숨김·제외 레이어, 꼭짓점 병합 시 좌표 미이동(컨테이너 끝 병합이 되돌아가던 문제 포함). 불러올 때 바닥·천장 재질은 `RoomVisualizer`가 코드로 찾아 입히므로 문제가 없었다.

3차 묶음(2026-11-27)으로 해결: legacy 벽 id가 겹치던 문제(이제 이름의 마지막 숫자를 쓰고, 겹치면 빈 id로 옮기며, 검증기가 중복을 막음)와 벽 없는 방의 천장이 바닥에 붙던 문제(이제 기본 벽 윗면 높이, export와 편집기 화면 모두).

B 묶음(2026-11-27)으로 해결: 컨테이너 끝 드래그와 분할점 드래그가 모두 드래그 시작 스냅샷을 기준으로 계산한다(줄였다 되돌리면 문·창이 돌아오고, 멈춰 있어도 더 줄지 않음). 분할점이 컨테이너 바깥 끝이면 문·창 너비 합과 벽 조각(0.01 + 여유 0.001)이 들어갈 길이에서 멈추고, 길이가 바뀔 때 문·창 옆에 벽 조각을 남겨 세그먼트가 뒤집히거나 빠지지 않는다. 문·창이 둘 이상일 때 위치가 뒤바뀌던 목록 재사용 결함과, 붙어 있는 문·창 구간에서 한 곳만 밀어내던 문제도 고쳤다. 꺼 둔 문 버튼의 빈 코드는 지웠다. 벽 손잡이 드래그 중에는 그 벽의 문·창 마커를 숨긴다(분할점이 문을 지나갈 때 마커만 따라가던 문제). 넘어간 문·창을 드래그 중에도 제자리에 두려고 드래그 중 벽을 다시 만들게 했던 시도(561a410)는 Play 모드에서 벽이 끊어져 되돌렸다. 문·창 밀어내기 방식, 옆벽 최소 길이(씬 값 0), 문·창이 있는 벽의 방향 고정은 사용자 결정으로 유지한다.

2차 묶음(2026-11-27)으로 해결: 가구 방 판정을 배치·저장·불러오기·export에서 한 규칙(방 꼭짓점 다각형에 가구 바닥 크기 전체 또는 중심점, 현재 방 유지)으로 통일하고 저장 때의 중심점 재보정을 뺐다. 하자 패널의 빈 위치 코드와 항목 키 순서, 하자 코드 응답의 역슬래시 삭제도 고쳤다.

2026-12-02 편집기 점검 1차로 해결:
- 놓아 둔 가구를 집어 든 상태에서 Esc·모드 전환·다른 가구 선택을 하면 그 가구가 지워지던 문제. 이제 원래 위치·회전으로 돌아간다.
- 상세 편집에서 고른 벽이 기본 모드로 넘어가도 선택된 채 숨겨져 있어 Delete 키로 지워지던 문제. 상세 편집이 아닌 모드로 바뀌면 선택을 푼다.
- 입력란에 글을 쓰는 중의 Delete·Esc·Q·E가 편집 단축키로 처리되던 문제(`EditorInputManager`가 걸러 냄).
- 하자 코드 응답이 비어 있으면 `RoomType.asset`을 비운 채 저장하던 문제. 빈 응답은 실패로 보고 기존 코드와 에셋을 유지하며, 같은 목록이면 에셋을 다시 쓰지 않는다. 요청 제한 시간은 15초다.

같은 점검에서 찾은 남은 편집기 결함(아직 고치지 않음):
- 가구를 집어 든 채 저장·export하면 그 가구가 빠짐(놓이지 않은 상태로 보기 때문).
- 불러오기가 장면을 먼저 지운 뒤 복원해, 복원이 실패하면 반쯤 지워진 장면이 남음. 저장·export는 기존 파일을 먼저 비운 뒤 쓰고, 입출력 오류를 사용자에게 알리지 않음. 종료·불러오기·DWG 가져오기 전에 저장하지 않은 변경을 묻지 않음.
- 방 벽 목록의 적용 전 체크가 아무 방 변경(이름 입력, 재질 클릭 등)에 원래대로 돌아감. 방 이동 중 Esc·오른쪽 클릭이 되돌리지 않음. 방 선택이 풀려도 패널에 알리지 않음.
- 오버레이 보정 중 불러오기·DWG 가져오기를 하면 보정 모드가 남음. 가운데·오른쪽 버튼 드래그에도 문·창 마커가 움직임. 컨테이너를 다시 만든 프레임에 파괴 대기 중인 옛 조각을 새 벽으로 다룸.
- PDF 대체 경로(셸 썸네일) 그림이 위아래로 뒤집힘. 오버레이 텍스처를 해제하지 않음. 직전 DWG에서 고른 레이어가 다음 파일의 기본 선택이 됨.
- 방 그리기의 Enter는 입력란 포커스를 보지 않음(키보드를 직접 읽음).

- 방 자동 매칭 축소.
- 문 상세 패널에 방향 반전 버튼(`flipFacingButton`)이 연결되어 있지 않을 수 있음(B 묶음 조사 중 발견, Editor 확인 필요).
- 숨긴 파라메트릭 부품이 마지막 Transform을 유지함.
- 문·창이 있는 벽의 바깥 분할점을 끌면 결과 점이 항상 벽 선 위로 붙음(사용자 결정으로 유지).
- 컨테이너 바깥 끝을 줄이면 opening 끝 +0.01까지 줄어든 뒤 opening이 옆벽 최소 길이를 지키려고 밀려남. 분할점을 opening 구간 안으로 끌 때도 같은 식으로 밀림. opening을 크게 건너뛰는 분할점 드래그는 막지 않고 opening을 옆 벽으로 넘김(둘 다 사용자 결정으로 유지).
- 하자 패널에서 위치 코드가 비어 있거나 목록에 없는 배치 가구를 선택하면, 패널이 위치 코드를 첫 옵션 "2"로 바꿔 저장한다(테스트 없음).
- 하자 코드 응답에서 `resultData`가 문자열이 아니라 배열·객체로 오면 빈 목록이 된다(실제 사례 없음).
- `FurnitureDefectPanelController`의 `Awake`/`Start`, `FurnitureMenuController`의 `Awake`/`OnEnable`이 초기화를 두 번 함.
- 저장 시 방이 참조할 수 있는 벽 id: 길이가 0.05 미만인 벽 선(컨테이너)이라도 그 안의 세그먼트가 0.05 이상이면 세그먼트 id가 벽 선의 저장 id로 등록됨. 벽 선 자신의 영구 id는 등록되지 않음. 같은 id의 독립 벽이 둘이면 나중 벽이 이김(`LhWorkStateAssemblerTests`).
- export(`LhSceneExportBehaviourTests`·`LhSceneExportAssemblerTests`에 고정):
  - `RoomManager`가 없으면 텍스처 코드가 공백을 다듬지 않고 그대로 나감.
  - 겹친 문·창의 세그먼트가 공간에서 겹친 채 나감.
  - 가구 위치는 방 스케일로 나누지만 가구 스케일은 나누지 않음.
  - 천장 높이는 0.05 미만 짧은 벽도 셈.
  - 벽 id가 있지만 하나도 쓸 수 없으면 `WallSet` 대체로 넘어감.
- CAD 가져오기(`CadWallImportServiceTests`·`CadWallParserTests`에 고정):
  - 중복 제거 허용 오차가 0 이하면 `OverflowException`.
  - `ImportOffset`은 배율·Y 뒤집기 뒤에 더해지고, y는 `DrawingPlaneY`에 더해짐.
- 웹 3a 조사 중 찾은 편집기 결함(아직 확인·수정하지 않음):
  - 문·창 배치가 실패하면 그 벽이 사라질 수 있음.
  - 벽의 마지막 문·창을 지우면 벽 id가 새로 바뀌어 방이 그 벽을 잃을 수 있음.
  - 벽을 지운 뒤 이웃 벽에 분할점 표시(`startSplitPoint`·`endSplitPoint`)가 남을 수 있음.
- 웹 3b-2에서 찾아 편집기와 웹 모두 고친 결함(사용자가 편집기에서 같은 증상을 확인):
  - 문·창이 있는 벽의 바깥 끝을 끌 때 반대쪽 끝이 분할점이면, 같은 꼭짓점의 다른 벽이 따라오지 않아 모서리가 끊어짐 → 사슬 경로에서도 `MoveOtherWallsAtGroup`을 부름.
  - 분할점 사슬을 바깥 끝으로 끌어 돌리거나 늘이면, `OpeningSpanChange.TryPlanSpan`이 문·창 벽의 움직인 분할점 끝을 드래그 시작 때의 벽 선 위로 되돌려 사슬이 갈라짐 → 사슬 적용에서는 `constrainsSplitEnd: false`.
- 웹 3c-1 조사 중 찾은 편집기 동작(아직 확인·수정하지 않음, 웹도 같은 규칙을 씀):
  - 방 꼭짓점 Shift 스냅(`RoomEditRules.TryClosestWallFacePoint`, 예전 `RoomHandleManager.TryGetClosestRoomWallSnapPoint`)의 거리 제한(`wallSnapDistance` 10)이 `|| segments.Count > 0` 때문에 적용되지 않음. 아무리 멀어도 가장 가까운 벽 면에 붙음.
  - 방 종류를 고르면 직접 입력한 방 코드를 그 종류의 코드가 덮어씀.
  - 편집기에는 방을 직접 지우는 기능이 없음(`Room.Delete`는 호출되지 않음).
- 웹 3b-1 조사 중 찾은 편집기 동작(아직 확인·수정하지 않음, 웹도 같은 규칙을 씀):
  - 문·창 추가가 실패해도 벽은 이미 문·창 벽 묶음(컨테이너)으로 바뀌어 남음.
  - 기준 크기를 쓰는 모델로 바꾸면 이웃 문·창과 겹치는지 다시 보지 않음.
  - 벽 높이·두께를 바꿔도 문·창의 높이·깊이를 다시 맞추지 않음.
  - 새 문·창 위치 계산은 옆벽 최소를 `max(옆벽, 0.01)`로, 폭·이동은 옆벽 값 그대로 씀.
- 웹 도면 그림 조사 중 찾은 편집기 동작(아직 확인·수정하지 않음):
  - 오버레이 회전 방향: 계산(`DrawingOverlayCalibrationService.Rotate`)은 위에서 볼 때 반시계인데, 화면(`DrawingOverlayRuntime.UpdateVisual`의 `Quaternion.Euler(90, totalRotationDeg, 0)`)은 시계 방향으로 돌림. 미세 회전(±5°)을 넣으면 그림이 계산과 반대로 기울 것으로 보임. 웹은 계산대로 그림.
  - 오버레이 "잠금" 버튼은 표시 글자만 바꾸고 아무것도 막지 않음.
- `JsonUtility`는 일부 숫자(소수 10번째 자리에서 끝나는 값)의 마지막 자리를 프로세스 상태에 따라 다르게 씀. 6a에서 `LhJson`으로 바꾸면서 항상 같은 값을 쓰게 됨. 값의 의미는 같아 동작 변경은 아니지만, 이전에 저장한 파일을 다시 저장하면 그런 숫자의 마지막 자리가 바뀔 수 있음.
