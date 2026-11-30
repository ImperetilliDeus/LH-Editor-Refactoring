# 웹 버전

웹 버전은 Unity WebGL을 쓰지 않습니다. 화면은 TypeScript(React)로 만들고, 계산·규칙·저장 형식은 Unity 편집기와 같은 .NET 코어(`Assets/Scripts/Core`)를 브라우저용 WebAssembly(.NET `browser-wasm`)로 빌드해 씁니다. 방향과 코어 분리 과정은 [architecture.md](architecture.md) 9절에 있습니다.

## 현재 단계: 웹 3c-1 (방)

평면도 뷰어(웹 1)와 export(웹 2)에 벽 편집과 `.lhscene` 저장(웹 3a), 문·창 편집(웹 3b-1), 분할점 만들기·드래그(웹 3b-2), 방 편집(웹 3c-1)을 더했습니다. 가구 편집(웹 3c-2)은 아직 없습니다.

### 벽 편집 (웹 3a)

- 위쪽 버튼
  - "새 문서": 빈 문서를 만들고 "벽 그리기" 도구로 바꿉니다.
  - ".lhscene 열기": 편집기가 불러올 수 없는 파일이면 이유를 보여 주고 지금 문서를 그대로 둡니다.
  - "저장": 지금 문서를 `<파일명>.lhscene`(UTF-8 BOM)으로 내려받습니다. 편집기가 이 문서를 불러온 뒤 저장했을 때와 같은 내용입니다.
- "벽 그리기" 도구
  - 클릭할 때마다 선분이 하나씩 확정되며 이어집니다. 오른쪽 클릭이나 Esc로 끝냅니다. 미리보기 선과 길이(mm)가 따라다닙니다.
  - 새 벽의 기본값은 편집기와 같습니다: 두께 1.5, 높이 22, 중심 높이 11.01.
  - 끝점은 0.12 안에 있는 꼭짓점의 id를 받아 이웃 벽과 이어집니다.
- "선택" 도구
  - 네모 손잡이를 끌어 끝점을 옮깁니다. 같은 꼭짓점에 붙은 벽 끝이 모두 따라옵니다.
  - 반대쪽 끝이 분할점이면 일직선 벽 사슬 전체가 비율대로 늘거나 줄어듭니다.
  - 문·창이 있는 벽은 드래그 시작 상태를 기준으로 계산합니다. 문·창 위를 넘어 줄어들지 않고, 문·창은 움직이지 않은 끝을 기준으로 제자리를 지킵니다.
  - 다른 꼭짓점 0.12 안에서 놓으면 그 꼭짓점 위로 붙고 같은 id가 됩니다.
  - 빨간 손잡이는 분할점입니다. 웹 3b-2 절을 봅니다.
  - 벽을 클릭하면 선택됩니다(주황색). 빈 곳을 클릭하면 선택이 풀리고, 빈 곳을 끌면 화면이 이동합니다.
- 오른쪽 패널: 선택한 벽의 길이(mm)·높이·두께를 고칩니다. Enter를 누르거나 칸을 벗어나면 적용됩니다.
  - 길이: "시작점 고정"이면 끝점이, "끝점 고정"이면 시작점이 움직입니다. 움직인 끝의 꼭짓점을 쓰는 벽도 따라옵니다.
  - 문·창이 벽 밖으로 나가게 되는 길이는 거절합니다. 시작점이 움직이면 문·창 위치값을 보정해 제자리에 둡니다.
  - 높이는 바닥을 고정하고 바꿉니다.
- 삭제: 선택한 벽은 Delete 키나 "벽 삭제" 버튼으로 지웁니다.
  - 문·창이 있는 벽은 문·창과 함께 지워집니다.
  - 그 벽으로 만든 방(`wallIds`에 그 벽이 있는 방)도 지워집니다.
