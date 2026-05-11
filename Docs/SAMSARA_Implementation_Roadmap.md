# SAMSARA Implementation Roadmap

이 문서는 현재 Unity 프로젝트 구조를 유지한 채 `SAMSARA`의 코어 시스템을 확장하기 위한 구현 로드맵이다.

목표:
- 기존 카탈로그와 런타임 패턴을 유지한다.
- 신규 시스템은 하드코딩이 아니라 `ScriptableObject + JSON + Catalog + Runtime` 구조로 추가한다.
- Region 1 버티컬 슬라이스를 먼저 완성하고, Region 2~4 / 2회차 / Mara / 엔드컨텐츠로 확장 가능한 토대를 만든다.

## 현재 프로젝트의 앵커 포인트

이미 구조가 잡혀 있는 핵심 축:

- 아이템 카탈로그: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Items/ItemCatalog.cs`
- 몬스터 카탈로그: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Enemy/MonsterCatalog.cs`
- 플레이어 정의: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Player/PlayerDefinition.cs`
- 플레이어 정의 적용: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Player/PlayerDefinitionRuntime.cs`
- 장비 스탯 적용: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Player/PlayerEquipmentStatRuntime.cs`
- 전투 로드아웃 복제: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Player/PlayerCombatLoadoutRuntime.cs`
- 스테이지 정의: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/World/StageDefinition.cs`
- 스테이지 전환: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/World/StageManager.cs`
- 몬스터 런타임 스폰: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Managers/EnemySpawner.cs`
- 인벤토리 저장: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Items/PlayerInventory.cs`
- 캐릭터 슬롯 저장: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Managers/CharacterSlotBootstrap.cs`
- 서버 저장 동기화: `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Networking/ServerGameplaySync.cs`

핵심 판단:
- 신규 시스템은 위 클래스를 대체하지 않는다.
- 신규 시스템은 위 클래스들에 "데이터와 계산 레이어"를 덧붙이는 방식으로 붙인다.

## 1. GDD 정합성 정리

### 1-1. 문서 우선순위

| 주제 | 기준 문서 | 보조 문서 | 구현 원칙 |
| --- | --- | --- | --- |
| 세계관, 회차, 엔드컨텐츠 | `Sheet32` | `스토리3`, `엔드컨텐츠` | `Sheet32`를 마스터 기준으로 사용 |
| 1회차 스토리 흐름 | `스토리3` | `스토리2` | `스토리3`를 실제 게임 스토리 기준으로 사용 |
| 직업/빌드 | `문신시스템`, `직업군` | `스텟` | 직업은 고정 클래스가 아니라 시작 아키타입으로 축소 |
| 업보/염주/오라 | `오라`, `염주` | `Sheet32` | `염주 = 장착 아이템`, `오라 = 발동 상태`로 통합 |
| 참/결속 | `참` | `Sheet32` | 룬워드형 소켓 시스템으로 확정 |
| 접사/반비례 잠재력 | `접두사.접미사 시스템`, `접사 확률`, `벨런스 원칙` | `Sheet32` | 숫자 범위보다 가중치 테이블을 기준 구현 |
| 스테이지/배치 | `스테이지`, `스테이지별 몬스터 배치`, `스테이지별 등장 몬스터`, `퀘슽` | `스토리3` | 스테이지 단위 플레이와 스토리 액트 단위를 분리 |

### 1-2. 확정해야 할 해석

1. `직업군`은 시작 빌드 프리셋이다.
현재 프로젝트의 `PlayerDefinition`을 완전히 직업 고정형으로 가져가지 말고, 초기 액션/스탯/추천 장비를 담는 시작 프리셋으로만 사용한다.

2. 실제 빌드의 중심은 문신/염주/부적/참/장비다.
플레이 도중의 성장은 `PlayerDefinition`이 아니라 런타임 로드아웃 시스템이 담당한다.

3. Region 1 보스는 전투 보스와 서사 보스를 분리한다.
- 전투 보스: `크라수`
- 액트 클라이맥스 연출 보스: `황금 불상`
- 중간보스: `신 (Sin)`

4. 접사 확률은 엑셀의 수치 그대로가 아니라 Weight 기반 룰로 이식한다.
`접사 확률` 시트의 `#ERROR!` 구간은 버리고, 가중치 테이블만 신뢰한다.

