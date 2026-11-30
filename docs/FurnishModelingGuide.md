# Furnish 모델링 생성 가이드

최종 확인일: 2026-11-19

이 문서는 이전 대화 내용 없이도 Codex가 이 프로젝트의 Furnish 모델을 제작하고, Catalog 등록 및 LH 모바일 뷰어 동기화까지 진행하기 위한 작업 지침이다. 대상은 가구와 설비이며, 문/창호 Opening 생성 규약을 대신하지 않는다.

## 1. 새 대화에서 시작하는 방법

다음과 같이 요청한다. 참고 이미지가 있다면 새 대화에도 첨부한다. 이전 대화의 임시 첨부 경로가 계속 존재한다고 가정하지 않는다.

```text
docs/FurnishModelingGuide.md와 docs/ParametricFurnishModelingRules.md를 읽고
현재 코드를 확인한 뒤 아래 Furnish를 제작해줘.

코드: XX001
종류: [가구 또는 설비 이름]
치수: 폭 W mm x 높이 H mm x 깊이 D mm
설치 방식: [바닥 설치 / 벽 부착 / 천장까지 밀착]
외관: [색상, 재질, 문 개수, 선반, 배관 등]
참고 이미지: [첨부]
치수 추정 허용 범위: [미지정 부분만 추정 등]
모바일 뷰어 동기화: [진행 / 제외]

FBX 없이 재생성 가능한 Editor 생성기로 구현하고,
Prefab, Mesh, Material, 썸네일, FurnitureCatalog 등록까지 처리해줘.
실제 실행한 검증과 실행하지 못한 검증을 구분해서 보고해줘.
```

문서와 현재 구현이 다르면 실제 코드를 확인하고 차이를 설명한다. 새 세션은 이전 세션의 완료 보고를 현재 상태의 증거로 삼지 않는다.

## 2. 프로젝트와 확인할 파일

- Editor 프로젝트: `E:/Unity/LH Editor_Refactoring`
- Unity 버전: `ProjectSettings/ProjectVersion.txt` 기준 현재 `6000.0.66f2`
- 모바일 뷰어 기본 경로: `E:/Unity/LHM_260212` (실행 전에 존재 여부 확인)

아래 경로는 Editor 프로젝트 기준 상대 경로다.

| 파일 | 용도 |
| --- | --- |
| `docs/ParametricFurnishModelingRules.md` | 단위, 원점, 구조, Catalog, 하자 코드 상세 규약 |
| `Assets/Editor/SC001ShoeCabinetPrefabGenerator.cs` | 직육면체 수납장 생성 참고 |
| `Assets/Editor/BO001BoilerPrefabGenerator.cs` | 설비 본체와 원통 배관 생성 참고 |
| `Assets/Scripts/Furniture/FurnitureCatalog.cs` | 등록 데이터의 실제 필드와 기본값 |
| `Assets/Prefabs/Furniture/FurnitureCatalog.asset` | 런타임 가구 배치 목록에 사용하는 Catalog |
| `Assets/Scripts/Furniture/FurnitureInstance.cs` | 런타임 인스턴스와 Bounds 처리 |
| `Assets/Scripts/Furniture/FurniturePlacementManager.cs` | 배치, 회전, 크기 적용 |
| `Assets/Scripts/Editor/FurnitureCatalogBuilder.cs` | 기존 Prefab 스캔 및 AssetPreview 썸네일 생성 |
| `Assets/Scripts/Editor/FurnishModelViewerSyncWindow.cs` | Furnish 뷰어 동기화 도구 |
| `Assets/Scripts/Furniture/FurnitureDefectPanelController.cs` | 위치/부위자재 선택 UI |
| `Assets/Scripts/Furniture/LhDefectCodeService.cs` | 하자 코드 API 조회 |
| `docs/viewer-v1-json-contract.md` | 뷰어 내보내기 계약 참고 |

주의: `Assets/Prefabs/Furniture/Models/Prefabs/Furnish.asset`는 런타임 `FurnitureCatalog.asset`와 다른 자산이다. 새 가구 배치 목록 등록 대상으로 혼동하지 않는다.

