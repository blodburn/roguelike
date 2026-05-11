# SAMSARA Core Build Systems Design

이 문서는 SAMSARA의 코어 빌드 시스템 5개를 현재 Unity 프로젝트 구조에 맞춰 데이터 주도형으로 설계하고, 실제 구현 순서까지 연결한 시스템 설계안이다.

기준 전제:
- 기존 축은 유지한다: `PlayerDefinitionRuntime -> PlayerCombatLoadoutRuntime -> BaseStatComponent / PlayerStatRuntime`
- 빌드 시스템은 가능하면 `IRuntimeModifierSource` + 런타임 해석기(resolver) 형태로 붙인다.
- 데이터 원본은 `ScriptableObject Catalog + JSON mirror`를 사용한다.
- 스탯 변경과 스킬 변경은 분리한다.
  - 스탯 변경: `RuntimeModifierSet`
  - 스킬/행동 변경: `SkillRuntimeDescriptor` 계열

현재 코드 기준 핵심 접점:
- [PlayerDefinitionRuntime](/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Player/PlayerDefinitionRuntime.cs)
- [PlayerCombatLoadoutRuntime](/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Player/PlayerCombatLoadoutRuntime.cs)
- [PlayerEquipmentStatRuntime](/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Player/PlayerEquipmentStatRuntime.cs)
- [PlayerStatAggregationRuntime](/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Shared/PlayerStatAggregationRuntime.cs)
- [TattooLoadoutRuntime](/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Tattoos/TattooLoadoutRuntime.cs)
- [KarmaBeadRuntime](/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Karma/KarmaBeadRuntime.cs)
- [TakrutLoadoutRuntime](/Users/heeyoungpark/Project/SAMSARA/Assets/Scripts/Systems/Takrut/TakrutLoadoutRuntime.cs)

중요한 구현 메모:
- 현재 `PlayerEquipmentStatRuntime`는 이미 modifier source이면서 동시에 `BaseStatComponent.Apply`를 직접 수행한다.
- 따라서 `PlayerStatAggregationRuntime`를 본격 사용하기 시작하면 장비 보너스가 중복 적용되지 않도록 장비 시스템을 `Aggregation Owned Apply` 방식으로 정리해야 한다.

---

## 0. 공통 아키텍처

### 0-1. 공통 레이어

1. `Definition Layer`
- ScriptableObject 카탈로그
- 시트에서 import된 정적 데이터

2. `Loadout Layer`
- 현재 캐릭터가 장착 중인 문신/염주/부적/참/장비 instance

3. `Resolver Layer`
- 전투 직전 사용할 유효 빌드를 계산
- 스탯, 태그, 스킬 형태, 룬워드, 오라 상태를 조합

4. `Runtime State Layer`
- 게이지, 쿨다운, 활성 오라, 업그레이드 레벨, 합성 결과, 임시 버프 등

5. `Save Layer`
- `RunSave`: 현재 플레이 세션 상태
- `MetaSave`: 시즌/윤회/수집형 영구 상태

### 0-2. 공통 런타임 흐름

```mermaid
flowchart LR
    A["SO Catalog / JSON"] --> B["Loadout Runtime"]
    B --> C["Modifier Sources"]
    B --> D["Skill Mutation Sources"]
    C --> E["PlayerStatAggregationRuntime"]
    D --> F["SkillLoadoutResolver"]
    E --> G["BaseStatComponent / PlayerStatRuntime"]
    F --> H["Combat Execution"]
    G --> H
    H --> I["Gauge / Proc / XP / Trigger"]
    I --> E
    I --> F
```

### 0-3. 공통 신규 타입

권장 공통 타입:
- `BuildLayer`
- `SkillTag`
- `SkillRuntimeDescriptor`
- `SkillMutationInstruction`
- `ProcRuleDefinition`
- `RuntimeEffectHandle`
- `RunSaveBuildSnapshot`

권장 폴더:
- `Assets/Scripts/Systems/Shared`
- `Assets/Scripts/Systems/Tattoos`
- `Assets/Scripts/Systems/Karma`
- `Assets/Scripts/Systems/Bujeok`
- `Assets/Scripts/Systems/Takrut`
- `Assets/Scripts/Systems/Affixes`
- `Assets/Scripts/Systems/Save`

---

## 1. 삭 얀트 문신 시스템

### 1-1. 시스템 역할

