# Parametric Opening Authoring Rules

- Updated: 2026-07-16 16:45:17 +09:00
- Target projects:
  - Editor: `E:\Unity\LH Editor_Refactoring`
  - Viewer: `E:\Unity\LHM_260212`

이 문서는 문, 현관문, 창문, 베란다 창호 모델을 추가할 때 지켜야 하는 최신 규약이다.
핵심 목표는 opening의 `width`, `height`, `depth`, `bottomY`가 달라져도 프레임, 손잡이, 도어락, 힌지, 난간, 레일, 유리 두께가 찌그러지거나 비정상적으로 늘어나지 않게 하는 것이다.

## 1. 공통 원칙

Parametric opening 모델은 prefab 전체를 non-uniform scale로 늘리지 않는다.

대신 모델을 다음 파트로 분리한다.

- `Fixed_`: 크기는 고정하고 위치만 opening edge 기준으로 재배치한다.
- `Stretch_`: 지정된 축만 늘어난다. 두께나 깊이는 고정한다.
- `Repeat_`: 크기는 고정하고 개수 또는 간격만 재계산한다.
- `Optional_`: profile 조건에 따라 켜고 끈다.

Unity `OpeningTypeCatalog`의 parametric 모델은 기본적으로 다음 값을 사용한다.

```text
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
modelLocalPosition = (0, 0, 0)
modelLocalEulerAngles = (0, 0, 0)
modelScaleMultiplier = (1, 1, 1)
```

## 2. 단위 규약

현재 Editor 프로젝트의 opening 치수 단위는 다음을 따른다.

```text
1 Unity unit = 100mm
900mm  = 9.0
950mm  = 9.5
1100mm = 11.0
1800mm = 18.0
2100mm = 21.0
```

따라서 catalog, prefab authored size, runtime resize 코드, JSON export/import는 모두 같은 단위를 사용해야 한다.

## 3. 축 규약

Unity 최종 prefab 기준 축은 다음이 원칙이다.

```text
Unity local X = opening width
Unity local Y = opening height
Unity local Z = opening depth
```

신규 모델은 가능한 이 축 규약으로 맞춘다.

단, Blender에서 만든 기존/일부 모델은 다음 축으로 생성되어 있다.

```text
Blender local X = width
Blender local Y = depth
Blender local Z = height
```

이 모델은 `OpeningTypeCatalog.usesBlenderLocalAxes = true`로 등록한다.
해당 플래그가 true이면 Unity 런타임에서 opening size를 모델 local size로 변환해서 적용한다.

중요:

- 같은 모델에 FBX import 회전, prefab root 회전, catalog 회전을 중복 적용하지 않는다.
- root rotation은 가능한 identity를 유지한다.
- root scale과 child scale은 가능한 `(1, 1, 1)`로 둔다.
- 기존 모델을 억지로 보정하기 위해 `modelLocalEulerAngles`를 임시로 바꾸는 방식은 장기 규약이 아니다.

## 4. Door 규약

문은 창문과 별도 profile로 관리한다.
현관문도 door 규약에 포함된다.

### 4.1 Single Entrance Door

단일 현관문 profile이다.

```text
profileKey = SINGLE_ENTRANCE_DOOR_V1
권장 폭 = 800mm ~ 1100mm
권장 높이 = 2000mm ~ 2200mm
권장 깊이 = 50mm ~ 150mm
```

현재 E003은 이 profile에 해당한다.

E003 catalog 권장값:

```text
openingType = Door
typeKey = E003
displayName = 현관문
referenceSize = (9.5, 21, 1)
authoredSize = (9.5, 21, 1)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
parametricProfileKey = SINGLE_ENTRANCE_DOOR_V1
usesBlenderLocalAxes = true
minSize = (8, 20, 0.5)
maxSize = (11, 22, 1.5)
```

E003 모델링 규칙:

- 좌/우 프레임은 `Fixed_Frame_Left`, `Fixed_Frame_Right`로 둔다.
- 좌/우 프레임은 폭이 바뀌어도 두께를 유지하고 opening 좌우 edge에 붙는다.
- 상/하 프레임은 `Stretch_Frame_Top`, `Stretch_Frame_Bottom`으로 둔다.
- 도어 leaf는 `Stretch_DoorLeaf_Center`로 두되, E003 범위 안에서만 폭/높이 변화가 허용된다.
- 도어락, 손잡이, 힌지, 클로저는 모두 `Fixed_`로 둔다.
- 도어락과 손잡이는 opening 중심이 아니라 실제 문짝의 latch side 기준 inset으로 배치한다.
- 힌지는 실제 문짝의 hinge side 기준 inset으로 배치한다.
- 파트 배치는 `EntranceDoorOpeningLayout`(`Assets/Scripts/Core/Opening`)에서 정의한다. 모델 +Y가 실외 면이다. Blender 축 루트 회전(X −90°) 뒤에는 Unity −Z, 즉 자동 방향이 방 반대쪽으로 돌리는 앞면이 된다. 문짝 장식면, 도어락(넘버패드)과 그 아래 세로 손잡이, 문패는 +Y 쪽에 둔다. 실내 도어락(검정 몸체)과 세로 손잡이(E004와 같은 모양), 도어클로저, 문턱 띠는 −Y(실내) 쪽에 둔다.
- FBX의 레버(`Fixed_Handle_Lever`)와 허브(`Fixed_Handle_RoundHub`)는 돌아간 채 만들어져 있어 숨긴다. 힌지(`Fixed_Hinge_*`)도 숨긴다. 바깥 세로 손잡이(`Fixed_ExteriorHandle_Bar`), 실내 도어락(`Fixed_InnerLock_Body`), 실내 손잡이(`Fixed_InnerLock_Handle`)는 상자 파트다. Editor 메뉴 `LH/Generate/E003 Entrance Door Hardware`(`Assets/Editor/E003EntranceHardwarePrefabGenerator.cs`)가 이 파트를 E003 프리팹에 넣는다. 메쉬 크기는 `EntranceDoorOpeningPartSizes`가 정한 기준 크기를 따른다.
- 문틀은 밝은 그레이-화이트(0.85, 0.85, 0.83)로 칠한다. 다른 현관문 프로필은 어두운 문틀을 유지한다.
- 뷰어로 보낼 때는 `LH/Opening Models/Sync E003 To Viewer`를 쓴다. 이 메뉴는 프리팹·메쉬·재질만 복사한다. 뷰어의 `ParametricOpeningModel*.cs`는 코어 없이 손으로 맞춘 사본이므로, 같은 배치를 뷰어 사본에도 직접 반영한다.
- 최소 폭 800mm에서도 도어락·손잡이·문패가 문짝 안에 들어온다.

