# Operations

Play Mode에서 빠르게 확인하는 수동 점검 체크리스트입니다.

## 공통

- `SampleScene.unity`가 열려 있는지 확인
- `_Button_Default`, `_Button_Room`, `_Button_EditDetail`, `_Button_EditFurnish`에 `ModeButtonBinder`가 붙어 있는지 확인
- 각 `ModeButtonBinder.targetMode` 값이 UI 의도와 맞는지 확인
- `TopViewRenderManager`가 `_TopPlanContent`를 가리키는지 확인
- `HandleManager`, `WallSelectionManager`, `WallPropertyInputManager`, `SnapManager` 참조 확인

## `Default`

- 벽 생성 가능
- endpoint handle 드래그 가능
- handle 드래그 중 3D와 top view가 즉시 갱신
- handle snap은 `Ctrl` 입력 중에만 동작
- handle을 다른 꼭짓점 가까이 놓으면 그 점으로 정확히 붙음(3D에서 벽 끝 사이에 틈이 없음). 문·창이 있는 벽의 끝을 붙여도 놓은 뒤 떨어지지 않음
- split point handle은 제한된 축을 따라 이동
- 벽 클릭 시 선택되지 않고, 벽 본체를 드래그해도 이동하지 않음
- 벽을 그리는 동안 미리보기 벽의 길이 라벨이 보이고, 그 밖의 길이 라벨은 보이지 않음

## `RoomCreate`

- 빈 공간 드래그로 room 생성 가능
- 생성된 room 선택 가능
- room handle 드래그로 polygon 수정 가능
- floor 시각 오브젝트가 world `y = 0.1`에 배치되는지 확인
- 현관과 거실이 벽 없이 맞닿는 도면에서 그 경계의 현관 쪽에만 디딤석이 보이고, 문이 달린 벽 아래에는 없는지 확인. 현관 방 종류를 바꾸면 디딤석이 사라지는지 확인
- 욕실 문 아래에만 문지방(벽 두께 × 문 폭, 높이 20mm)이 보이고, 침실·거실 등 다른 문 아래에는 없는지 확인. 욕실 방 종류를 바꾸거나 문을 옮기면 문지방이 따라 바뀌는지 확인
- 3D에서 욕실 안쪽 벽은 타일, 발코니·실외기실·세탁실 안쪽 벽은 페인트이고, 맞닿은 침실·거실 쪽 벽면은 그대로인지 확인. 문·창 자리가 뚫려 있고 벽과 깜빡이지 않는지 확인

## `DetailEdit`

- 벽 선택 가능(단일 선택만, 다른 벽 클릭 시 교체, 우클릭으로 해제)
- Ctrl 클릭·빈 공간 드래그로 여러 벽이 선택되지 않음
- 선택한 벽의 길이 라벨만 보이고, 선택을 바꾸거나 해제하면 함께 바뀜. 라벨은 클릭되지 않음
- 속성 입력 변경이 추가 클릭 없이 즉시 반영
- DetailEdit에서는 기본 handle이 다시 나타나지 않음
- 두께가 다른 벽이 만나는 코너에서 top view와 3D가 모두 깨지지 않는지 확인
- 문/창 배치가 정상 동작
- 방의 바깥벽을 왼쪽→오른쪽, 오른쪽→왼쪽으로 각각 그리고 B001을 배치했을 때 두 경우 모두 난간이 방 바깥쪽에 있음
- 벽과 B001을 먼저 만들고 방을 나중에 그려도 난간이 바깥쪽으로 맞춰짐
- 방향 반전 버튼으로 반대로 돌린 상태가 저장 후 다시 불러와도 유지됨
- 텍스처를 칠한 벽에 문/창을 놓고, 옮기고, 지워도 벽 재질이 유지됨. 저장 후 불러와도 같은 재질로 보임
- 문이 있는 벽의 끝을 문 쪽으로 줄였다가 놓기 전에 되돌리면 문이 원래 자리로 돌아옴. 줄인 채 마우스를 멈추고 있어도 벽이 더 줄어들지 않음
- 문이 있는 벽 두 개 사이의 분할점을 문 쪽으로 끝까지 끌어도 벽 조각이 뒤집히거나 사라지지 않음
- 벽 하나에 문을 만들고 분할점을 추가한 뒤 분할점을 문 너머로 끌었다 놓으면, 드래그 중 문 마커가 숨었다가 놓은 뒤 문 위에 다시 보이고 벽이 끊기지 않음
- 문이 두 개인 벽의 끝을 끌어도 두 문이 서로 자리를 바꾸지 않음
- 1° 이내로 기운 벽이 있는 도면에서 "벽 곧게 펴기"를 누르면 그 벽들이 수평·수직이 되고, 이어진 벽과 T자로 선 벽이 떨어지지 않으며, 문·창 위치와 도면 오버레이가 그대로임. 다시 export하면 "viewer moves" 경고가 줄어듦