- 수정키는 편집기와 같습니다.
  - Alt: 10 단위 격자. 걸리면 다른 스냅은 보지 않습니다.
  - Shift: 시작점(드래그는 드래그 시작점) 기준 축 고정.
  - Ctrl: 거리 10 안의 꼭짓점 스냅. 벽 선 스냅(거리 5, 항상 켜짐)이 함께 걸리면 벽 선이 이깁니다.
  - 선을 그리는 첫 클릭에는 격자만 적용됩니다.
- 내보내기는 지금 문서를 기준으로 합니다(저장할 텍스트를 만든 뒤 export).
- Undo는 편집기에서 뺀 기능이라 웹에도 없습니다.
- 동작 방식
  - 웹의 `EditSession`(`web/LH.Web.Plan`)이 문서(`LhWorkStateDto`)를 들고 명령을 처리합니다. 판단은 모두 편집기와 같은 코어 규칙으로 합니다.
    - 스냅: `WallSnapRules`
    - 꼭짓점 id·병합: `WallVertexGraph`
    - 분할점 사슬: `LinearSplitChainPlanner`
    - 문·창이 있는 벽의 끝 드래그: `OpeningContainerEndpointDrag`, `OpeningSpanChange`
    - 길이·높이: `WallPropertyRules`
  - 저장은 코어의 `LhWorkStateSaveSnapshotBuilder`가 편집기의 불러오기를 데이터로 재현해(`LhWorkStateLoadReplay`) 저장 스냅샷을 만들고, 편집기와 같은 `LhWorkStateAssembler`로 씁니다. golden `*.resaved.lhscene`과 비교하는 테스트가 있습니다.

### 문·창 편집 (웹 3b-1)

- 추가: "선택" 도구로 벽을 고르면 오른쪽 패널에 "문 추가"와 "창 추가"가 나옵니다.
  - 각 버튼 옆에서 모델을 고릅니다. 목록은 카탈로그 순서이고 처음에는 첫 모델입니다. 고른 모델은 다른 벽을 골라도 유지됩니다.
  - 편집기처럼 위치는 고르지 않습니다. 벽 가운데에 가장 가까운 빈 구간에 들어가고, 구간이 좁으면 폭이 줄어듭니다.
  - 크기는 SampleScene의 기본값(문 900×2100×50, 하단 50mm, 창 900×800×50, 하단 800mm)에서 시작합니다. 카탈로그 모델의 기준 크기·하단 높이·최소·최대 크기를 적용하고, 깊이는 벽 두께 이하로 둡니다.
  - 빈 구간이 없거나 벽 위에 높이가 남지 않으면 추가하지 않고 이유를 보여 줍니다.
  - 새 문·창의 앞면은 "자동"이고, 추가하면 바로 선택됩니다.
- 선택과 이동
  - 문·창 구간을 클릭하면 문·창이 선택됩니다(주황 테두리). 손잡이가 문·창보다, 문·창이 벽보다 먼저 잡힙니다.
  - 끌면 벽을 따라 움직입니다. 벽 끝과 이웃 문·창에 닿으면 멈추고, 이웃을 넘어갈 수도 있습니다. 스냅은 없습니다.
- 오른쪽 패널(문·창 선택 시)
  - 모델: 바꾸면 크기를 새 모델에 맞춥니다. 기준 크기를 쓰는 모델(환기창 등 여섯 종)은 기준 크기와 카탈로그 하단 높이를 그대로 받습니다. 이때 편집기처럼 이웃과 겹치는지는 다시 보지 않습니다.
  - 폭(mm): 중심을 고정하고 이웃·벽 끝까지만 늘어납니다. 남는 폭이 없으면 거절합니다.
  - 높이(mm): 벽 위까지만 늘어납니다.
  - 깊이(mm): 벽 두께를 넘지 않습니다.
  - 하단 높이(mm): 벽 바닥에서 잰 높이입니다. 문·창이 벽 위로 나가지 않게 맞추고 높이를 다시 맞춥니다.
  - "방향 뒤집기": 앞면을 지금 보이는 쪽의 반대로 바꿉니다. 저장값은 "그린 방향 오른쪽"(Normal)이나 "왼쪽"(Flipped)이 되고 "자동"으로는 돌아가지 않습니다(편집기와 같음).
  - 삭제: "삭제" 버튼이나 Delete 키. 문·창만 지워지고 벽은 남습니다.
