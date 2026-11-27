# Workflows

현재 프로젝트의 대표 동작 흐름입니다.

## 1. 벽 작성

1. `Default` 모드 진입
2. 벽을 그리거나 endpoint handle로 조정. 벽 위치를 바꿀 때도 handle만 사용한다(벽 본체 드래그 이동 없음)
3. handle snap이 필요하면 `Ctrl`을 누른 상태에서 드래그
4. handle을 다른 꼭짓점 가까이(0.12 이내)에 놓으면 그 꼭짓점 위치로 붙고 하나의 꼭짓점이 된다. 문·창이 있는 벽의 끝도 같다
5. `Default`에서 벽을 클릭해도 선택되지 않는다

## 2. room 작성

1. `RoomCreate` 모드 진입
2. 빈 공간을 드래그해서 room 생성
3. 기존 room 클릭 시 선택
4. room drag로 이동
5. room handle drag로 polygon 수정
6. 생성된 `Floor` 시각 오브젝트는 월드 `y = 0.1`에 배치

## 3. DetailEdit 벽 편집

1. `DetailEdit` 모드 진입
2. 벽 클릭으로 선택(한 번에 하나만, 다른 벽을 클릭하면 교체, 우클릭으로 해제). 선택한 벽의 길이 라벨이 표시된다
3. 길이/높이/두께 입력 적용
4. 입력 직후 3D / top view / room 정보가 즉시 갱신
5. 문/창 배치 또는 opening container 재구성. 벽에 칠한 텍스처(재질과 코드)는 문/창을 놓거나 옮기거나 지워도, 벽을 분할하거나 되돌려도 유지된다. 문/창이 있는 벽의 한 구간을 칠하면 그 벽 전체가 같은 텍스처가 된다
6. 문/창 방향은 자동으로 정해진다: 앞면(B001 난간 쪽)이 벽 양옆 중 방 폴리곤이 없는 쪽을 향한다. 방이 없거나 양쪽 모두 방이면 벽을 그린 방향을 따른다. 방을 나중에 그리거나 옮겨도 다시 맞춰진다
7. 자동 결과가 맞지 않으면 문/창 상세 패널의 방향 반전 버튼으로 바꾼다. 반전한 방향은 저장되고 이후 자동 판정보다 우선한다

## 4. handle drag

1. `HandleManager`가 vertex group을 구성
2. 일반 endpoint는 연결된 wall vertex를 같이 이동
3. split point는 허용된 선분 위에서 슬라이드
4. T자 접합은 split point 기준으로 host wall을 따라 이동

## 5. wall 시각 갱신

1. wall geometry가 변경됨
2. `HandleManager` / `WallPropertyInputManager` / `WallSelectionManager`가 관련 refresh 수행
3. top view는 dirty flag로 다시 그림
4. 3D wall object는 인접 벽의 방향/두께를 참고해 end-cap을 재계산

## 6. 가구 배치

1. `FurniturePlace` 모드에서 카탈로그 항목을 골라 배치
2. 가구가 속한 방은 가구 바닥 크기가 통째로 방 안에 있거나 중심점이 방 안이면 그 방이다. 이미 속한 방이 이 조건을 만족하면 그 방을 유지한다. 배치·저장·불러오기·export가 모두 같은 규칙을 쓴다
3. 하자 코드의 방 코드(`mntnCd`)는 가구가 속한 방의 코드로 정해진다

## 7. export

1. 최종 편집 상태 확인
2. room / wall / opening 데이터가 최신인지 확인
3. exporter 실행