5. 몬스터 참조는 번호가 아니라 `monsterId` 기준으로 통일한다.
`No`는 표시용이다. 실제 참조 키로 쓰지 않는다.

## 2. 시스템 아키텍처 제안

### 2-1. 아키텍처 레이어

1. Authoring Layer
- Google Sheets
- JSON export
- Unity Editor Importer

2. Catalog Layer
- `ScriptableObject` 카탈로그와 정의 자산
- 사람이 검수하고 참조를 안정화하는 계층

3. Runtime Layer
- 플레이 도중 조합, 계산, 발동, 저장을 담당
- 모든 스탯과 규칙은 여기서 조립

4. Persistence Layer
- 인벤토리/장비/회차/사리/퀘스트/플래그 저장
- 로컬 저장과 서버 저장 모두 지원

### 2-2. 런타임 설계 원칙

핵심 원칙은 "모든 보너스를 하나의 합산 파이프라인으로 모은다"이다.

현재는 장비 보너스가 `PlayerEquipmentStatRuntime`에서 합산된다. 앞으로는 다음 보너스 소스를 같은 축으로 붙인다.

- 기본 스탯
- 레벨
- 장비
- 접사
- 문신
- 염주 장착 효과
- 오라 발동 효과
- 참 기본 스탯
- 참 결속 효과
- 사리 영구 보너스
- 퀘스트/스토리/회차 특수 버프

### 2-3. 권장 계산 순서

1. `BaseStatData` 초기값
2. 레벨 성장 보정
3. 사리 메타 보너스
4. 장비 기본 스탯
5. 접사 보정
6. 문신 패시브/액티브 스탯
7. 참 기본 스탯
8. 참 결속 보너스
9. 염주 장착 보정
10. 오라 발동 보정
11. 임시 전투 버프/디버프
12. 최종 정규화

권장 구현:
- `RuntimeModifierSet`
- `RuntimeModifierCollection`
- `IRuntimeModifierSource`
- `PlayerStatAggregationRuntime`

`PlayerEquipmentStatRuntime`는 장비 전용 계산기에서, 최종적으로는 `PlayerStatAggregationRuntime`에 데이터를 공급하는 소스로 내려가는 편이 좋다.

### 2-4. 신규 시스템별 런타임 책임

#### 문신 시스템
- 슬롯: 등 / 가슴 / 오른팔 / 왼팔 / 다리
- 책임:
  - 장착된 문신 도안 관리
  - 문신 레벨 관리
  - 액션/스킬 확장
  - 전투 로드아웃 반영

권장 런타임:
- `TattooLoadoutRuntime`
- `TattooProgressionRuntime`
- `TattooVisualRuntime`

#### 염주 + 업보 게이지 + 오라
- 책임:
  - 장착 염주 정의 유지
  - 선업/악업/중립 게이지 축적
  - MAX 도달 시 오라 상태 진입
  - 시간 종료/해제/재충전

권장 런타임:
- `KarmaGaugeRuntime`
- `KarmaBeadRuntime`
- `AuraRuntime`

#### 부적
- 책임:
  - 특정 태그의 스킬에 대한 메커니즘 개조
  - 투사체/범위/트리거/쿨다운 규칙 변형

권장 런타임:
- `SkillModifierRuntime`
- `SkillModifierResolver`

#### 참 + 사이 신 결속
- 책임:
  - 참 슬롯 장착
  - 기본 스탯 제공
  - 레시피 검사
  - 결속 효과 발동

권장 런타임:
- `TakrutLoadoutRuntime`
- `TakrutRecipeResolver`

#### 접사 + 반비례 잠재력
- 책임:
  - 아이템 드랍 시 접사 롤링
  - 베이스 티어와 옵션 티어의 역상관 유지
  - 이름, 수치, 표시, 저장

권장 런타임:
- `AffixRollService`
- `GeneratedItemRuntimeData`
- `ItemInstanceFactory`