- 스킬 트리를 대체하는 메인 성장 축
- 신체 5부위에 문신을 장착하고, 도안 해금과 레벨업을 통해 행동 옵션과 수동 보너스를 획득
- 일부 문신은 새 스킬을 해금하고, 일부는 기존 행동의 태그와 성질을 바꾼다

슬롯:
- `Back`
- `Chest`
- `RightArm`
- `LeftArm`
- `Legs`

### 1-2. 상태도

```mermaid
stateDiagram-v2
    [*] --> LockedPattern
    LockedPattern --> OwnedPattern: "도안 드랍 획득"
    OwnedPattern --> Equipped: "부위 장착"
    Equipped --> Upgrading: "잉크 + 비용 소비"
    Upgrading --> Equipped: "레벨 상승"
    Equipped --> VisualShifted: "시각 단계 조건 충족"
    VisualShifted --> Equipped
    Equipped --> Unequipped: "장착 해제"
    Unequipped --> Equipped: "재장착"
```

### 1-3. 핵심 클래스/컴포넌트

기존 활용:
- `TattooDefinition`
- `TattooCatalog`
- `TattooLoadoutRuntime`

추가 권장:
- `TattooPatternInventoryRuntime`
  - 보유 도안 목록 관리
- `TattooProgressionRuntime`
  - 문신 레벨, 강화 비용, 잉크 소비 처리
- `TattooSkillResolver`
  - 문신이 해금하는 스킬과 행동 변형 산출
- `TattooVisualRuntime`
  - 레벨 단계별 오버레이, 머티리얼, 파츠 토글 반영
- `TattooDropRuleDefinition`
  - 도안 드랍 규칙
- `TattooUpgradeRuleDefinition`
  - 부위별 성장 규칙, 비용 곡선

### 1-4. 데이터 모델

`TattooDefinition`
- `tattooId`
- `bodySlot`
- `rarity`
- `maxLevel`
- `grantedSkillIds`
- `passiveBonuses`
- `perLevelBonuses`
- `grantedSkillTags`
- `mutationInstructions`
- `visualProfileId`
- `dropRuleId`
- `upgradeRuleId`

`TattooVisualProfile`
- `visualProfileId`
- `levelBreakpoints`
- `overlayPrefabRef`
- `materialVariantRefs`
- `vfxOnUpgrade`

`TattooOwnedState`
- `tattooId`
- `isUnlocked`
- `currentLevel`
- `experience`
- `visualStage`

### 1-5. 전투 중 계산 순서

1. 문신 장착 상태 읽기
2. 부위별 passive/per-level 보너스를 `RuntimeModifierSet`으로 집계
3. `TattooSkillResolver`가 문신 해금 스킬과 행동 태그 변경 생성
4. `PlayerCombatLoadoutRuntime`의 기본 액션 풀과 합성
5. 실제 스킬 실행 시 문신 부여 태그와 보너스 배율 반영
6. 적 처치/이벤트 시 도안 드랍 또는 문신 성장 이벤트 발생

### 1-6. 저장/로드 포인트

`RunSave`
- 장착한 5부위 문신 ID
- 각 문신 레벨
- 시각 단계

`MetaSave`
- 해금한 도안 목록
- 누적 잉크/전용 재료
- 시즌 간 계승 규칙이 있는 경우 계승 포인트

### 1-7. QA 체크리스트

- 같은 부위에 문신 2개가 동시에 장착되지 않는가
- 레벨업 후 passive/per-level 보너스가 한 번만 적용되는가
- 문신이 부여한 스킬이 퀵슬롯에 정상적으로 노출되는가
- 문신 해제 시 해금 스킬이 남아 있지 않는가
- 시각 단계가 레벨 구간과 정확히 맞는가
- 도안 미보유 상태에서 장착 또는 업그레이드가 불가능한가

---

## 2. 염주 + 업보 게이지 + 오라 시스템

### 2-1. 시스템 역할

- 플레이 리듬을 만드는 변신형 버프 시스템
- 염주는 장착형 아이템, 오라는 발동형 상태
- 선업/악업/중립에 따라 게이지 획득 조건과 발동 효과가 달라진다

정렬:
- `Bun`
- `Bap`
- `Balance`

### 2-2. 상태도