금지:

- E003을 1200mm 이상으로 계속 늘리는 것.
- 단일 문짝을 1800mm까지 stretch하는 것.
- 도어락/손잡이/힌지를 opening 폭 비율로 이동시키는 것.

### 4.2 Entrance Door With Side Panel

현관문 옆에 고정 또는 가변 side panel이 있는 profile이다.
넓은 현관문은 단일 문짝을 늘리지 않고 이 profile로 분리한다.

```text
profileKey = ENTRANCE_DOOR_SIDE_PANEL_V1
권장 폭 = 1200mm ~ 1900mm
권장 높이 = 2000mm ~ 2200mm
권장 깊이 = 50mm ~ 150mm
```

권장 catalog 값:

```text
openingType = Door
typeKey = E005
displayName = 현관문(측면패널)
referenceSize = (18, 21, 1)
authoredSize = (18, 21, 1)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
parametricProfileKey = ENTRANCE_DOOR_SIDE_PANEL_V1
usesBlenderLocalAxes = true
minSize = (12, 20, 0.5)
maxSize = (19, 22, 1.5)
```

모델링 규칙:

- 실제 문짝 폭은 900mm 내외로 유지한다.
- 추가 폭은 `Stretch_SidePanel_*` 또는 별도 fixed side panel이 흡수한다.
- 손잡이, 도어락, 힌지는 side panel이 아니라 실제 문짝 기준으로 붙는다.
- 가운데 divider, meeting stile, edge trim은 `Fixed_`로 두고 위치만 재배치한다.
- 상/하 프레임과 threshold만 전체 opening 폭에 맞춰 `Stretch_`한다.

### 4.3 Double Door

양개문은 별도 profile로 만든다.

```text
예정 profileKey = DOUBLE_ENTRANCE_DOOR_V1
권장 폭 = 1200mm ~ 2200mm
```

규칙:

- 좌/우 leaf를 각각 별도 파트로 둔다.
- 중앙 meeting stile은 고정 두께로 유지한다.
- 손잡이와 도어락은 active leaf 기준으로 배치한다.
- 단일 leaf를 과도하게 stretch하지 않는다.

### 4.4 White Interior Door Profiles

화이트 톤 실내 문 3종은 모두 `Door` 카테고리로 등록한다.
창호처럼 보이는 모델도 사용자가 문 카테고리에서 선택해야 한다면 `openingType = Door`를 유지한다.

S002(원 슬라이딩 도어)와 F002(화이트 폴딩 도어)는 `collisionPolicy = PassThrough`다. 캐릭터가 지나갈 수 있는 문임을 알 수 있게, F003·S005처럼 모든 파트를 반투명(alpha 0.35)으로 그리고 그림자를 끈다.
- 재질은 프리팹이 아니라 실행 중에 `ParametricOpeningMaterialRules.ResolveWhiteDoorMaterial`이 정한다.
- 그림자는 `CastsShadows`가 끈다.
- 뷰어는 같은 규칙 뒤에 통과 가능한 문 전체를 `Door_PassThroughVisual` 재질로 덮는다.

#### D101: White One Sliding Door

```text
openingType = Door
typeKey = D101
displayName = 화이트 원슬라이딩 도어
parametricProfileKey = WHITE_ONE_SLIDING_DOOR_V1
referenceSize = (9, 21, 0.8)
authoredSize = (9, 21, 0.8)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
usesBlenderLocalAxes = true
minSize = (7, 20, 0.5)
maxSize = (12, 24, 1.2)
```

Blender script:

```text
tools/Blender/create_d101_white_one_sliding_door.py
```

규칙:

- 반투명 주 패널은 `Stretch_DoorPanel_TranslucentGlass`로 둔다.
- 좌우/상하 프레임은 흰색 고정 두께를 유지한다.
- 긴 세로 손잡이는 `Fixed_Handle_`로 두고 scale하지 않는다.
- 레일/가이드 두께는 고정하고 X 방향만 늘린다.

#### D102: White Swing Door