#### 퀘스트/회차/내러티브
- 책임:
  - 퀘스트 상태 전이
  - 1회차/2회차 플래그 관리
  - NPC 대사 분기
  - 스테이지 진입 이벤트와 연결

권장 런타임:
- `QuestRuntime`
- `NarrativeStateRuntime`
- `CycleProgressionRuntime`

## 3. Unity 폴더 / 데이터 구조 제안

### 3-1. 기존 유지

- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Items`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Monsters`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Players`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Stages`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/NPCs`

### 3-2. 신규 데이터 폴더

- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Systems/Tattoos`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Systems/Karma`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Systems/Takrut`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Systems/Affixes`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Systems/Sarira`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Quests`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Narrative`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Data/Meta`

### 3-3. 신규 스크립트 폴더

- `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Shared`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Tattoos`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Karma`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Takrut`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Affixes`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Quests`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Meta`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Editor/Importers`

### 3-4. JSON 미러

런타임에서 직접 읽어야 하거나 외부 시트와 동기화되는 데이터는 아래를 사용한다.

- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Systems/tattoos.json`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Systems/karma_beads.json`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Systems/takrut.json`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Systems/takrut_recipes.json`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Systems/affixes.json`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Systems/affix_weights.json`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Quests/quest_r1.json`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Narrative/cycle_1.json`
- `/Users/heeyoungpark/Project/SAMSARA/Assets/Resources/Data/Narrative/cycle_2.json`

### 3-5. 네이밍 규칙

- 스테이지: `stage_r1_s1`
- 몬스터: `monster_r1_s1_brown_monkey`
- 퀘스트: `quest_r1_main_01`
- 문신: `tattoo_back_asura_manifestation`
- 염주: `bead_bap_legend_381`
- 참: `takrut_tiger`
- 참 레시피: `takrut_recipe_three_tigers`
- 접사: `affix_prefix_cruel`
- 사리 룰: `sarira_weapon_red`

## 4. 구현할 클래스와 파일 경로

### 4-1. 1차로 추가할 신규 스크립트

#### Shared
- `Assets/Scripts/Systems/Shared/RuntimeModifierModels.cs`
- `Assets/Scripts/Systems/Shared/IRuntimeModifierSource.cs`
- `Assets/Scripts/Systems/Shared/PlayerStatAggregationRuntime.cs`

#### Tattoos
- `Assets/Scripts/Systems/Tattoos/TattooDefinition.cs`
- `Assets/Scripts/Systems/Tattoos/TattooCatalog.cs`
- `Assets/Scripts/Systems/Tattoos/TattooLoadoutRuntime.cs`
- `Assets/Scripts/Systems/Tattoos/TattooProgressionRuntime.cs`

#### Karma
- `Assets/Scripts/Systems/Karma/KarmaBeadDefinition.cs`
- `Assets/Scripts/Systems/Karma/KarmaBeadCatalog.cs`
- `Assets/Scripts/Systems/Karma/KarmaGaugeRuntime.cs`
- `Assets/Scripts/Systems/Karma/AuraRuntime.cs`

#### Takrut
- `Assets/Scripts/Systems/Takrut/TakrutDefinition.cs`
- `Assets/Scripts/Systems/Takrut/TakrutCatalog.cs`
- `Assets/Scripts/Systems/Takrut/TakrutRecipeDefinition.cs`
- `Assets/Scripts/Systems/Takrut/TakrutRecipeCatalog.cs`
- `Assets/Scripts/Systems/Takrut/TakrutLoadoutRuntime.cs`
- `Assets/Scripts/Systems/Takrut/TakrutRecipeResolver.cs`

#### Affixes
- `Assets/Scripts/Systems/Affixes/AffixDefinition.cs`
- `Assets/Scripts/Systems/Affixes/AffixCatalog.cs`
- `Assets/Scripts/Systems/Affixes/AffixWeightTable.cs`
- `Assets/Scripts/Systems/Affixes/AffixRollService.cs`
- `Assets/Scripts/Systems/Affixes/GeneratedItemRuntimeData.cs`