```mermaid
stateDiagram-v2
    [*] --> Passive
    Passive --> Charging: "전투 이벤트 발생"
    Charging --> Ready: "게이지 MAX"
    Ready --> AuraActive: "자동 발동 또는 즉시 발동"
    AuraActive --> AuraEnding: "지속시간 종료"
    AuraEnding --> Passive: "게이지 초기화 또는 잔여 규칙 적용"
    AuraActive --> Passive: "해제 / 사망 / 스테이지 종료"
```

### 2-3. 핵심 클래스/컴포넌트

기존 활용:
- `KarmaBeadDefinition`
- `KarmaBeadCatalog`
- `KarmaBeadRuntime`

추가 권장:
- `KarmaGaugeRuntime`
  - 현재 업보 게이지 수치 관리
- `AuraRuntime`
  - 오라 활성/종료/잔여 시간 관리
- `KarmaEventRouter`
  - 처치, 피격, 회피, 스킬 사용 등의 이벤트를 게이지 규칙으로 변환
- `AuraPresentationRuntime`
  - VFX/SFX/PostProcess 트리거
- `KarmaAuraDefinition`
  - 오라 효과 데이터

### 2-4. 데이터 모델

`KarmaBeadDefinition`
- `beadId`
- `alignment`
- `passiveBonuses`
- `gaugeGainBonusPercent`
- `gainRuleProfileId`
- `auraId`

`KarmaAuraDefinition`
- `auraId`
- `alignment`
- `durationSeconds`
- `statModifiers`
- `onActivateFlags`
- `onTickFlags`
- `vfxProfileId`
- `sfxProfileId`
- `postProcessProfileId`

`KarmaGaugeState`
- `currentGauge`
- `maxGauge`
- `auraActive`
- `remainingSeconds`
- `lastActivatedAt`

### 2-5. 전투 중 계산 순서

1. 염주 passive 보너스를 상시 적용
2. 전투 이벤트 발생
3. `KarmaEventRouter`가 이벤트를 게이지 증감으로 환산
4. `KarmaGaugeRuntime`가 MAX 도달 여부 판단
5. MAX면 `AuraRuntime` 활성
6. `AuraRuntime`가 오라 보너스를 `RuntimeModifierSet`으로 추가
7. `AuraPresentationRuntime`가 VFX/SFX 트리거
8. 종료 시 오라 modifier 제거 후 게이지 상태 갱신

### 2-6. 저장/로드 포인트

`RunSave`
- 장착 염주 ID
- 현재 게이지
- 오라 활성 여부
- 남은 지속시간

`MetaSave`
- 해금한 염주 도감
- 시즌 누적 업보 관련 해금

### 2-7. QA 체크리스트

- 선업/악업/중립 게이지 규칙이 서로 뒤바뀌지 않는가
- 오라 발동 시 passive와 aura 보너스가 중복 폭증하지 않는가
- 스테이지 이동 후 오라 남은 시간이 보존 또는 초기화 규칙대로 동작하는가
- VFX/SFX가 중첩 생성되지 않는가
- 게이지 MAX 직전 연속 타격 시 오라가 2회 발동되지 않는가
- 사망 시 오라 상태가 안전하게 해제되는가

---

## 3. 부적 시스템

### 3-1. 시스템 역할

- 스킬 태그 기반 개조 시스템
- 같은 스킬을 투사체형, 광역형, 근접형, 트리거형 등으로 변형
- 스탯 보너스가 아니라 `행동 구조`를 바꾸는 시스템

핵심 원칙:
- 부적은 직접 스탯을 많이 올리지 않는다
- 부적은 `SkillRuntimeDescriptor`를 바꾼다
- 복수 장착 시 동일 mechanic group 충돌을 제어해야 한다

### 3-2. 상태도

```mermaid
stateDiagram-v2
    [*] --> Equipped
    Equipped --> CandidateBuild: "전투 시작 / 장착 변경"
    CandidateBuild --> Resolved: "태그 매칭 + 우선순위 정렬"
    Resolved --> ActiveSkillProfile: "유효 변형 확정"
    ActiveSkillProfile --> Rebuild: "장착 변경 / 스킬 변경 / 문신 변경"
    Rebuild --> CandidateBuild
```

### 3-3. 핵심 클래스/컴포넌트

추가 권장:
- `SkillTag`
  - `Projectile`, `AoE`, `Melee`, `Dash`, `Jump`, `Summon`, `Trigger`, `Buff`
- `SkillRuntimeDescriptor`
  - 실제 전투에 쓰일 스킬의 계산 결과
- `SkillModifierDefinition`
  - 부적 definition