## 3. 필수 제작 규약

### 단위와 좌표

```text
1 Unity unit = 100 mm
unitySize = millimeters / 100
X = 폭, Y = 높이, Z = 깊이
root 원점 = 바닥 중앙
root position = (0, 0, 0)
root rotation = identity
root localScale = (1, 1, 1)
새 모델의 Catalog scaleMultiplier = 1
```

예: `1000 x 2150 x 500 mm`는 `Vector3(10f, 21.5f, 5f)`이다. Unity의 일반적인 미터 관례로 변환하지 않는다.

SC001과 BO001은 정면이 대체로 `-Z` 방향이다. 새 모델도 이를 기본으로 삼고 기존 배치 방향과 함께 검증한다. 축 보정이나 치수 보정을 root 회전/scale에 숨기지 않는다.

벽부착형도 이 프로젝트의 기본 원점 규약을 따른다. 설치 높이와 바닥 기준 높이를 먼저 정하고 child 위치 또는 검증된 placementOffset으로 표현한다. 천장 밀착은 고정 높이만으로 모든 방에서 보장되지 않으므로 실제 방의 바닥/천장 높이를 확인한다.

### 구조와 자산 위치

```text
{CODE}                         # root BoxCollider
  Visuals
    Fixed_Body_...
    Stretch_Panel_...
    Repeat_Pipe_01
  Colliders                    # 추가 충돌체가 필요한 경우만
```

```text
Assets/Editor/{CODE}{ModelName}PrefabGenerator.cs
Assets/Prefabs/Furniture/Models/Prefabs/Furnish/{CODE}.prefab
Assets/Prefabs/Furniture/Models/Prefabs/Furnish/{CODE}_Meshes.asset
Assets/Prefabs/Furniture/Models/Materials/Furnish/{CODE}/...
Assets/Prefabs/Furniture/Models/Textures/Furnish/{CODE}/...
Assets/Prefabs/Furniture/FurnitureCatalog_Thumbnails/{CODE}.png
```

- 코드, root 이름, Prefab 파일명을 일치시킨다. 기존 코드와 충돌하면 덮어쓰지 않는다.
- FBX 없이 Unity primitive 또는 저장된 procedural Mesh를 사용한다.
- Generator는 Editor 전용으로 만들고 최종 Prefab이 런타임 생성기에 의존하지 않게 한다.
- `FurnitureInstance`는 런타임에서 추가하므로 Prefab에 미리 붙이지 않는다.
- 선택용 root BoxCollider는 non-trigger로 둔다. primitive 자식에 자동 생성된 불필요한 Collider를 남기지 않는다.
- 모바일 뷰어에 복사되지 않는 Editor 전용 컴포넌트나 사용자 정의 런타임 스크립트에 모델을 의존시키지 않는다.

### 치수와 충돌체

기본 BoxCollider는 `center=(0,H/2,0)`, `size=(W,H,D)`이다. 단, 실제 모델의 비대칭 돌출부가 있다면 실측한 root-local Bounds에 맞춰 center와 size를 조정한다.

문짝, 손잡이, 배관, 상부 덕트까지 포함한 전체 치수인지 본체 치수인지 구분한다. `AuthoredSize` 상수만 맞추고 실제 Renderer가 그 밖으로 크게 돌출되는 모델을 완료 처리하지 않는다. Catalog `boundsSize`도 최종 형상과 일치시킨다. 경미한 문짝 간격 등 의도적인 오차는 수치와 이유를 기록한다.

## 4. 제작 순서