## Top View

- room fill이 정상 표시
- 선택 room / 선택 wall이 강조 색으로 보임
- wall join이 두께 기준으로 끊기지 않음
- label이 과도하게 겹치지 않음

## 마무리

- room / wall / opening 데이터가 화면과 일치하는지 확인
- export 시 최신 상태가 반영되는지 확인

참고:
- wall 계열 입력은 `IEditorInputProvider` 경로로 통일되어 있어, 입력 이상 시 provider 주입 상태를 먼저 확인합니다.

## 파일 열기·저장

- DWG import, 오버레이 import(이미지·PDF), 작업 상태 저장·불러오기, JSON export 대화상자가 열리고 파일 형식 필터가 맞는지 확인
- 블록(가구·창호 등 반복 도형)이 들어간 DWG를 가져오면 블록 안의 벽 선이 도면의 제자리에 생성되는지 확인
- 방 경계 근처에 놓은 가구가 저장 → 불러오기 → export에서 같은 방(같은 하자 방 코드)으로 나오는지 확인
- 하자 코드를 서버에서 받아 한글 이름이 깨지지 않는지 확인
- Windows 빌드에서 한글이 들어간 폴더·파일 이름으로 열고 저장해도 경로가 깨지지 않는지 확인

## Top / 3D Perspective View Toggle

`EditorViewModeManager` switches the same editable scene between Top View and 3D Perspective inspection.

Scene wiring:

- Add `EditorViewModeManager` to a scene object.
- Assign the 2D orthographic Top camera to `Top Camera`.
- Assign the Perspective camera to `Perspective Camera`.
- Assign the existing `CameraManager` to `Top Camera Manager`.
- Assign the existing `CameraManager_3D` to `Perspective Camera Manager`.
- Add Top View-only roots such as `TopPlanContent`, `_Handle`, and other edit overlay roots to `Top View Only Roots`.
- Assign toolbar buttons to `Top Button` and `Perspective Button`.

The 3D Perspective view is inspection-only. It should not duplicate or rebuild walls, rooms, openings, or furniture.

Additional 3D inspection wiring:

- Add `EditorViewModeToolbarPresenter` and assign the same Top / 3D buttons plus optional icon/background images.
- Add `PerspectiveCameraFramingController` and assign `Editor View Mode Manager`, `Perspective Camera`, `Walls`, `Room Manager`, `FurnitureRoot`, and optional `Grid`.
- `PerspectiveCameraFramingController` excludes `Grid` from Fit bounds by default. Keep `Include Grid In Scene Bounds` off when `Grid` is only a large drawing aid; empty scenes use `Empty Scene Fallback Bounds Size` instead.
- Add `PerspectiveSelectionHighlightController` and assign `Editor View Mode Manager`, `Wall Selection Manager`, `Room Authoring Panel Manager`, and optional outline material.

Manual QA:

- Top / 3D buttons visibly show the active view.
- Entering 3D with no selection frames the whole editable scene.
- Entering 3D with a selected room frames that room.
- Entering 3D with a selected wall frames that wall.
- 3D selection outline appears only in Perspective view.
- Returning to Top clears transient 3D outline and restores Top View overlays.