- 평면도에서 문·창 가운데의 짧은 선이 앞면 쪽입니다. "자동"은 편집기처럼 방 반대쪽을 앞면으로 봅니다.
- 동작 방식
  - 문·창 추가·크기·모델·뒤집기 규칙은 코어의 `OpeningEditRules`에 있고, 편집기의 문·창 패널도 같은 것을 호출합니다.
  - 수치 제한은 `OpeningLayoutService`·`OpeningNewSizeRules`가 정합니다.
  - 카탈로그의 문·창 크기 정보와 SampleScene의 기본값은 `web/data/lh-catalog.json`에서 읽습니다.

### 분할점 (웹 3b-2)

- 만들기: 툴바의 "분할점" 도구를 고르고 벽을 클릭합니다.
  - 클릭점을 벽에 투영한 위치에서 벽이 둘로 나뉘고, 나뉜 끝이 분할점(빨간 손잡이)이 됩니다.
  - 계속 클릭해 여러 개 만들 수 있습니다.
  - 벽 끝에서 0.01 안이나 문·창 위에는 만들지 않고 이유를 보여 줍니다.
  - 문·창이 있는 벽은 문·창이 있는 쪽으로 나뉩니다. 문·창이 없는 쪽은 일반 벽이 됩니다.
  - 나뉜 두 벽은 새 id를 받아 벽 목록 끝에 붙고, 앞쪽 벽이 선택됩니다.
  - 그 벽을 쓰던 방은 두 새 벽을 대신 씁니다(`wallIds`, 수동 선택, 걸레받이 제외).
  - 분할점을 지우는 기능은 편집기에도 웹에도 없습니다.
- 드래그: "선택" 도구에서 빨간 손잡이를 끕니다.
  - 그 점에서 만나는 일직선 벽들 위로만 움직이고, 끝에서 0.01 안으로는 가지 않습니다. 스냅과 병합은 없습니다.
  - 문·창이 있는 벽에서는 문·창 위에 멈추지 않고 가까운 가장자리 바깥으로 밀립니다.
  - 문·창을 지나쳐 갈 수는 있지만, 그 벽은 문·창을 모두 담을 만큼의 길이는 남깁니다.
  - 벽이 너무 짧아지는 위치는 무시하고 직전 위치에 둡니다.
- 놓을 때(재분배): 드래그 시작 때 문·창이 있던 벽이 놓은 점에서 일반 벽과 만나고 지나간 문·창이 있으면, 두 벽이 새 벽 둘로 바뀝니다. 지나간 문·창은 일반 벽 쪽 벽으로 넘어갑니다.
  - 이 규칙은 분할점이 아닌 끝을 끌어 놓을 때도 같습니다(편집기와 같음).
  - 분할점을 지나는 일직선 사슬을 바깥 끝으로 끌면 사슬 전체가 비율대로 늘거나 돌고, 그 끝의 다른 벽도 따라옵니다. 문·창이 있는 벽도 사슬이 정한 위치를 그대로 받습니다(`TryPlanSpan`의 `constrainsSplitEnd: false`, 편집기와 같음).
  - 분할점을 끄는 동안 평면도는 지금 놓았을 때의 결과를 보여 줍니다. 지나간 문·창은 떠밀리지 않고 제자리에서 옆 벽 쪽에 보이고, 놓으면 그대로 확정됩니다.
- 동작 방식
  - 드래그 제한·검증은 코어의 `SplitPointDragRules`가 정합니다.
  - 분할과 재분배의 꼭짓점 id·분할 표시는 `OpeningContainerSplitPlanner.PlanSplit`·`TryPlanRepartition`이, 방 벽 id 교체는 `LhWorkStateRoomWallIds`가 정합니다.
  - 편집기의 `HandleManager`·`WallOpeningPlacementManager`도 같은 코어 코드를 호출합니다.