1. `git status --short`와 관련 파일을 읽고 기존 사용자 변경을 보존한다.
2. 코드 중복, 치수, 설치 기준, 정면 방향을 확정한다. 이미지 추정치는 확정 치수와 구분해 기록한다.
3. 생성기를 작성한다. 형상, 치수, 분할 개수, 간격은 상수나 입력 파라미터로 명확히 관리한다.
4. Material과 Mesh를 영속 자산으로 저장한 뒤 Prefab을 저장한다. 임시 GameObject는 오류가 나도 정리되도록 한다.
5. 썸네일을 생성하고 해당 Catalog 항목만 추가/갱신한다.
6. Unity에서 생성기를 실행하고 Console 및 Prefab을 검수한다.
7. 배치, 저장/로드, JSON 내보내기를 검증한다.
8. 요청된 경우 뷰어 동기화 후 뷰어에서도 검수한다.

### 생성기 구현 시 주의

- SC001/BO001은 구조 참고용이지 모든 구현이 검증된 템플릿은 아니다.
- 기존 생성기는 Mesh asset을 삭제 후 생성하는 부분이 있다. 새 생성기에서는 가능하면 기존 Mesh/Material을 갱신하여 `.meta` GUID 및 참조를 보존한다. Mesh sub-asset의 local fileID 안정성도 확인한다.
- 같은 입력으로 재실행해도 Catalog 항목이 중복되지 않아야 한다.
- 치수 변경 시 생성기, 실제 Mesh/child 위치, Collider, Catalog, 썸네일을 함께 갱신한다. Prefab만 수동 수정하면 재생성 시 사라진다.
- 기존 항목 수정에서는 `exportCode`, `nativeCode`, 사용자 지정 `defects` 등을 임의로 초기화하지 않는다. 기존 생성기의 초기화 코드를 그대로 복사하지 않는다.
- Mesh는 winding, normal, UV, bounds를 검수한다. 박스의 면 경계나 원통 캡이 의도치 않게 부드럽게 보이지 않도록 정점을 구성한다.
- 곡선/주름 배관이 필요하면 실제 형상으로 표현한다. 이름에만 Corrugated를 붙인 직선 원통을 사진과 동일한 완성품으로 보고하지 않는다.
- Material은 Editor와 뷰어의 Render Pipeline 양쪽에서 확인한다. Emission만으로 주변 표면에 실제 조명이 비친다고 가정하지 않는다.
- 임의의 고해상도 텍스처, 불필요한 세부 Mesh, 다수의 개별 Material을 피하고 모바일 성능을 고려한다.

## 5. Catalog 등록

신규 항목의 기본값은 다음과 같다.

```text
code                 = {CODE}
exportCode           = {CODE}  # 외부 계약 코드가 다르면 합의된 값
nativeCode           = ""      # 공식 값이 있을 때만 입력
displayName          = 사용자와 합의한 표시명
prefab               = 생성한 Prefab
thumbnail            = 생성한 Texture2D
placementOffset      = (0, 0, 0)
defaultEulerAngles   = (0, 0, 0)
boundsSize           = 검증된 실제 크기
scaleMultiplier      = 1
defects              = []      # 공식 코드가 미정인 신규 항목
```

`FurnitureCatalogItem.DefaultScaleMultiplier`는 현재 `0.1`이다. 새 항목을 기본 생성만 하면 모델이 작아질 수 있으므로 **반드시 1을 명시한다**. 기존 legacy 항목의 배율은 일괄 수정하지 않는다.

배포된 코드를 바꾸거나 root 기준을 옮기면 저장/로드 및 내보내기 위치가 달라질 수 있다. 수정 후 기존 저장 데이터도 확인한다.

## 6. 아이콘/썸네일 생성

가구 목록은 Catalog 항목의 `thumbnail`을 사용한다. PNG 파일 생성만으로 끝내지 말고 Texture2D 참조를 연결한다.

- SC001/BO001 생성기의 `CreateThumbnail()`은 간단한 도형으로 PNG를 그리는 방식이며 실제 3D 스냅샷이 아니다.
- 실제 모델 이미지가 필요하면 임시 카메라와 RenderTexture 등으로 촬영해 PNG를 저장하고, RenderTexture/camera/임시 인스턴스를 정리한다. 모델 전체가 보이도록 Bounds에 맞춰 프레이밍한다.
- 기존 `Tools/LH/Furniture Catalog Builder`는 `AssetPreview`를 이용해 썸네일을 생성한다.