#### Quests / Narrative / Meta
- `Assets/Scripts/Systems/Quests/QuestDefinition.cs`
- `Assets/Scripts/Systems/Quests/QuestCatalog.cs`
- `Assets/Scripts/Systems/Quests/QuestRuntime.cs`
- `Assets/Scripts/Systems/Meta/SariraDefinition.cs`
- `Assets/Scripts/Systems/Meta/SariraCatalog.cs`
- `Assets/Scripts/Systems/Meta/CycleProgressionRuntime.cs`
- `Assets/Scripts/Systems/Meta/NarrativeFlagRuntime.cs`

### 4-2. 반드시 수정될 기존 스크립트

- `Assets/Scripts/Player/PlayerDefinition.cs`
  - 시작 아키타입과 문신 프리셋 연결 필드 추가
- `Assets/Scripts/Player/PlayerDefinitionRuntime.cs`
  - 신규 런타임들 초기화 훅 추가
- `Assets/Scripts/Player/PlayerCombatLoadoutRuntime.cs`
  - 문신/부적 기반 스킬 개조 반영
- `Assets/Scripts/Player/PlayerEquipmentStatRuntime.cs`
  - 장비 계산을 공통 합산 파이프라인에 연결
- `Assets/Scripts/Items/ItemCatalog.cs`
  - 참조형 시스템 필드 추가
- `Assets/Scripts/World/StageDefinition.cs`
  - 퀘스트 트리거와 회차 조건 필드 추가
- `Assets/Scripts/World/StageManager.cs`
  - 회차 플래그와 스테이지 로드 훅 연결
- `Assets/Scripts/Managers/CharacterSlotBootstrap.cs`
  - 메타 저장 구조 확장
- `Assets/Scripts/Networking/ServerGameplaySync.cs`
  - 메타 저장 동기화 포인트 추가

## 5. MVP / Alpha / Beta / Final 마일스톤

### MVP
- Region 1 스테이지 2~3개
- 플레이어 시작 아키타입 1종
- 몬스터 8~10종
- 장비 드랍/장착/스탯 반영
- 문신 슬롯 1~2개
- 염주 1개 + 게이지 + 단일 오라
- 참 4종 + 레시피 2종
- 스테이지 클리어 루프

### Alpha
- Region 1 전체 7스테이지
- 메인 퀘스트 1라인
- 서브 퀘스트 일부
- 문신 5슬롯 구조
- 염주 10종 이상
- 참 8종, 결속 레시피 풀셋
- 부적 v1
- 접사/드랍 v1

### Beta
- Region 2~4 스테이지 확장
- 1회차 완주
- 사리 생성
- 시즌 리셋
- 회차 플래그
- NPC 대사 변화
- 2회차 준비용 시스템 오류 연출 포인트

### Final
- 2회차
- Mara
- 진엔딩
- 무간지옥
- 비동기 PvP용 고스트 저장 구조
- 만다라 메타 진척도

## 6. 우선 구현해야 할 핵심 기능 순서

1. ID 규칙과 데이터 검증기
2. 공통 스탯 합산 파이프라인
3. Region 1 스테이지/몬스터 정합화
4. 문신 시스템
5. 염주 + 게이지 + 오라
6. 참 + 결속
7. 부적
8. 접사 + 반비례 잠재력
9. 퀘스트 + 내러티브 플래그
10. 사리 + 회차 + 시즌 리셋

## 7. 리스크와 미정 의사결정 항목

### 높은 우선순위

1. 직업 고정형 vs 자유 빌드형
- 권장: 자유 빌드형
- 이유: 문신시스템과 참/부적/염주 설계에 더 잘 맞음

2. 염주를 변신 시스템으로 갈지 오라 시스템으로 갈지
- 권장: 오라 시스템
- 이유: 현재 전투와 카메라 연출에 붙이기 쉽고 유지보수가 단순함

3. 접사 생성 아이템을 어떻게 저장할지
- 권장: `ItemCatalogEntry` 원본과 별개로 `GeneratedItemRuntimeData`를 둔다
- 이유: 원본 카탈로그 오염 방지

4. 1회차 / 2회차 저장 범위를 어디까지 분리할지
- 권장: `RunSave`와 `MetaSave`를 분리

### 중간 우선순위

5. 스토리 컷신을 UI 오버레이로 할지 인게임 이벤트로 할지
- 권장: Region 1은 UI 오버레이 우선