```text
openingType = Door
typeKey = D102
displayName = 화이트 여닫이문
parametricProfileKey = WHITE_SWING_DOOR_V1
referenceSize = (9, 21, 0.8)
authoredSize = (9, 21, 0.8)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
usesBlenderLocalAxes = true
minSize = (7, 20, 0.5)
maxSize = (11, 23, 1.2)
```

Blender script:

```text
tools/Blender/create_d102_white_swing_door.py
```

규칙:

- 흰색 도어판은 `Stretch_DoorPanel_MainPanel`로 둔다.
- 손잡이/노브/힌지는 `Fixed_`로 둔다.
- 원기둥 힌지(`Fixed_Hinge_Cylinder_01..03`)는 레이아웃이 숨긴다(카탈로그 F002).
- 손잡이가 우측 latch side에 있어야 하면 이름에 `_Right_`를 포함해 right edge anchor를 탄다.

#### D103: White Glass Frame Door

```text
openingType = Door
typeKey = D103
displayName = 화이트 창호형 도어
parametricProfileKey = WHITE_GLASS_FRAME_DOOR_V1
referenceSize = (18, 21, 1)
authoredSize = (18, 21, 1)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
usesBlenderLocalAxes = true
minSize = (12, 18, 0.5)
maxSize = (24, 24, 1.5)
```

Blender script:

```text
tools/Blender/create_d103_white_glass_frame_door.py
```

규칙:

- 문 카테고리지만 창호형이므로 유리 패널과 mullion을 별도 part로 둔다.
- `Stretch_DoorPanel_LeftGlass`, `Stretch_DoorPanel_RightGlass`만 폭/높이 변화에 반응한다.
- 중앙 mullion은 `Fixed_VerticalTrim_CenterMullion`으로 두고 두께는 고정한다.

### 4.5 F003: 팬트리 양개문

아파트 팬트리·드레스룸에 쓰는 손잡이 없는 평판 양개 여닫이문이다. 닫힌 상태로 모델링한다.
Editor 생성기 `Assets/Editor/F003PantryDoubleSwingPrefabGenerator.cs`로 만든다.
메뉴는 `LH/Generate/F003 Pantry Double Swing Prefab`이다.

```text
openingType = Door
typeKey = F003
displayName = 팬트리 양개문
parametricProfileKey = PANTRY_DOUBLE_SWING_V1
referenceSize = (12, 23, 0.8)
authoredSize = (12, 23, 0.8)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
usesBlenderLocalAxes = false
minSize = (8, 20, 0.5)
maxSize = (18, 24, 1.2)
modelLayoutKind = DoorLike
collisionPolicy = PassThrough
useDefaultBottomOffset = true
defaultBottomOffset = 0
```

파트 이름:

```text
Fixed_PantryFrame_Left / Fixed_PantryFrame_Right
Stretch_PantryFrame_Top
Stretch_PantryLeaf_Left / Stretch_PantryLeaf_Right
Stretch_PantryAstragal
Fixed_PantryHinge_LeftUpper / LeftLower / RightUpper / RightLower
```

규칙:

- 치수 계산은 `PantryDoubleSwingGeometry`(`Assets/Scripts/Core/Opening/PantryDoubleSwingGeometry.cs`)에서 정의한다. 생성기와 런타임 레이아웃이 같은 값을 쓴다.
- 프로필 키에 `DOOR`를 넣지 않는다. `IsDoorProfile`은 키에 `DOOR`가 들어 있으면 현관문용 파트 치수(`EntranceDoorOpeningPartSizes`)와 문 재질 덮어쓰기(`ParametricOpeningMaterialRules`)를 자동으로 적용하는데, 이 모델은 메시 크기 기준으로 스케일을 계산하므로 그 규칙과 맞지 않는다.
- 문틀(폭 0.35)은 좌·우·상부만 있고 바닥 문틀은 없다. 문틀 깊이는 opening 깊이를 채운다.
- 두 문짝 폭은 항상 같다. 문짝 폭 = (폭 − 문틀×2 − 양끝 틈 0.03×2 − 가운데 틈 0.03) / 2이므로, 폭이 늘면 각 문짝이 늘어난 폭의 절반씩 커진다.
- 문짝 아래는 바닥에서 0.1(1cm) 띄우고, 위는 상부 문틀과 0.03 틈을 둔다. 문짝 두께는 0.35이고, 앞면(−Z)은 문틀 앞면에서 0.05 안쪽이다.
- 가운데 틈 뒤에는 연회색 몰딩(`Stretch_PantryAstragal`)을 둔다. 힌지는 문짝 바깥쪽 끝, 위·아래 끝에서 2.0 안쪽에 둔다.
- 새로 놓거나 종류를 F003으로 바꾸면 120×230×8cm, 바닥 0mm로 시작한다.
- 캐릭터가 통과할 수 있는 문(`PassThrough`)임을 보여 주도록 모든 재질을 반투명(URP/Lit Transparent, 일반 알파 블렌드, 알파 0.35)으로 만들고 그림자를 드리우지 않는다. F001은 나무색이라 알파 0.6으로도 비쳐 보이지만, 흰색 문짝은 밝은 바닥 위에서 0.6이면 불투명해 보이고, premultiplied 방식은 반사광이 남아 더 꽉 차 보인다.

### 4.6 S005: 3연동 슬라이딩 중문