주의: Builder의 `Rebuild Catalog`는 썸네일 한 장만 갱신하는 명령이 아니다. 스캔 결과로 목록을 재작성하고 일부 필드를 다시 계산한다. 신규 모델 하나의 아이콘을 위해 실제 Catalog 전체를 재생성하지 않는다. 필요하면 임시 Catalog에서 생성한 썸네일만 실제 항목에 연결하거나 개별 생성기를 사용한다.

흰색 모델도 배경과 구분되는지, 상부 배관이 잘리지 않는지, 목록에서 빈 아이콘으로 보이지 않는지 확인한다.

## 7. Unity 실행

현재 참고 생성기의 메뉴:

```text
LH/Generate/SC001 Shoe Cabinet Prefab
LH/Generate/BO001 Boiler Prefab
```

새 생성기도 `LH/Generate/{CODE} {Model Name} Prefab` 메뉴와 호출 가능한 `public static Generate()`를 제공한다.

Unity가 해당 프로젝트를 열고 있으면 같은 프로젝트에 별도 batchmode 프로세스를 실행하지 않는다. 사용자의 Unity를 강제로 닫지 않는다. 열려 있는 Editor에서 메뉴를 실행하거나, 실행이 불가능하면 생성 코드 작성과 자산 생성 미실행 상태를 구분해 알린다. 라이선스 오류나 컴파일 오류가 있으면 생성 성공으로 보고하지 않는다.

## 8. LH 모바일 뷰어 동기화

Editor Catalog 등록만으로 뷰어가 자동 갱신되지는 않는다. 모델 변경 및 재생성 후에는 다시 동기화해야 한다.

1. Editor에서 `LH/Furnish Models/Sync Furnish Models To Viewer`를 연다.
2. `Viewer Project Path`가 실제 뷰어 프로젝트인지 확인한다.
3. `Furniture Catalog`에 런타임 Catalog를 지정한다.
4. `Sync All Furnish Models`를 끄고 `Furnish Code`에 대상 코드를 입력한다.
5. `Sync Selected Furnish Code`를 실행한다.
6. 뷰어 Unity에서 import/컴파일을 기다린 뒤 해당 코드를 로드한다.

기존 모델은 `Sync SC001 To Viewer`, `Sync BO001 To Viewer` 전용 메뉴도 있다. 새 코드마다 전용 메뉴를 추가할 필요는 없다. 전체 동기화는 관련 없는 모델까지 덮어쓸 수 있으므로 필요한 경우에만 사용한다.

기본 경로 매핑:

| Editor | Viewer |
| --- | --- |
| `Assets/Prefabs/Furniture/Models/Prefabs` | `Assets/Test/Models/Prefabs` |
| `Assets/Prefabs/Furniture/Models/Materials` | `Assets/Test/Models/Materials` |
| `Assets/Prefabs/Furniture/Models/Textures` | `Assets/Test/Models/Textures` |
| `Assets/Shaders` | `Assets/Test/Models/Shaders` |

도구는 동일 GUID의 뷰어 자산이 이미 있으면 그 경로를 우선 사용한다. 따라서 복사 위치를 고정 경로로 단정하지 말고 manifest와 실제 파일을 확인한다.

추가 출력은 뷰어 프로젝트 기준 다음과 같다.

```text
Assets/Test/Models/Prefabs/Furnish.asset
Assets/Test/Models/Prefabs/FurnishModelManifests/{EXPORT_CODE}.json
```