### 편집기와 다른 점 (웹 3a)

- 편집기는 꼭짓점 스냅 거리를 화면 픽셀로 잽니다. 웹은 월드 단위(10)로 잽니다.
- 편집기는 벽을 더블클릭해 그리기를 시작합니다. 웹은 "벽 그리기" 도구를 고르면 바로 그립니다.
- 다중 선택은 없습니다(편집기도 편집 모드는 단일 선택).

### 방 (웹 3c-1)

- 그리기: 툴바의 "방 그리기" 도구를 고르고 꼭짓점마다 클릭합니다.
  - 첫 점에서 0.2(또는 화면 32px) 안을 클릭하거나 Enter를 누르면 닫혀 방이 생깁니다. 오른쪽 클릭이나 Esc는 취소합니다.
  - 직전 점에서 0.1 미만인 클릭은 무시합니다.
  - 수정키는 벽 그리기와 같습니다(Alt 격자, Shift 축 고정, Ctrl 꼭짓점). 벽 꼭짓점, 방 꼭짓점, 그리는 중인 점, 벽 선에 붙습니다.
  - 변이 0.1보다 짧거나 서로 교차하면 만들지 않고 이유를 보여 줍니다.
  - 같은 모양의 방이 이미 있으면 새로 만들지 않고 그 방을 선택합니다.
  - 새 방은 손으로 그린 방(`isManualRoom`)입니다. 이름은 `room NN`이고, 바닥·천장 텍스처는 기본값, 바닥 높이 보정(`placementOffset`)은 0.01입니다.
- 선택: "선택" 도구에서 방 안을 클릭하면 그 점을 포함하는 방 가운데 가장 작은 방이 선택됩니다(주황 테두리).
  - 고르는 순서는 벽 손잡이, 선택한 방의 꼭짓점, 문·창, 벽, 방입니다.
  - 벽이나 문·창을 고르면 방 선택은 풀립니다.
- 이동: 방 안을 끌면 방 전체가 옮겨집니다. 스냅은 그리기와 같습니다.
- 꼭짓점: 선택한 방의 동그란 손잡이를 끌어 옮깁니다.
  - Alt는 격자에 붙고, Shift를 함께 누르면 축도 고정합니다. Shift만 누르면 가장 가까운 벽 면에 붙습니다.
  - 모양이 꼬이거나 변이 0.1보다 짧아지는 위치는 무시합니다. 놓을 때 모양이 올바르지 않으면 처음 모양으로 돌아갑니다.
- 오른쪽 패널(방 선택 시)
  - 이름, 방 코드, 고유 코드, 바닥·천장 텍스처 코드: Enter를 누르거나 칸을 벗어나면 적용됩니다. 텍스처 코드를 비우면 기본값(F001, C001)이 됩니다.
  - 종류: `RoomType.asset`의 이름 목록입니다. 고르면 그 종류의 코드가 방 코드를 덮어씁니다(편집기와 같음).
  - 걸레받이: 자동, 항상 설치, 설치 안 함
  - 넓이(m²)는 읽기 전용입니다.
  - 삭제: "방 삭제" 버튼이나 Delete 키
- 동작 방식
  - 다각형 정리·검증, 같은 모양 찾기, 그리기 닫기, 가장 작은 방 고르기, 이동, 꼭짓점 검증, 종류 → 코드, 메타데이터, 벽 면 스냅은 코어의 `RoomEditRules`에 있습니다.
  - 편집기의 `RoomManager`, `RoomCreateManager`, `RoomHandleManager`, `RoomAuthoringPanelManager`도 같은 것을 호출합니다.
  - 그리기 설정값은 카탈로그의 `roomDefaults`(SampleScene 값)에서 읽습니다.