- `SkillModifierCatalog`
- `SkillModifierLoadoutRuntime`
  - 장착 중인 부적 관리
- `SkillMutationResolver`
  - 태그 기반 매칭과 충돌 해결
- `SkillMutationRuleSet`
  - 복수 장착 처리 규칙

### 3-4. 데이터 모델

`SkillModifierDefinition`
- `modifierId`
- `targetTags`
- `mechanicGroup`
- `priority`
- `stackMode`
- `mutationType`
- `numericParams`
- `statModifiers`
- `drawbackParams`
- `exclusiveWith`

`SkillRuntimeDescriptor`
- `skillId`
- `resolvedTags`
- `damageProfile`
- `projectileCount`
- `projectilePattern`
- `areaRadius`
- `meleeArc`
- `triggerMode`
- `cooldownSeconds`
- `resourceCost`
- `attachedRules`

`stackMode` 권장:
- `ExclusiveHighestPriority`
- `Additive`
- `AdditiveCapped`
- `Replace`

복수 장착 기본 규칙:
- 같은 `mechanicGroup`은 가장 높은 `priority` 1개만 적용
- 다른 그룹은 동시 적용 가능
- 수치 증가는 `cap`을 둬서 무한 확장을 막음

### 3-5. 전투 중 계산 순서

1. 기본 액션/스킬 풀 확보
2. 문신과 참에서 추가된 태그/플래그 반영
3. `SkillModifierLoadoutRuntime`가 장착 부적 목록 반환
4. `SkillMutationResolver`가 타겟 태그 매칭
5. 충돌 그룹별 우선순위 정렬
6. 최종 `SkillRuntimeDescriptor` 생성
7. 전투 실행기는 descriptor 기준으로 투사체 수, 범위, 근접판정, 발동 조건을 적용

### 3-6. 저장/로드 포인트

`RunSave`
- 장착 부적 ID 목록
- 슬롯 위치
- 잠금 여부

`MetaSave`
- 수집한 부적 도감
- 해금된 특수 부적 조합

### 3-7. QA 체크리스트

- 투사체형과 근접형이 동일 mechanic group일 때 둘 다 동시에 적용되지 않는가
- 서로 다른 mechanic group 조합은 예상대로 함께 동작하는가
- 태그 없는 스킬에 부적이 잘못 적용되지 않는가
- 부적 해제 후 skill descriptor가 원상복구되는가
- 범위/투사체 수/트리거형 변경 시 쿨다운과 리소스 비용이 비정상적으로 누적되지 않는가

---

## 4. 참(Takrut) + 사이 신 결속 시스템

### 4-1. 시스템 역할

- 8종 참을 장착하고, 2개/3개/4개 조합으로 결속 효과를 발동
- 단일 참은 기초 스탯 또는 특성 제공
- 결속은 룬워드처럼 세트 플래그와 특수 규칙을 부여
- 합성, 재활용, 해제가 가능한 장기 빌드 조합 축

### 4-2. 상태도

```mermaid
stateDiagram-v2
    [*] --> Owned
    Owned --> Equipped: "장착"
    Equipped --> BoundCheck: "장착 조합 갱신"
    BoundCheck --> BondActive: "2/3/4개 레시피 충족"
    BoundCheck --> Equipped: "레시피 미충족"
    BondActive --> Recycled: "재활용"
    BondActive --> Unequipped: "해제"
    Owned --> Synthesized: "합성"
    Synthesized --> Owned
```

### 4-3. 핵심 클래스/컴포넌트

기존 활용:
- `TakrutDefinition`
- `TakrutCatalog`
- `TakrutRecipeDefinition`
- `TakrutRecipeCatalog`
- `TakrutLoadoutRuntime`

추가 권장:
- `SaiSinBondRuntime`
  - 활성 결속 효과 계산
- `TakrutInventoryRuntime`
  - 보유 참, 중복 수량, 등급 관리
- `TakrutCraftService`
  - 합성 처리
- `TakrutRecycleService`
  - 재활용 처리
- `TakrutBondPresentationRuntime`
  - 결속 이펙트/아이콘/UI 표시

### 4-4. 데이터 모델

`TakrutDefinition`
- `takrutId`
- `symbol`
- `rarity`
- `baseModifiers`
- `procFlags`
- `craftValue`

`TakrutRecipeDefinition`
- `recipeId`
- `requiredSymbols`
- `requiresExactCount`
- `slotCountTier`
- `grantedModifiers`
- `grantedFlags`
- `runewordLabel`
- `description`