거실·현관 사이에 쓰는 3짝 연동 슬라이딩 중문이다. 닫힌 상태로 모델링하고, 크기 옵션은 창호(S003)와 같다.
Editor 생성기 `Assets/Editor/S005TripleSlidingPartitionPrefabGenerator.cs`로 만든다.
메뉴는 `LH/Generate/S005 Triple Sliding Partition Prefab`이다.

```text
openingType = Door
typeKey = S005
displayName = 3연동 슬라이딩 중문
parametricProfileKey = TRIPLE_SLIDING_PARTITION_V1
referenceSize = (18, 21, 1)
authoredSize = (18, 21, 1)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
usesBlenderLocalAxes = false
minSize = (12, 18, 0.5)
maxSize = (24, 24, 1.5)
modelLayoutKind = DoorLike
collisionPolicy = PassThrough
useDefaultBottomOffset = true
defaultBottomOffset = 0
```

파트 이름(`n` = 1..3, 왼쪽부터):

```text
Fixed_TripleFrame_Left / Fixed_TripleFrame_Right
Stretch_TripleFrame_Top
Stretch_TripleTrack_Bottom
Fixed_TriplePanel{n}_StileLeft / Fixed_TriplePanel{n}_StileRight
Stretch_TriplePanel{n}_RailTop / Stretch_TriplePanel{n}_RailBottom
Stretch_TriplePanel{n}_Glass
Stretch_TriplePanel{n}_Bar_01 .. Bar_08
```

규칙:

- 치수 계산은 `TripleSlidingPartitionGeometry`(`Assets/Scripts/Core/Opening/TripleSlidingPartitionGeometry.cs`)에서 정의한다. 생성기와 런타임 레이아웃이 같은 값을 쓴다.
- 프로필 키에 `DOOR`와 `WINDOW`를 넣지 않는다. 두 단어는 각각 `IsDoorProfile`·`IsWindowProfile`을 통해 파트 이름 기준의 치수·재질·변형 규칙을 자동으로 붙이는데, 이 모델은 메시 크기 기준으로 스케일을 계산한다(4.5절과 같은 이유).
- 문틀(폭 0.4)은 좌·우·상부에 있고 깊이는 opening 깊이를 채운다. 바닥에는 높이 0.1의 레일(`Stretch_TripleTrack_Bottom`)이 있다.
- 세 문짝은 깊이 방향으로 레일 하나씩 차지한다. 레일 간격 = 깊이 / 3, 문짝 두께 = 레일 간격 × 0.7이고, 왼쪽 문짝이 앞(−Z) 레일이다.
- 닫힌 상태에서 세 문짝 폭은 같고 이웃끼리 0.5(5cm) 겹친다. 문짝 폭 = (폭 − 문틀×2 + 0.5×2) / 3.
- 문짝은 바닥 레일 위 0.05부터 상부 문틀 아래까지다. 문짝 테는 세로 0.35, 위 0.35, 아래 0.6이다.
- 가로살(높이 0.12)은 유리를 균등한 칸으로 나눈다. 칸 수 = floor(유리 높이 / 3 + 0.5)(최소 1)이고 가로살은 칸 수 − 1개다. 높이 18·21·24에서 각각 5·6·7개다. 생성기가 문짝마다 8개를 미리 만들어 두고, 런타임은 필요한 개수만 켠다.
- 새로 놓거나 종류를 S005로 바꾸면 180×210×10cm, 바닥 0mm로 시작한다.
- F003과 같이 모든 재질을 반투명(URP/Lit Transparent, 일반 알파 블렌드)으로 만들고 그림자를 드리우지 않는다. 문틀·테·살·레일은 알파 0.35, 유리는 0.2다.

### 4.7 E004: 현관문(아이보리)

아이보리 톤의 평판 현관문이다. 실외 쪽에 도어락 넘버패드, 실내 쪽에 손잡이형 도어락·도어클로저·힌지가 있다. 닫힌 상태로 모델링하고, 크기 옵션은 E003과 같다.
Editor 생성기 `Assets/Editor/E004IvoryEntrancePrefabGenerator.cs`로 만든다.
메뉴는 `LH/Generate/E004 Ivory Entrance Door Prefab`이다.

```text
openingType = Door
typeKey = E004
displayName = 현관문(아이보리)
parametricProfileKey = IVORY_ENTRANCE_KEYPAD_V1
referenceSize = (9.5, 21, 1)
authoredSize = (9.5, 21, 1)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
usesBlenderLocalAxes = false
minSize = (8, 20, 0.5)
maxSize = (11, 22, 1.5)
modelLayoutKind = DoorLike
collisionPolicy = BlockCharacter
useDefaultBottomOffset = true
defaultBottomOffset = 0
```

파트 이름:

```text
Fixed_IvoryFrame_Left / Fixed_IvoryFrame_Right
Stretch_IvoryFrame_Top
Stretch_IvoryThreshold
Stretch_IvoryLeaf
Fixed_IvoryKeypad_Body / Fixed_IvoryKeypad_Screen
Fixed_IvoryInnerLock_Body / Fixed_IvoryInnerLock_Handle
Fixed_IvoryHinge_01 .. 03
Fixed_IvoryCloser_Body / Fixed_IvoryCloser_Arm
```

규칙:

- 치수는 `IvoryEntranceGeometry`, 파트 배치는 `IvoryEntranceOpeningLayout`(둘 다 `Assets/Scripts/Core/Opening`)에서 정의한다. 생성기는 같은 레이아웃을 기준 크기로 실행해 파트를 만들므로, 기준 크기로 되돌리면 모양이 그대로다.
- 프로필 키에 `DOOR`와 `WINDOW`를 넣지 않는다. `DOOR`가 들어가면 `PartState`가 현관문 lockset 파트 치수를, `ParametricOpeningMaterialRules`가 회색 현관문 재질을 덮어써서 아이보리 재질과 메시 크기 기준 스케일이 깨진다.
- 앞면(−Z)이 실외다. 문 앞면은 opening +X로 가고, 자동 방향은 앞면을 방 반대쪽으로 돌리므로 넘버패드가 방 밖에 보인다. 손잡이형 도어락, 힌지 3개, 도어클로저는 실내 면(+Z)에 붙는다. 힌지 쪽은 −X, 도어락 쪽은 +X다.
- 문틀(폭 0.5)은 좌·우·상부에 있고 깊이는 opening 깊이를 채운다. 바닥에는 높이 0.15의 스테인리스 문턱이 있다. 문짝(두께 0.45)은 깊이 가운데에 있고 문틀·문턱과 0.03 틈을 둔다.
- 넘버패드와 실내 도어락 중심은 바닥에서 11.0(110cm), 문짝 도어락 쪽 끝에서 0.9 안쪽에 고정한다. 문 높이·폭이 바뀌어도 손 닿는 위치를 유지한다.
- 힌지는 문짝 아래·위 끝에서 2.0 안쪽과 문짝 높이 가운데에 둔다. 도어클로저 본체는 문짝 위 끝 아래, 힌지 쪽 끝에서 1.0 안쪽이고 팔은 상부 문틀 실내 면에 있다.
- 재질은 불투명 URP/Lit이다. 문짝 (0.93, 0.91, 0.85), 문틀·클로저 본체 (0.90, 0.88, 0.82)의 매트한 아이보리, 검정 도어락 본체, 짙은 회색 넘버패드 면, 새틴 은색 손잡이·힌지·클로저 팔, 스테인리스 문턱.
- 박스 메시는 면마다 정점 4개와 면 법선을 따로 둔다(5.2절 S004와 같은 이유).
- 새로 놓거나 종류를 E004로 바꾸면 95×210×10cm, 바닥 0mm로 시작한다.

## 5. Window 규약

창문은 door와 별도 profile로 관리한다.

기본 규칙:

- 외곽 프레임 두께는 고정한다.
- mullion, sash, rail 두께는 고정한다.
- 유리 두께는 고정한다.
- glass pane의 남는 면적만 X/Y 방향으로 stretch한다.
- 손잡이/잠금장치는 `Fixed_`로 둔다.

권장 이름:

```text
Fixed_OuterFrame_Left
Fixed_OuterFrame_Right
Stretch_OuterFrame_Top
Stretch_OuterFrame_Bottom
Fixed_Center_Mullion
Stretch_Glass_Pane_01
Stretch_Glass_Pane_02
Fixed_Window_Lock
```

### 5.1 A004: 아파트 환기창(상하 분할형)

시스템 루버창(갤러리창) 중 가운데 가로대로 위아래를 나눈 형태다.
Editor 생성기 `Assets/Editor/A004ApartmentVentWindowSplitPrefabGenerator.cs`로 만든다.
메뉴는 `LH/Generate/A004 Apartment Vent Window Split Prefab`이며, 실행하면 prefab, mesh asset, material을 만들고 카탈로그 항목도 갱신한다.

```text
openingType = Window
typeKey = A004
displayName = 아파트 환기창(상하 분할형)
parametricProfileKey = APARTMENT_VENT_WINDOW_SPLIT_V1
referenceSize = (9, 16, 0.35)
authoredSize = (9, 16, 0.35)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
usesBlenderLocalAxes = false
minSize = (8, 12, 0.25)
maxSize = (14, 24, 0.6)
modelLayoutKind = WindowLike
collisionPolicy = BlockCharacter
```

파트 이름:

```text
Fixed_SplitFrame_Left / Fixed_SplitFrame_Right
Stretch_SplitFrame_Top / Stretch_SplitFrame_Bottom
Stretch_SplitFrame_MidRail
Fixed_SplitGuide_Left / Fixed_SplitGuide_Right
Stretch_SplitBackMesh
Stretch_SplitUpperBlade_NN / Stretch_SplitLowerBlade_NN
Fixed_SplitHinge_Upper / Fixed_SplitHinge_Lower
```

규칙:

- 치수와 살 개수 계산은 `ApartmentVentWindowSplitGeometry`(`Assets/Scripts/Core/Opening/ApartmentVentWindowSplitGeometry.cs`) 하나에서 정의한다. 생성기와 런타임 레이아웃이 같은 값을 쓴다.
- 외곽 프레임(0.45)과 가운데 가로대(0.45)의 두께는 고정한다. 가운데 가로대는 항상 y = 0에 있다.
- 살 간격(pitch)은 0.7(7cm)로 고정한다. 높이가 늘어나면 간격은 그대로 두고 살 개수가 늘어난다.
- 구간(위·아래) 높이 = (안쪽 높이 − 가운데 가로대) / 2이다. 구간당 살 개수 = floor((구간 높이 − 여백 0.2 − 살의 세로 투영 길이) / pitch) + 1이며 최소 3개다. 살 묶음은 구간 가운데에 놓고, 남는 길이는 위아래에 반씩 나눈다.
- 구간당 살 개수 예: 높이 12 → 7개, 16 → 10개, 24 → 16개.
- 살 가로 길이는 좌우 가이드 사이 폭(폭 − 프레임×2 − 가이드×2)을 따라 늘어난다.
- 살이 prefab에 만든 개수보다 많이 필요하면 각 구간의 첫 살을 복제해 다음 번호를 붙인다. 남는 살은 비활성화한다.
- 힌지는 사진 기준으로 왼쪽 프레임 앞면, 위·아래 끝에서 2.0 안쪽에 둔다.