- 뷰어 등록 키는 `exportCode`, 비어 있으면 `code`이다. JSON furnish의 `code`와 일치해야 한다.
- `.meta`도 함께 복사해 GUID를 유지한다. Editor의 legacy `Furnish.asset`를 뷰어 preset에 통째로 덮어쓰지 않는다.
- 현재 도구는 `.cs` 의존성을 복사하지 않으며 경로 매핑 밖의 의존성이 누락될 수 있다.
- Material의 Render Pipeline을 자동 변환해 주는 도구가 아니다. 분홍색 Material과 Shader 누락을 별도로 확인한다.
- manifest는 동기화 메타데이터이지 뷰어 런타임이 모든 Catalog 설정을 적용한다는 보장이 아니다. 크기/회전/offset은 실제 export-load로 검증한다.
- preset의 GUID와 local fileID가 실제 Prefab root를 가리키는지 확인한다. 현재 복사본 root 판별 구현은 YAML의 첫 GameObject를 사용하므로 복잡한 Prefab에서는 특히 확인한다.
- 뷰어 폴더가 현재 세션의 쓰기 허용 범위 밖이면 승인 절차를 따른다. 권한 제한을 우회하지 않는다.

## 9. 하자 유형 목록과 모델링의 관계

현재 Furnish UI는 위치 코드 `2=벽`을 포함하며, 부위자재 목록은 API 데이터의 `mblLocCd`와 선택한 위치 코드가 일치하고 `mblMtrlCd`가 비어 있지 않은 항목으로 구성된다. 공간 코드가 Prefab에 없다는 이유만으로 목록이 비었다고 단정하지 않는다.

신규 모델의 `defects=[]` 자체가 전체 API 목록을 막는다는 뜻은 아니다. 목록이 비면 선택 상태, 위치 코드, API 응답, UI template/참조, 필터 결과 로그 순으로 확인한다.

`LhDefectCodeService`의 HTTP 503은 서버 가용성 문제를 먼저 확인한다. 이를 해결하려고 모델에 임의 공간/부위자재 코드를 채우지 않는다.

## 10. 현재 참고 모델

| 코드 | 종류 | 생성기 선언 크기 (mm) | Unity 크기 |
| --- | --- | --- | --- |
| SC001 | 화이트 현관 신발장, 상하부 문과 중앙 오픈 선반 | 1000 x 2150 x 500 | 10 x 21.5 x 5 |
| BO001 | 보일러 본체, 하부 점검함, 상부 배관 | 약 700 x 1300 x 300 | 7 x 13 x 3 |

표는 생성기 선언값이며 실제 전체 Bounds 검수 결과가 아니다. 특히 BO001의 상부/측면 배관은 선언 범위 밖으로 돌출될 수 있으므로 그대로 복사하지 말고 측정한다. SC001도 문짝 돌출을 포함한 실제 깊이를 확인한다.

## 11. 완료 검수와 보고

- [ ] 코드 중복이 없고 요청 치수 또는 명시한 추정치에 맞는다.
- [ ] 생성기를 실제 실행했으며 재실행해도 항목이 중복되지 않는다.
- [ ] Prefab의 영속 Mesh/Material 참조가 유효하고 Missing Script가 없다.
- [ ] 정면/측면/상면에서 형상이 의도와 맞고 면 누락이나 심한 음영 오류가 없다.
- [ ] root 기준, Renderer Bounds, Collider, Catalog boundsSize가 서로 일관된다.
- [ ] 새 항목 scaleMultiplier가 1이며 썸네일이 연결되어 있다.
- [ ] 배치/선택/회전/삭제가 동작하고 겹침 판정이 지나치게 넓거나 좁지 않다.
- [ ] 저장/로드 후 크기와 위치가 유지되며 export code가 계약과 일치한다.
- [ ] 요청된 뷰어 동기화에서 Prefab 및 의존 자산, preset 등록, manifest를 확인했다.
- [ ] 뷰어에서 실제 렌더링과 export JSON 로드 후 크기/방향을 확인했다.
- [ ] 기존 사용자 변경 및 무관한 Catalog 항목을 훼손하지 않았다.

최종 보고에는 생성/변경 파일, 확정 및 추정 치수, 실행 메뉴, 실제 검증 결과를 적는다. `코드 작성`, `Unity 자산 생성`, `뷰어 파일 복사/등록`, `뷰어 실행 검증`을 구분한다. 파일이 존재하는 것만으로 모바일 런타임까지 정상 동작한다고 보고하지 않는다.