`SaiSinBondState`
- `activeRecipeIds`
- `activeFlags`
- `equippedTakrutIds`
- `bondTier`

### 4-5. 전투 중 계산 순서

1. 장착 참의 기초 modifier 적용
2. `TakrutLoadoutRuntime`가 심볼 카운트 계산
3. `SaiSinBondRuntime`가 2/3/4개 레시피 충족 여부 계산
4. 활성 레시피의 modifier/flag 적용
5. 룬워드형 플래그는 skill resolver나 proc resolver에 전달

### 4-6. 저장/로드 포인트

`RunSave`
- 현재 장착 참
- 활성 결속 레시피

`MetaSave`
- 보유 참 인벤토리
- 합성 재료
- 재활용 자원
- 잠금/즐겨찾기 상태

### 4-7. QA 체크리스트

- 동일 심볼 중복 장착 시 exact recipe 판정이 정확한가
- 2개/3개/4개 결속이 단계별로 맞게 발동하는가
- 결속 해제 후 룬워드 효과가 남아 있지 않는가
- 합성 결과가 중복/누락 없이 인벤토리에 반영되는가
- 재활용 시 장착 중인 참이 잘못 소모되지 않는가

---

## 5. 접두사/접미사 + 반비례 잠재력 시스템

### 5-1. 시스템 역할

- 장비 파밍의 장기 리텐션을 담당하는 시스템
- `베이스 성능`과 `옵션 폭발력`을 반비례시켜 수평적 선택을 유도
- T1은 잭팟 확률이 높고 T4는 베이스가 강하지만 옵션 폭발력은 낮다

핵심 설계 목표:
- 기대값은 비슷하게 맞추고 분산과 빌드 성향만 다르게 한다
- 상위 티어가 하위 티어를 완전히 무효화하지 않게 한다

### 5-2. 상태도

```mermaid
stateDiagram-v2
    [*] --> BaseDrop
    BaseDrop --> TierAssigned: "item tier 결정"
    TierAssigned --> PotentialRolled: "반비례 잠재력 테이블 적용"
    PotentialRolled --> AffixRolled: "접두/접미 슬롯 및 옵션 롤"
    AffixRolled --> Equipped: "장착"
    AffixRolled --> Salvaged: "분해"
    Equipped --> Reforged: "재련/재롤"
    Reforged --> AffixRolled
```

### 5-3. 핵심 클래스/컴포넌트

중요 전제:
- 현재 `ItemCatalogEntry`만으로는 instance 기반 affix를 안전하게 처리하기 어렵다
- 접사 시스템을 위해서는 장비 instance 계층이 먼저 필요하다

추가 권장:
- `EquipmentInstanceData`
- `EquipmentInstanceRuntime`
- `AffixDefinition`
- `AffixCatalog`
- `AffixWeightTableDefinition`
- `PotentialCurveDefinition`
- `ItemRollService`
- `AffixModifierSource`

### 5-4. 데이터 모델

`EquipmentInstanceData`
- `instanceId`
- `baseItemId`
- `itemTier`
- `quality`
- `rolledPrefixIds`
- `rolledSuffixIds`
- `basePowerScalar`
- `affixPotentialScalar`
- `seed`

`AffixDefinition`
- `affixId`
- `affixKind`
- `allowedItemCategories`
- `allowedSlots`
- `valueMode`
- `minValue`
- `maxValue`
- `weightGroup`
- `exclusiveGroup`

`PotentialCurveDefinition`
- `itemTier`
- `basePowerScalar`
- `jackpotWeightScalar`
- `lowTierWeightScalar`
- `affixSlotMin`
- `affixSlotMax`

권장 티어 방향:
- `T1`: 낮은 base, 높은 jackpot weight
- `T2`: 중간 base, 중간 jackpot
- `T3`: 높은 base, 안정형 affix
- `T4`: 매우 높은 base, 낮은 jackpot, 좁은 affix 분산

### 5-5. 전투 중 계산 순서

1. 장비 base item의 기본 스탯 적용
2. instance tier와 potential scalar 반영
3. rolled prefix/suffix modifier 적용
4. 이후 문신/참/염주 등 다른 build source와 합산

### 5-6. 저장/로드 포인트

`RunSave`
- 현재 장착 중인 instance ID

`MetaSave`
- 인벤토리의 장비 instance 전체
- 재련/잠금 상태
- 분해 재료

