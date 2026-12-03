# LH Editor Refactoring

Unity 기반 실내 공간 편집기 프로젝트입니다. 사용자는 도면 또는 CAD 자료를 기준으로 벽과 방을 만들고, 문/창/가구를 배치한 뒤 작업 상태를 저장하거나 모바일 뷰어용 JSON으로 내보낼 수 있습니다.

## 실행 환경

- Unity Editor: `6000.0.66f2`
- 주요 씬: `Assets/Scenes/SampleScene.unity`
- 스크립트 루트: `Assets/Scripts`
- 테스트 루트: `Assets/Tests/Editor`
- 외부 도구: `tools/FurnitureAuthoringTool`
- 웹 버전: `web/` (.NET 10 SDK, Node.js 22 이상, [docs/web.md](docs/web.md))

## 핵심 편집 모드

| 모드 | 값 | 목적 |
|---|---:|---|
| `Default` | 0 | 벽 작성, 벽 endpoint 편집 |
| `RoomCreate` | 1 | 방 생성, 방 선택/이동/형상 편집 |
| `DetailEdit` | 3 | 벽 단일 선택·상세 편집, 문/창 편집 |
| `DoorInsert` | 6 | 문 배치 |
| `WindowInsert` | 7 | 창 배치 |
| `FurniturePlace` | 9 | 가구 배치 |
| `DrawingOverlayCalibrate` | 10 | 도면 오버레이 보정 |

View 모드는 `Top`과 `Perspective3D`로 나뉩니다. 현재 3D View는 편집보다는 검토와 확인 중심으로 동작합니다.

## 주요 기능 상태

| 기능 | 상태 | 요약 |
|---|---|---|
| 벽 작성/편집 | 높음 | 생성, handle 이동, `DetailEdit` 단일 선택, 길이/높이/두께 수정, 스냅, 문/창 opening 배치가 구현되어 있습니다. 문/창의 앞면(B001 난간 등)은 벽을 그린 방향과 상관없이 방 바깥을 향하며, 상세 패널에서 수동으로 반전할 수 있습니다. 벽 본체 드래그 이동·다중 선택·Undo/Redo는 지원하지 않습니다. |
| 방 생성/편집 | 중간 | 사각형/폴리곤 기반 수동 생성, 메타데이터, 재질 코드, 벽 연결 정보를 다룹니다. 생활 공간에는 걸레받이가, 현관의 트인 경계에는 디딤석이, 욕실·화장실 문 아래에는 문지방이 자동으로 생기고, 욕실·화장실 벽은 타일, 발코니·실외기실·세탁실 벽은 페인트로 방 쪽 면만 바뀌며 모바일 뷰어 export에도 들어갑니다. 자동 분할/병합은 보류 성격입니다. |
| 도면 오버레이 | 중간 | PNG/JPG/PDF 첫 페이지를 불러와 보정하고 표시합니다. 오버레이는 작업 보조 자료라 `.lhscene`에 저장하지 않습니다. 작업 상태를 불러온 뒤 필요하면 도면을 다시 불러와 보정합니다. |
| DWG/DXF 가져오기 | 중간 | ACadSharp 기반 레이어 선택과 벽 생성 흐름이 있습니다. 블록 삽입은 위치·배율·회전·배열을 적용해 가져오고, 숨긴 블록과 제외 레이어의 블록은 건너뜁니다. 호(arc)는 아직 가져오지 않습니다. |
| 가구 배치 | 중간 | `FurnitureCatalog` 기반 프리팹 배치, 회전, 삭제, 방 귀속, defect tuple export가 가능합니다. 가구가 속한 방은 배치·저장·불러오기·export에서 같은 규칙(가구 바닥 크기 전체 또는 중심점이 방 안, 현재 방 우선)으로 정합니다. 외부 패치 로더는 미완입니다. |
| 저장/로드 | 높음 | `.lhscene`으로 벽, opening, 방, 가구를 저장/복원합니다. 벽 텍스처 코드와 재질도 복원됩니다(문·창이 있는 벽 포함). 도면 오버레이는 저장하지 않으며, 불러오기 시 현재 오버레이를 지웁니다. "벽 곧게 펴기"는 1° 이내로 기운 벽을 축에 맞춰 모바일 뷰어와 같은 모양으로 만듭니다(오버레이 유지). |
| Export | 중간 | Legacy/Extended JSON DTO가 있습니다. `elements`, `defectCatalog`, golden fixture 검증은 후속 과제입니다. |
| UI/씬 계층/뷰 전환 | 높음 | 모드 버튼, 씬 계층 트리, Top/3D 전환, 3D 하이라이트/프레이밍 테스트가 존재합니다. |
| 웹 버전 | 낮음 | 브라우저에서 `.lhscene`을 열어 2D 평면도로 보고, 벽을 그리고 옮기고 지우고 길이·높이·두께를 고치고, 문·창을 추가·이동하고 크기·모델·앞면 방향을 고치고, 벽에 분할점을 만들어 끌고, 방을 그리고 옮기고 이름·종류·텍스처를 고치고, DWG/DXF 도면에서 벽을 가져오거나 이미지·PDF 도면을 깔고 축척을 맞춘 뒤 따라 그리거나 그림에서 벽과 문·창을 자동으로 인식해 만들고, 닫힌 영역마다 방을 자동으로 만들고, 벽·바닥·천장 재질을 그림으로 고르고, 기운 벽을 곧게 펴고, 방이 쓰는 벽과 걸레받이 제외 벽을 고르고, 가구를 놓고 옮기고 돌리고 하자를 고른 뒤 `.lhscene`으로 저장하거나 편집기와 같은 모바일 뷰어 export(legacy·extended)를 내려받습니다. 벽·바닥(재질 그림)·가구·문·창(카탈로그 모델)과 천장·걸레받이·디딤석·문지방·벽 마감을 3D로 볼 수 있습니다. 편집기와 같은 .NET 코어를 wasm으로 씁니다. |
| FurnitureAuthoringTool | 낮음 | manifest 작성/검증/WPF UI는 존재합니다. Unity Build Worker와 런타임 패치 로더가 핵심 미완 항목입니다. |