### 편집기와 다른 점 (웹 3c-1)

- 방 삭제는 웹에만 있습니다. 편집기는 방을 직접 지우지 못하고, 벽을 지울 때만 그 벽의 방이 함께 지워집니다.
- 편집기는 방 만들기 모드에서 빈 곳을 더블클릭해 그리기를 시작합니다. 웹은 "방 그리기" 도구를 고르면 바로 그립니다.
- 수동 벽 선택(방에 속한 벽 고르기), 걸레받이 제외 벽 목록, 걸레받이 "자동"의 판정 표시는 아직 없습니다.
- 편집기는 이름을 한 글자 입력할 때마다 반영합니다. 웹은 Enter를 누르거나 칸을 벗어날 때 반영합니다.

### 편집기와 다른 점 (웹 3b-2)

- 분할점 드래그 중 표시: 편집기는 지나간 문·창을 줄어드는 벽 안에 밀어 넣어 보여 주다가(문 표시는 숨김) 놓을 때 옆 벽으로 옮깁니다. 웹은 끄는 동안에도 놓은 결과를 미리 보여 줍니다.
- 재분배 뒤 방: 편집기는 방 그래프 전체를 다시 맞춥니다. 웹은 방 그래프가 없으므로, 분할과 같은 규칙(지운 벽 id를 겹치는 새 벽 id로)으로 방의 벽 id를 바꿉니다.
- 분할 뒤 선택: 편집기는 문·창이 있는 벽을 나누면 분할점에 가장 가까운 보이는 조각을 선택합니다. 웹은 앞쪽 벽을 선택합니다.
- 편집기는 "분할점 추가" 버튼을 누른 뒤 벽을 한 번 클릭합니다. 웹은 "분할점" 도구를 고른 동안 클릭할 때마다 만듭니다.

### 편집기와 다른 점 (웹 3b-1)

- 편집기는 벽의 마지막 문·창을 지우면 벽 id를 새로 만듭니다. 웹은 벽 id를 그대로 둡니다.
- 편집기는 문·창이 선택되지 않았을 때 크기 칸에 값을 넣으면 다음 새 문·창의 기본값이 바뀝니다. 웹에는 이 기능이 없고 SampleScene의 기본값을 씁니다.
- 편집기는 문·창을 고르면 그 모델이 "추가" 드롭다운에도 반영됩니다. 웹은 추가할 모델을 따로 고릅니다.
- 문 경첩 방향(`doorOpensRight`)과 상하 뒤집기(`doorVerticalFlip`)는 편집기에도 바꾸는 화면이 없어 웹에도 없습니다. 저장된 값은 그대로 둡니다.
- 편집기는 문·창 추가가 실패해도 벽을 문·창 벽 묶음으로 바꿔 둡니다. 웹은 벽 하나에 문·창 목록이 붙는 저장 형식을 그대로 다루므로 그런 상태가 생기지 않습니다.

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

문·창·가구 카탈로그, `RoomType.asset`, SampleScene의 RoomManager·RoomCreateManager·RoomHandleManager·DrawManager·WallOpeningPlacementManager 값을 바꾸면 다음을 합니다.

1. Unity 메뉴 `LH/Web/Export Catalog Data`를 실행하면 `web/data/lh-catalog.json`이 갱신됩니다. Editor를 닫은 상태에서는 `Unity.exe -batchmode -quit -projectPath . -executeMethod LhWebCatalogExporter.ExportFromMenu`로도 됩니다.
2. 바뀐 파일을 커밋합니다. 잊으면 EditMode 테스트 `WebCatalogDataTests`가 실패해 알려 줍니다.
3. 웹은 `npm run build:core`로 다시 빌드합니다.

- 방 종류 코드는 편집기가 실행 중 LH 서버에서 받아 `RoomType.asset`에 덮어씁니다. 웹은 커밋된 에셋 값을 씁니다.

## 구조