### 5-7. QA 체크리스트

- 같은 base item이라도 instance마다 affix가 독립적으로 유지되는가
- T1이 T4보다 평균 기대값이 무조건 낮아지지 않고, 대신 분산이 큰가
- exclusive affix group이 동시에 붙지 않는가
- 재접속 후 instance의 affix 값이 바뀌지 않는가
- 장비 해제/교체 시 affix 보너스가 정확히 제거되는가

---

## 6. 전투 중 계산 순서

현재 코드와 맞는 권장 계산 순서:

1. `PlayerDefinitionRuntime`
- 캐릭터 베이스 스탯과 초기 액션 풀 구성

2. `PlayerLevelSystem`
- 레벨 기반 베이스 성장 적용

3. `EquipmentInstance / EquipmentLoadout`
- 장비 베이스 스탯 적용

4. `AffixModifierSource`
- 접두/접미 modifier 적용

5. `TattooLoadoutRuntime`
- 문신 passive/per-level modifier 적용

6. `TakrutLoadoutRuntime + SaiSinBondRuntime`
- 참과 결속 효과 적용

7. `KarmaBeadRuntime + AuraRuntime`
- 염주 passive와 오라 active 적용

8. `Temporary Buff / Debuff`
- 포션, 스테이지 버프, 디버프 적용

9. `PlayerStatAggregationRuntime`
- 위 modifier를 정렬 후 최종 `BaseStatComponent`에 반영

10. `SkillLoadoutResolver`
- 기본 액션 + 문신 해금 + 부적 변형 + 참/오라 플래그를 합쳐 최종 `SkillRuntimeDescriptor` 작성

11. 공격 실행
- 무기 스탯과 skill coefficient로 원본 피해 산출
- projectile/aoe/melee/trigger 변형 적용
- crit, attack speed, cooldown reduction, move-related modifiers 계산

12. 피격 처리
- 수비 측은 현재처럼 `Health.TakeDamage`에서 회피, 방어력, 피해감소율 적용

13. 후처리
- 업보 게이지 증가
- on-hit / on-kill proc 처리
- 문신 XP 또는 특수 성장 조건 반영

주의:
- 방어 계산은 수비측 `Health`에서 처리하는 현재 구조를 유지하는 것이 안전하다.
- 빌드 시스템은 가급적 공격자 측의 `pre-mitigation damage`, `attack flags`, `runtime tags`까지만 만든다.

---

## 7. 저장/로드 설계

### 7-1. `RunSave`

필수:
- 장착 중인 문신/염주/부적/참
- 오라 활성 여부와 잔여 시간
- 업보 게이지 현재 값
- 장착 장비 instance ID
- 현재 스킬 슬롯 구성

### 7-2. `MetaSave`

필수:
- 해금한 문신 도안
- 보유 잉크/재료
- 보유 참 인벤토리
- 부적 수집 도감
- 장비 instance 창고
- 시즌 계승 포인트

### 7-3. 저장 타이밍

- 장착 변경 직후
- 강화/합성/재활용 직후
- 오라 발동/종료 시
- 스테이지 진입/클리어 시
- 앱 종료/백그라운드 전환 시

---

## 8. 시스템별 구현 우선순위

### 8-1. 1차 기반 공사

1. `PlayerStatAggregationRuntime`를 중심으로 modifier ownership 정리
2. `PlayerEquipmentStatRuntime`를 source-only 또는 aggregator-aware 방식으로 정리
3. `SkillTag`, `SkillRuntimeDescriptor`, `SkillMutationInstruction` 도입
4. `RunSave` / `MetaSave` 스냅샷 분리

### 8-2. 2차 구현

1. 문신 시스템
2. 염주 + 업보 게이지 + 오라
3. 참 + 사이 신 결속

이 3개는 현재 이미 런타임 골격이 있으므로 확장 비용이 낮다.

### 8-3. 3차 구현

1. 부적 시스템

부적은 스킬 태그/행동 descriptor 계층이 먼저 있어야 하므로 독립 구현보다 늦게 가는 편이 안전하다.

### 8-4. 4차 구현

1. 접두/접미사 + 반비례 잠재력

이 시스템은 item instance 계층이 선행되어야 하므로 마지막이 가장 현실적이다.

---

## 9. 실제 생성 권장 클래스 목록

### 9-1. Shared

