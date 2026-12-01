# Export Guide

- Mobile viewer schema draft: `docs/mobile-viewer-schema-v2.md`

## 목적

LH scene 데이터를 JSON으로 내보내는 경로와 사전 점검 포인트를 정리합니다.

## 진입점

- `Assets/Scripts/Export/LhSceneExporter.cs`
- `Assets/Scripts/Export/LhSceneExportBuilder.cs`

## 전제

- wall 데이터는 `Wall` 및 관련 매니저가 유지합니다.
- room 데이터는 `RoomManager`가 보유한 `Room` 목록을 기준으로 수집합니다.
- room polygon은 현재 `RoomCreate` 및 수동 polygon 편집 결과를 사용합니다.
- 방마다 가구(`furnish`)는 씬 계층 순서로 나갑니다. `.lhscene`에서 불러온 가구는 파일에 적힌 순서와 같습니다. 이전에는 순서가 정해져 있지 않아 같은 씬도 export할 때마다 순서가 달라질 수 있었습니다.
- 파일 쓰기 없이 JSON 문자열만 만들 때는 `LhSceneExporter.TryBuildExportJson`을 씁니다. 버튼 export와 golden 테스트가 같은 경로를 탑니다.

## export 전 점검

- `RoomManager`가 최신 room polygon을 반영했는지 확인
- top view 표시와 실제 room polygon이 일치하는지 확인
- DetailEdit에서 방금 바꾼 벽 길이/높이/두께가 즉시 적용되었는지 확인
- floor 시각 위치 정책과 export 데이터의 좌표 체계가 충돌하지 않는지 확인
- 앞뒤가 다른 문/창(B001 난간형 등)이 편집기와 같은 방향인지 확인

## 벽 id와 천장 높이

- LegacyExact export의 벽 `id`는 벽 이름의 마지막 숫자 묶음입니다(`wall07` → 7, `Wall (3)` → 3). 이름에 숫자가 없거나 앞의 벽과 숫자가 겹치면 아직 쓰이지 않은 가장 작은 id를 받고, 경고가 남습니다. 뷰어는 같은 id의 첫 벽만 방에 연결하므로 id 중복은 검증 오류로 막습니다.
- 방의 천장 높이는 방이 참조하는 벽(없으면 방을 만든 벽)의 가장 높은 윗면입니다. 높이를 알 수 있는 벽이 없으면 바닥에서 기본 벽 윗면 높이(`DrawManager` 벽 높이 + 바닥면 오프셋, 기본 22.01)만큼 올린 곳에 둡니다. 편집기 화면의 천장도 같은 규칙입니다.

## 벽 세그먼트

- LegacyExact export의 세그먼트 `position.x`·`scale.x`는 벽 길이(벽 `scale.x`)에 대한 비율입니다. 한 벽의 세그먼트는 정확히 `-0.5..0.5`를 채우므로, 뷰어의 문·창 구멍 위치와 폭이 편집기와 같습니다.
- 2026-12 이전 export는 `벽 길이 - 벽 두께`를 단위로 썼습니다. 그래서 뷰어에서 문·창 구멍이 넓게 보이고(예: 문 폭 +40~140mm), 문·창이 있는 벽은 양 끝이 반 두께 정도 더 길게 그려졌습니다. 필드 구성은 그대로라 예전 파일도 이전처럼 열립니다.

## 문/창 방향

- LegacyExact export는 문/창의 `angle`을 segment 기준 local 회전으로 씁니다. 기본값은 `(0, 0, 0)`이고, 이때 모델 앞면(B001 난간 쪽)은 벽을 그린 방향의 오른쪽에 놓입니다.
- 편집기에서 방향이 반전된 문/창(방 기준 자동 판정 또는 수동 반전)은 `angle = (0, 180, 0)`으로 내보냅니다. 필드 구성은 바뀌지 않으며, 반전되지 않은 문/창의 출력은 이전과 같습니다.

## 걸레받이

- 방마다 `roomData[].baseboard`에 걸레받이를 바닥·천장과 같은 surface 형태로 내보냅니다. legacy와 extended 모두 같습니다.
- 메쉬는 편집기 화면의 걸레받이와 같은 코어 코드(`BaseboardLayoutXZ`, `BaseboardMeshGeometry`)로 만듭니다. 꼭짓점은 방 `position` 기준이고, 아랫면은 그 형식의 바닥 높이(legacy 0.01, extended 0.1)에 맞춥니다.
- 걸레받이가 없는 방은 `meshType` 0과 빈 메쉬로 나갑니다. 해당하는 경우는 방 종류가 제외 대상일 때, 방을 "끄기"로 했을 때, 붙일 벽이 없을 때입니다. 빈 걸레받이는 검증 오류가 아닙니다.
- 걸레받이 설정이 없는 예전 `.lhscene`도 그대로 내보냅니다. 방 종류 규칙("자동")에 따라 걸레받이가 생깁니다.
- 필드만 추가한 변경이라 예전 뷰어는 `baseboard`를 무시하고 그대로 읽습니다.
- `texture`는 비어 있습니다. 걸레받이 재질은 뷰어가 정합니다.
- legacy 검증은 뷰어가 벽 끝을 5mm 넘게 옮기는 벽마다 경고를 남깁니다. 그보다 작은 차이는 12mm 두께 걸레받이 옆의 가는 틈이라 모바일 화면에서 거의 보이지 않습니다. 뷰어는 서로 가까운 벽 끝(가장 얇은 벽 두께의 55% 이내)을 평균 위치로 모으고, 1° 이내로 기운 벽을 축에 맞춥니다. 2026-12 이후 뷰어는 다른 벽 몸통 위에 놓인 벽 끝(T자 접합)은 옮기지 않고, 모든 벽 끝에 편집기처럼 최소 반 두께의 마감(cap)을 붙입니다. 경고도 이 규칙으로 계산합니다. 1° 이내로 기운 벽 때문에 생긴 경고는 "벽 곧게 펴기"(`docs/workflows.md` 4-1)로 없앨 수 있습니다. 이런 벽에서는 걸레받이와 바닥이 벽과 어긋날 수 있으니, 편집기에서 벽 끝을 정확히 이어 주세요. 경고만 남기고 내보내기를 막지는 않습니다.

## 웹 export

웹 버전도 같은 export를 만듭니다(`docs/web.md`). 규칙은 같은 코어 코드(`LhSceneExportAssembler`)이고, 입력 스냅샷을 장면 대신 작업 파일과 `web/data/lh-catalog.json`에서 만듭니다(`LhWorkStateExportSnapshotBuilder`). 숫자 끝자리가 회전 계산 차이로 다를 수 있고(golden 기준 상대 1e-3 이내), 웹은 SampleScene의 기본 텍스처를 씁니다.

## 메모

- 현재 문서화된 최근 변경은 주로 편집 UI/시각화 경로입니다.
- export 데이터 스키마의 변경은 선택 필드 `roomData[].baseboard` 추가뿐입니다(위 "걸레받이" 절). 나머지는 편집 결과가 최신 상태로 반영되는지 점검하는 것이 핵심입니다.