| 위치 | 역할 |
|---|---|
| `web/LH.Web.Plan` | `.lhscene`(`LhWorkStateDto`)을 평면도 데이터(`FloorPlan`)로 바꾸는 .NET 라이브러리. 코어(`core/LH.Core`)를 참조하고, JSON은 System.Text.Json 소스 생성으로 씁니다 |
| `web/LH.Web.Plan/SceneExporter.cs` | `.lhscene` → legacy/extended export. 카탈로그 데이터는 임베디드 리소스 |
| `web/LH.Web.Plan/EditSession.cs`, `EditApi.cs` | 벽·문·창 편집 세션과 그 명령. 명령마다 `{ ok, error, plan, point, text, openingTypes }`를 돌려줍니다. `plan`에는 꼭짓점 손잡이(`handles`), 선택한 벽(`selectedWall`)과 문·창(`selectedOpening`), 문·창의 앞면 방향(`isFlipped`, `front`)이 들어갑니다 |
| `web/LH.Web.Interop` | 브라우저용 .NET wasm 앱. `[JSExport]`로 `CoreVersion()`, `LoadPlan(text)`, `ExportScene(text, mode)`와 편집 명령 `Edit*`(`EditOpen`, `EditAddWall`, `EditDrag`, `EditAddOpening`, `EditDragOpening`, `EditSplitWall`, `EditSave` 등)를 엽니다. 문자열과 숫자만 주고받습니다 |
| `web/LH.Web.Tests` | 평면도와 export를 편집기의 golden 작업 파일·export로 검증하는 NUnit 테스트, 편집 세션 시나리오(`EditSessionTests`, `OpeningEditSessionTests`, `SplitPointEditSessionTests`, `RoomEditSessionTests`) |
| `web/data/lh-catalog.json` | Unity 에셋에서 뽑은 카탈로그 데이터(`LhWebCatalogData`) |
| `web/app` | Vite + React + TypeScript 화면. `src/core/lhCore.ts`가 wasm 코어를 한 번만 띄우고, `src/plan/PlanCanvas.tsx`가 Canvas로 그리며 도구 입력을 받고, `src/plan/WallPanel.tsx`가 선택한 벽의 속성과 문·창 추가를, `src/plan/OpeningPanel.tsx`가 선택한 문·창을 고칩니다 |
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

- `npm run smoke`는 publish한 wasm 코어를 Node에서 띄워 golden 작업 파일 두 개를 읽고, 벽·방·가구·문창 수와 legacy·extended 내보내기를 확인합니다. 벽 두 개를 그려 꼭짓점을 끌고 저장한 뒤 다시 여는 흐름과, 문을 추가해 폭을 바꾸고 뒤집은 뒤 저장해 다시 여는 흐름, 벽을 나누고 분할점을 끈 뒤 저장해 다시 여는 흐름, 방을 그리고 이름·종류를 정해 저장해 다시 여는 흐름도 확인합니다. 트리밍으로 코어가 깨지면 여기서 실패합니다.
- 코어 쪽 `WorkStateExportFromDataTests`(Unity EditMode와 `core/LH.Core.Tests` 양쪽에서 실행)와 웹 `SceneExporterTests`가 데이터만으로 만든 export와 저장 결과를 golden과 비교합니다.
- 편집 규칙의 순수 테스트는 `WallEditRulesTests`, `OpeningEditRulesTests`, `SplitPointRulesTests`, `RoomEditRulesTests`(모두 양쪽에서 실행)에 있습니다.

## 다음 단계

- **웹 3c-2: 가구**: 가구 배치·이동·회전·삭제와 위치 코드. 웹 카탈로그에 크기 배율·프리팹 스케일·배치 보정값·표시 이름이 없고, 하자 코드 목록은 편집기가 실행 중 LH 서버에서 받아 오므로 먼저 정해야 합니다.
- **방 벽 목록**: 수동 벽 선택과 걸레받이 제외 벽 목록(걸레받이 후보 벽 계산을 코어로 옮겨야 함).