- `Assets/Scripts/Systems/Shared/BuildLayer.cs`
- `Assets/Scripts/Systems/Shared/SkillTag.cs`
- `Assets/Scripts/Systems/Shared/SkillRuntimeDescriptor.cs`
- `Assets/Scripts/Systems/Shared/SkillMutationInstruction.cs`
- `Assets/Scripts/Systems/Save/RunSaveBuildSnapshot.cs`
- `Assets/Scripts/Systems/Save/MetaBuildSnapshot.cs`

### 9-2. Tattoos

- `Assets/Scripts/Systems/Tattoos/TattooPatternInventoryRuntime.cs`
- `Assets/Scripts/Systems/Tattoos/TattooProgressionRuntime.cs`
- `Assets/Scripts/Systems/Tattoos/TattooSkillResolver.cs`
- `Assets/Scripts/Systems/Tattoos/TattooVisualRuntime.cs`
- `Assets/Scripts/Systems/Tattoos/TattooUpgradeRuleDefinition.cs`

### 9-3. Karma

- `Assets/Scripts/Systems/Karma/KarmaGaugeRuntime.cs`
- `Assets/Scripts/Systems/Karma/KarmaAuraDefinition.cs`
- `Assets/Scripts/Systems/Karma/AuraRuntime.cs`
- `Assets/Scripts/Systems/Karma/KarmaEventRouter.cs`
- `Assets/Scripts/Systems/Karma/AuraPresentationRuntime.cs`

### 9-4. Bujeok

- `Assets/Scripts/Systems/Bujeok/SkillModifierDefinition.cs`
- `Assets/Scripts/Systems/Bujeok/SkillModifierCatalog.cs`
- `Assets/Scripts/Systems/Bujeok/SkillModifierLoadoutRuntime.cs`
- `Assets/Scripts/Systems/Bujeok/SkillMutationResolver.cs`
- `Assets/Scripts/Systems/Bujeok/SkillMutationRuleSet.cs`

### 9-5. Takrut

- `Assets/Scripts/Systems/Takrut/SaiSinBondRuntime.cs`
- `Assets/Scripts/Systems/Takrut/TakrutInventoryRuntime.cs`
- `Assets/Scripts/Systems/Takrut/TakrutCraftService.cs`
- `Assets/Scripts/Systems/Takrut/TakrutRecycleService.cs`
- `Assets/Scripts/Systems/Takrut/TakrutBondPresentationRuntime.cs`

### 9-6. Affixes

- `Assets/Scripts/Systems/Affixes/EquipmentInstanceData.cs`
- `Assets/Scripts/Systems/Affixes/EquipmentInstanceRuntime.cs`
- `Assets/Scripts/Systems/Affixes/AffixDefinition.cs`
- `Assets/Scripts/Systems/Affixes/AffixCatalog.cs`
- `Assets/Scripts/Systems/Affixes/AffixWeightTableDefinition.cs`
- `Assets/Scripts/Systems/Affixes/PotentialCurveDefinition.cs`
- `Assets/Scripts/Systems/Affixes/ItemRollService.cs`
- `Assets/Scripts/Systems/Affixes/AffixModifierSource.cs`

---

## 10. 추천 구현 순서

스프린트 1:
1. modifier ownership 정리
2. `SkillRuntimeDescriptor` 계층 도입
3. 문신 레벨/해금/시각 단계 구현

스프린트 2:
1. `KarmaGaugeRuntime`
2. `AuraRuntime`
3. `KarmaEventRouter`

스프린트 3:
1. `SaiSinBondRuntime`
2. 참 합성/재활용

스프린트 4:
1. 부적 resolver
2. skill tag 기반 descriptor 재구성

스프린트 5:
1. 장비 instance 계층 도입
2. affix roll
3. 반비례 잠재력 테이블 연결

---

## 11. 최종 권고

- 문신은 가장 먼저 완성해야 한다. 이 시스템이 사실상 클래스/스킬트리 역할을 대체한다.
- 오라는 그 다음이다. 전투의 리듬과 빌드의 정체성을 빠르게 체감시켜 준다.
- 부적과 affix는 둘 다 강력하지만, 각각 `skill descriptor`, `item instance`라는 기반 공사가 필요하므로 성급히 붙이면 유지보수가 무너진다.
- 현재 프로젝트에서는 `스탯 aggregation`과 `스킬 mutation`을 분리하는 것이 장기적으로 가장 중요한 구조적 결정이다.