## 주요 문서

- [요구사항 정의서](docs/requirements.ko.md)
- [시스템 아키텍처 설계서](docs/architecture.md)
- [인터페이스 정의서](docs/interfaces.ko.md)
- [기능별 분석 및 완성도](docs/features.ko.md)
- [개선 방향 및 로드맵](docs/roadmap.ko.md)
- [웹 버전](docs/web.md)

## 코드 구조 요약

- `Assets/Scripts/Input`: Unity Input System을 편집 입력 프레임으로 변환합니다.
- `Assets/Scripts/Draw/Wall`: 벽 작성/편집, 핸들, 스냅, opening, Undo/Redo를 담당합니다.
- `Assets/Scripts/Room`: 방 생성, 방 그래프, 폴리곤 검증, 방 메타데이터를 담당합니다.
- `Assets/Scripts/Overlay`: 이미지/PDF 도면 오버레이 import, 보정, 표시를 담당합니다.
- `Assets/Scripts/Import`: DWG/DXF 파싱과 벽 오브젝트 생성을 담당합니다.
- `Assets/Scripts/Furniture`: 가구 카탈로그, 배치, 인스턴스 메타데이터를 담당합니다.
- `Assets/Scripts/ProjectPersistence`: `.lhscene` 작업 상태 저장/로드를 담당합니다.
- `Assets/Scripts/Export`: 모바일 뷰어용 JSON export를 담당합니다.
- `tools/FurnitureAuthoringTool`: 가구 manifest 작성과 향후 패치 빌드 파이프라인을 담당합니다.
- `web/`: 웹 버전. 코어를 브라우저 wasm으로 빌드한 것(`LH.Web.Interop`)과 React 화면(`app`)이 있습니다.

## 산출물 작성 기준

이 저장소의 장기 산출물은 한국어 문서를 기준으로 관리합니다. `docs/superpowers/specs`와 `docs/superpowers/plans`는 구현 전 설계 및 작업 계획 기록이며, 최종 산출물의 근거 자료로만 사용합니다.