### 5.2 S004: 입면분할창

거실 등에 쓰는 큰 창으로, 가운데 가로대로 위아래 2단을 나누고 폭에 따라 가로 2칸 또는 3칸으로 나눈다.
Editor 생성기 `Assets/Editor/S004ElevationSplitWindowPrefabGenerator.cs`로 만든다.
메뉴는 `LH/Generate/S004 Elevation Split Window Prefab`이다.

```text
openingType = Window
typeKey = S004
displayName = 입면분할창
parametricProfileKey = ELEVATION_SPLIT_WINDOW_V1
referenceSize = (12, 21, 1)
authoredSize = (30, 23, 1)
useDefaultBottomOffset = true
defaultBottomOffset = 0.5
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
usesBlenderLocalAxes = false
minSize = (12, 18, 0.5)
maxSize = (40, 24, 1.5)
modelLayoutKind = WindowLike
collisionPolicy = BlockCharacter
```

파트 이름:

```text
Fixed_ElevFrame_Left / Fixed_ElevFrame_Right
Stretch_ElevFrame_Top / Stretch_ElevFrame_Bottom
Stretch_ElevTransom
Fixed_ElevMullion_01 / Fixed_ElevMullion_02
Stretch_ElevGlass_Upper_01~03 / Stretch_ElevGlass_Lower_01~03
```

규칙:

- 치수와 칸 계산은 `ElevationSplitWindowGeometry`(`Assets/Scripts/Core/Opening/ElevationSplitWindowGeometry.cs`)에서 정의한다. 생성기와 런타임 레이아웃이 같은 값을 쓴다.
- 외곽 프레임 0.6, 세로 살대 0.5, 가로대 0.5의 두께는 고정한다. 프레임 깊이는 min(창 깊이, 0.9)이고, 유리(두께 0.06)는 깊이 가운데에 둔다.
- 폭 24(240cm) 미만이면 가로 2칸으로 나누고, 두 칸의 유리 폭은 같다. 이때 `Fixed_ElevMullion_02`와 `*_03` 유리는 비활성화한다.
- 폭 24 이상이면 가로 3칸이다. 양옆 유리 폭은 6.5(65cm)로 고정하고, 가운데 유리가 남는 폭을 모두 흡수한다.
- 가로대 중심은 창 아래 끝에서 11.0(110cm) 위에 고정한다. 창 높이가 바뀌면 위 칸 유리만 늘어난다. 위·아래 칸이 최소 높이(1.0)보다 작아지면 그 범위 안으로 제한한다.
- prefab은 기준 크기(3칸)로 만들어져 있어 모든 파트가 미리 들어 있다. 런타임에서 파트를 복제하지 않는다.
- 새로 놓거나 종류를 S004로 바꾸면 `referenceSize`(폭 120cm, 높이 210cm, 깊이 10cm)와 바닥에서 50mm 높이로 시작한다. 크기 조정 기준은 `authoredSize`이므로 `referenceSize`를 바꿔도 레이아웃 계산은 달라지지 않는다.
- 창틀 재질(`S004_WhiteFrame`)은 회색이 살짝 감도는 흰색(0.84, 0.84, 0.82)과 smoothness 0.38을 쓴다. 파랑을 조금 낮춰 둔다. 완전한 중성 흰색으로 두면 뷰어에서 하늘의 푸른 ambient 빛을 받아 창틀이 푸르게 번들거려 보인다.
- 박스 메시는 면마다 정점 4개(총 24개)와 면 법선을 따로 둔다. 정점 8개를 공유하고 `RecalculateNormals()`를 쓰면 모서리 법선이 평균되어 가는 창틀·가로대가 둥근 막대처럼 그라데이션으로 보인다.

카탈로그 항목의 `useDefaultBottomOffset`/`defaultBottomOffset`(모델 단위, 벽 바닥 기준)은 이 종류만의 기본 바닥 높이다. 꺼져 있으면 `WallOpeningPlacementManager`의 문·창 공통 기본값을 쓴다.

## 6. Balcony Railing Window 규약

B001은 window 타입에 속하며, 베란다 난간이 포함된 창호 profile이다.

```text
profileKey = BALCONY_RAILING_WINDOW_V1
authoredSize = (18, 21, 1.4)
권장 폭 = 1200mm ~ 2400mm
권장 높이 = 1800mm ~ 2400mm
```

B001 catalog 권장값:

```text
openingType = Window
typeKey = B001
displayName = 베란다(난간형)
referenceSize = (18, 21, 1.4)
authoredSize = (18, 21, 1.4)
fitWidth = false
fitHeight = false
fitDepth = false
useParametricModel = true
parametricProfileKey = BALCONY_RAILING_WINDOW_V1
usesBlenderLocalAxes = false
minSize = (12, 18, 0.5)
maxSize = (24, 24, 2)
```

B001 모델링 규칙:

- 창호 frame은 opening 상/하/좌/우에 여백 없이 맞아야 한다.
- 유리 패널은 opening 폭/높이에 따라 stretch한다.
- 난간 높이는 opening height 변화에 따라 변하면 안 된다.
- 난간은 opening 하단 기준으로 anchor된다.
- 난간 top/mid/bottom rail은 X 방향만 stretch한다.
- 난간 vertical bar는 scale하지 않는다.
- vertical bar 간격(pitch)은 난간 길이와 관계없이 항상 일정하다. pitch는 `ParametricOpeningModel.railingBarPitch`(모델 로컬 단위)로 지정하고, 0이면 authored bar 간격의 평균을 쓴다. B001_1은 1.2 단위(12cm)다.
- 좌우 `Railing_Left_Post`/`Railing_Right_Post` 사이 길이를 S라 할 때 bar 개수는 `ceil(S / pitch) - 1`이고, 남는 길이는 양 끝에 반씩 나눈다. 따라서 기둥과 가장 가까운 bar 사이 간격은 항상 `pitch/2` 초과 `pitch` 이하다. post가 없으면 opening 폭 전체를 S로 쓴다.
- 필요한 bar가 prefab에 authored된 개수(비활성 예비 bar 포함)보다 많으면 첫 bar를 복제해 `Generated_Railing_Vertical_Bar_NN`으로 만든다. 남는 bar는 비활성화한다.
- 난간 살 안목 간격 기준(예: 10cm 이하)을 맞추려면 `pitch - bar 두께`가 기준 이하가 되도록 pitch를 정한다.
- Viewer와 Editor에서 실내/실외 방향이 다르게 보이면 prefab 자체를 뒤집지 말고 placement/import 쪽 방향 기준을 먼저 점검한다.

권장 이름:

```text
Fixed_BalconyFrame_Left
Fixed_BalconyFrame_Right
Stretch_BalconyFrame_Top
Stretch_BalconyFrame_BottomRail
Fixed_Center_Mullion
Stretch_Glass_Left_SlidingPanel
Stretch_Glass_Right_SlidingPanel
Fixed_Railing_Left_Post
Fixed_Railing_Right_Post
Stretch_Railing_Top_Rail
Stretch_Railing_Mid_Rail
Stretch_Railing_Bottom_Rail
Fixed_Railing_Vertical_Bar_01
Fixed_Railing_Vertical_Bar_02
```

## 7. Blender Python 작성 규약

Blender Python으로 생성할 때는 다음을 지킨다.

- cube primitive 또는 단순 mesh helper로 각 part를 별도 object로 만든다.
- `dimensions` 설정 후 scale apply를 수행한다.
- 최종 child object scale은 가능한 `(1, 1, 1)`이 되게 한다.
- root empty에는 custom property를 기록한다.
- material은 의미 단위로만 나눈다. 과도한 texture/material slot을 만들지 않는다.

권장 root custom properties:

```python
root["lh_opening_type"] = "Door"  # or "Window"
root["lh_target_width"] = target_width
root["lh_target_height"] = target_height
root["lh_target_depth"] = target_depth
root["lh_modeling_rule"] = "fixed_parts_plus_stretch_parts"
root["lh_parametric_profile_key"] = "SINGLE_ENTRANCE_DOOR_V1"
```

권장 helper:

```python
def create_box(name, location, size, material=None, parent=None, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if material:
        obj.data.materials.append(material)
    if parent:
        obj.parent = parent
    return obj
```

## 8. Material 규약

Editor와 Viewer 양쪽에서 깨지지 않게 단순 material을 우선한다.

권장 material:

```text
EntranceDoor_DarkTrim
EntranceDoor_DarkMainPanel
EntranceDoor_LightSidePanel
EntranceDoor_BrushedMetal
Balcony_Frame
Balcony_Glass
Balcony_Rail
Window_Frame
Window_Glass
```

규칙:

- Viewer에 없는 shader를 직접 참조하지 않는다.
- 가능하면 URP/Lit 또는 프로젝트 내 단순 custom shader만 사용한다.
- 투명 유리는 Viewer에도 같은 shader와 material이 복사되어야 한다.
- texture를 쓸 경우 prefab dependency에 포함시켜 Editor와 Viewer를 같이 동기화한다.

## 9. JSON Export/Import 규약

Editor에서 내보내는 JSON은 기존 viewer v1 필드와 함께 parametric 필드를 포함할 수 있다.

opening별 권장 필드:

```json
{
  "isExist": true,
  "code": "B001",
  "parametricProfileKey": "BALCONY_RAILING_WINDOW_V1",
  "authoredSize": { "x": 18, "y": 21, "z": 1.4 },
  "width": 18,
  "height": 21,
  "depth": 1.4,
  "bottomY": 0.5
}
```

Viewer는 `code`만으로도 prefab을 찾을 수 있어야 하고, `parametricProfileKey`가 있으면 전체 prefab scale 대신 내부 part resize 경로를 사용해야 한다.

## 10. Editor-Viewer 동기화 규약

Editor에서 모델을 추가하거나 수정할 때 Viewer에서도 바로 사용하려면 별도 동기화 도구가 필요하다.
수동 복사는 다음 문제를 반복해서 만든다.

- prefab은 복사됐지만 material/shader/texture가 누락된다.
- catalog 값은 바뀌었지만 Viewer mapping은 갱신되지 않는다.
- Editor와 Viewer의 `ParametricOpeningModel` 코드가 달라진다.
- JSON에는 새 profile이 들어가지만 Viewer가 해석하지 못한다.
- 실내/실외 방향 보정을 Editor와 Viewer에 다르게 적용한다.