6. 부적을 스킬 단위 슬롯으로 할지 캐릭터 공용 슬롯으로 할지
- 권장: 스킬 단위 슬롯

7. 서버 저장과 로컬 저장의 권위를 누구에게 둘지
- 권장: 장기적으로 서버 우선, 현재는 로컬 우선 + 서버 동기화 보조

## 8. 바로 코딩 가능한 백로그

### Phase A: 토대

- `ARCH-001` `RuntimeModifierModels` 작성
- `ARCH-002` `PlayerStatAggregationRuntime` 작성
- `ARCH-003` `PlayerEquipmentStatRuntime`를 합산 파이프라인에 연결
- `ARCH-004` 공통 디버그 출력 추가

### Phase B: 데이터

- `DATA-001` `TattooCatalog` / `KarmaBeadCatalog` / `TakrutCatalog` / `AffixCatalog` 생성
- `DATA-002` `TakrutRecipeCatalog` / `SariraCatalog` / `QuestCatalog` 생성
- `DATA-003` 신규 카탈로그 자산 생성 메뉴 추가
- `DATA-004` ID 중복/누락 참조 Validator 작성

### Phase C: Region 1 버티컬 슬라이스

- `R1-001` Region 1 StageDefinition 정합화
- `R1-002` Region 1 monsterId 정리
- `R1-003` Stage roster와 EnemySpawner 연결 검증
- `R1-004` Region 1 메인 퀘스트 1라인 구현
- `R1-005` 낙화의 사원 허브 NPC 연결

### Phase D: 문신

- `TATTOO-001` 문신 정의 자산 설계
- `TATTOO-002` 문신 로드아웃 런타임 구현
- `TATTOO-003` 문신이 `PlayerCombatLoadoutRuntime`에 스킬을 주입하도록 연결
- `TATTOO-004` 문신 레벨업과 시각 등급 표현 추가

### Phase E: 업보

- `KARMA-001` 염주 정의 자산 설계
- `KARMA-002` 업보 게이지 축적 이벤트 구현
- `KARMA-003` 오라 발동/해제 런타임 구현
- `KARMA-004` HUD 연동

### Phase F: 참과 결속

- `TAKRUT-001` 참 정의 자산 설계
- `TAKRUT-002` 레시피 검사기 구현
- `TAKRUT-003` 결속 효과를 합산 파이프라인에 연결
- `TAKRUT-004` 합성/재활용/해제 기초 로직 추가

### Phase G: 드랍

- `AFFIX-001` 접사 정의와 가중치 테이블 구현
- `AFFIX-002` 베이스 티어 기반 옵션 롤러 구현
- `AFFIX-003` 생성 아이템 인스턴스 저장 구조 구현
- `AFFIX-004` 인벤토리 표시 규칙 정리

### Phase H: 스토리/메타

- `QUEST-001` 퀘스트 상태 머신 구현
- `QUEST-002` StageDefinition에 퀘스트 트리거 연결
- `META-001` 사리 생성 로직 구현
- `META-002` 시즌 종료와 다음 생 초기화 구현
- `META-003` 1회차/2회차 플래그 구현

## 9. 실제 생성 순서

이 순서대로 만들면 충돌이 가장 적다.

1. Shared 시스템 파일
2. 카탈로그용 Definition / Catalog 자산 타입
3. 합산 런타임
4. 문신 런타임
5. 업보 런타임
6. 참/결속 런타임
7. 접사 롤링
8. 퀘스트와 내러티브
9. 저장/회차/사리
10. Editor Importer

## 10. 다음 구현 턴의 추천 시작점

다음 턴에서 바로 코드로 들어간다면 시작점은 아래가 가장 안전하다.

1. `RuntimeModifierModels.cs`
2. `PlayerStatAggregationRuntime.cs`
3. `TattooDefinition.cs`, `TattooCatalog.cs`
4. `KarmaBeadDefinition.cs`, `KarmaBeadCatalog.cs`
5. `TakrutDefinition.cs`, `TakrutRecipeDefinition.cs`

이 다섯 묶음이 먼저 생기면 이후 시스템 구현이 "자리"를 갖게 된다.