권장 도구:

```text
Unity Editor menu:
LH > Opening Models > Sync Selected Opening Model To Viewer
LH > Opening Models > Sync All Parametric Opening Models To Viewer
```

도구가 해야 할 일:

1. `OpeningTypeCatalog.asset`에서 선택한 `typeKey`를 읽는다.
2. `modelPrefab`과 `AssetDatabase.GetDependencies(prefabPath, true)` 결과를 수집한다.
3. FBX, prefab, mesh asset, material, shader, texture, thumbnail을 Viewer 프로젝트로 복사한다.
4. Viewer의 prefab lookup database 또는 preset에 같은 `code`를 등록한다.
5. Viewer의 catalog/manifest에 다음 metadata를 기록한다.

```text
typeKey
openingType
parametricProfileKey
authoredSize
referenceSize
minSize
maxSize
usesBlenderLocalAxes
fitWidth/fitHeight/fitDepth
```

6. Viewer에 필요한 runtime script 버전을 검사한다.
7. 동기화 후 Viewer에서 누락 dependency가 있는지 검증한다.

현재 도구(`Assets/Scripts/Editor/OpeningModelViewerSyncWindow.cs`, 메뉴 `LH > Opening Models`)는 다음처럼 동작한다.

- 런타임 스크립트(`Sync Runtime Script`, 기본 꺼짐): `ParametricOpeningModel*.cs`와 보조 스크립트(`ParametricOpeningProfileKeys.cs`, `RailingBarLayout.cs`)를 뷰어 `Assets/Scripts/Room/Opening/`에 복사한다. 편집기의 `ParametricOpeningModel`은 부품 계산을 코어 `ParametricOpeningSolver`(와 `Core/Opening`의 프로필 배치)에 맡기므로, 이 파일들만 복사하면 뷰어 빌드가 깨진다. 뷰어는 손으로 맞춘 자체 사본을 유지한다.
- 스크립트 `.meta`: 뷰어에 이미 있는 `.meta`는 덮어쓰지 않는다. 뷰어 prefab이 메인 스크립트를 뷰어 GUID로 참조하고, 일부 보조 스크립트는 뷰어에서 다른 GUID로 만들어졌기 때문이다. 뷰어에 없는 스크립트만 Editor `.meta`를 함께 복사한다.
- prefab 루트: 목록(`Door.asset`/`Window.asset`)과 manifest에는 부모가 없는 Transform의 GameObject fileID를 기록한다(`PrefabYamlRootLocator`). YAML의 첫 GameObject는 자식일 수 있다.
- 재질: 뷰어는 Built-in 파이프라인이므로 복사한 URP/Lit `.mat`은 `ViewerMaterialShaderConverter`로 Standard 셰이더로 바꾼다.

단기적으로는 EditorWindow 기반 복사 도구가 가장 빠르다.
장기적으로는 `LH.OpeningModels` 같은 shared Unity package를 만들어 Editor와 Viewer가 같은 asset/script/catalog package를 참조하는 방식이 더 안정적이다.

## 11. B001 Unity Axis Prefab Generator의 역할

`Assets/Editor/B001UnityAxisPrefabGenerator.cs`는 B001을 FBX가 아니라 Unity Editor 코드로 직접 생성하는 임시/보조 생성기다.

역할:

- Unity 축 기준 prefab을 생성한다.
- root rotation/scale을 identity로 유지한다.
- `B001_1.prefab`과 `B001_1_Meshes.asset`을 생성한다.
- B001용 단순 material을 보장한다.
- `ParametricOpeningModel`을 붙이고 authored size를 기록한다.

즉 “B001 Unity Exis Prefab”은 runtime에서 특별히 동작하는 기능이 아니라,
B001 prefab을 Unity 축 기준으로 다시 만들기 위한 Editor 생성 도구로 보는 것이 맞다.

주의:

- 이 생성기는 B001 전용이다.
- 모든 문/창문을 이 방식으로 만들 수는 없다.
- 장기적으로는 Blender Python 생성물 또는 공통 authoring tool이 source of truth가 되어야 한다.
- Viewer까지 자동 반영하려면 이 생성기만으로 부족하고 sync 도구가 별도로 필요하다.

## 12. 신규 모델 추가 체크리스트

새 문/창문 모델을 추가할 때는 아래 순서로 진행한다.

1. Door인지 Window인지 먼저 결정한다.
2. profile 범위를 정한다. 하나의 profile이 너무 넓은 폭 범위를 담당하지 않게 한다.
3. authored size, min size, max size를 정한다.
4. Blender Python에서 `Fixed_`, `Stretch_`, `Repeat_`, `Optional_` 파트를 분리한다.
5. root custom property에 profile key와 target size를 기록한다.
6. Unity에 import한 뒤 root rotation/scale이 규약에 맞는지 확인한다.
7. prefab에 `ParametricOpeningModel`을 붙인다.
8. `OpeningTypeCatalog`에 fit false, parametric true로 등록한다.
9. min/max 범위에서 resize 테스트를 한다.
10. JSON export/import 테스트를 한다.
11. Viewer 프로젝트에 sync 도구로 prefab과 dependency를 반영한다.
12. Viewer에서 같은 JSON을 열어 방향, 재질, 여백, frame fill, 내부 part resize를 확인한다.
