# SAMSARA Data Pipeline Design

이 문서는 Google Sheets 기반 기획 데이터를 현재 Unity 프로젝트의 `ScriptableObject Catalog + JSON + Runtime Loader` 구조로 정규화하는 데이터 파이프라인 설계안이다.

기준 방향:
- 기존 `Assets/Data`, `Assets/Resources/Data`, `Assets/json` 패턴을 최대한 유지한다.
- 디자이너는 Google Sheets만 수정하고, Unity에서는 재임포트만 수행한다.
- Unity 런타임은 `ScriptableObject`를 우선 사용하고, JSON은 런타임 로더/외부 동기화/디버그 보조 용도로 유지한다.
- 시스템성 시트와 콘텐츠성 시트를 분리해서 처리한다.

---

## 1. 데이터 엔티티 목록

### 1-1. Stage / Monster / Quest 계열

1. `StageDefinitionRecord`
- 시트 출처: `스테이지`
- 역할: 스테이지 메타데이터와 진행 순서 정의

2. `StageEncounterRecord`
- 시트 출처: `스테이지별 몬스터 배치`
- 역할: 특정 스테이지에 어떤 몬스터가 어떤 의도로 배치되는지 정의

3. `MonsterDefinitionRecord`
- 시트 출처: `스테이지별 등장 몬스터`
- 역할: 몬스터의 코어 정의, 타입, 특징, 표시용 번호 유지

4. `QuestDefinitionRecord`
- 시트 출처: `퀘슽`
- 역할: 메인 퀘스트, 서브 퀘스트, 반복 퀘스트 정의

5. `QuestStepRecord`
- 시트 출처: `퀘슽`
- 역할: 퀘스트 내부 단계, 목표, 기믹, 결과 분리

### 1-2. System / Build 계열

6. `TattooSystemConfigRecord`
- 시트 출처: `문신시스템`
- 역할: 문신 슬롯 구조, 성장 규칙, 해금/레벨업 비용, 빌드 예시

7. `TattooPresetRecord`
- 시트 출처: `문신시스템`
- 역할: 예시 빌드, 샘플 슬롯 조합, 추후 실데이터의 초기 프리셋

8. `KarmaBeadDefinitionRecord`
- 시트 출처: `염주`
- 역할: 염주 아이템 정의, 정렬(선업/악업/중립), 게이지 규칙

9. `KarmaAuraDefinitionRecord`
- 시트 출처: `오라`
- 역할: 오라 발동 시 실제 버프/상태 수치 정의

10. `SkillModifierDefinitionRecord`
- 시트 출처: `부적`
- 역할: 스킬 태그 기반 개조 정의

11. `TakrutDefinitionRecord`
- 시트 출처: `참`
- 역할: 8종 참의 기본 스탯 정의

12. `TakrutRecipeDefinitionRecord`
- 시트 출처: `참`
- 역할: 참 조합 레시피와 결속 효과 정의

13. `AffixDefinitionRecord`
- 시트 출처: `접두사.접미사 시스템`
- 역할: 접두/접미 효과, 허용 장비 타입, 수식어/표시 규칙

14. `AffixWeightTableRecord`
- 시트 출처: `접사 확률`
- 역할: 티어별 접사 롤 가중치

### 1-3. 보조 / 파생 엔티티

15. `ValidationIssueRecord`
- Importer가 생성하는 검증 리포트용 구조

16. `ImportManifestRecord`
- 마지막 import 시 해시, 시트 버전, row count, generated 파일 목록 저장

17. `LocalizationTokenRecord`
- 몬스터/퀘스트/아이템 텍스트를 `*_langpack`로 분리할 때 쓰는 공통 토큰

---

## 2. 각 엔티티의 필드 정의

### 2-1. `StageDefinitionRecord`

- `stageId`
- `regionId`
- `regionIndex`
- `stageIndex`
- `displayNameKo`
- `displayNameEn`
- `theme`
- `mapArchetype`
- `gimmickSummary`
- `recommendedDifficultyTier`
- `completionNextStageId`
- `entryQuestId`
- `exitQuestId`
- `legacySheetLabel`

시트 매핑:
- `Stage` 열은 숫자 대신 내부적으로 `regionIndex`, `stageIndex`로 정규화
- `컨셉 및 특징 (Gimmick)`은 `gimmickSummary`로 매핑
- `Village` 같은 신규 타입도 `mapArchetype` 값으로 직접 저장

### 2-2. `StageEncounterRecord`

- `encounterId`
- `stageId`
- `monsterIds`
- `roles`
- `spawnNotes`
- `waveType`
- `containsElite`
- `containsBoss`
- `legacyMonsterNos`

시트 매핑:
- `등장 몬스터 (No.는 도감 번호)`는 파싱 후 `monsterIds`와 `legacyMonsterNos` 둘 다 유지
- `[정예]`, `[준보스]`, `[보스]` 태그를 `roles`와 `containsElite/Boss`로 정규화

### 2-3. `MonsterDefinitionRecord`

- `monsterId`
- `legacyNo`
- `regionId`
- `stageId`
- `displayNameKo`
- `displayNameEn`
- `monsterRole`
- `combatTags`
- `summary`
- `spawnFamily`
- `readyToUse`
- `jsonDataId`

시트 매핑:
- `No`는 유지하되 참조 키로 쓰지 않음
- `타입`은 `monsterRole`
- `특징`은 `summary`
- `stageId`는 섹션 헤더 `1-1. 침묵의 경계` 같은 라인에서 추론

### 2-4. `QuestDefinitionRecord`

- `questId`
- `regionId`
- `questKind`
- `questLine`
- `displayNameKo`
- `displayNameEn`
- `giverNpcId`
- `unlockCondition`
- `rewardSummary`
- `narrativeSummary`
- `repeatable`

`questKind` 예시:
- `Main`
- `Side`
- `Repeatable`
- `Challenge`
- `Collection`

### 2-5. `QuestStepRecord`

- `questStepId`
- `questId`
- `stepIndex`
- `title`
- `description`
- `objectiveText`
- `gimmickText`
- `resultText`
- `targetMonsterId`
- `targetItemId`
- `targetCount`
- `nextQuestStepId`

`퀘슽` 시트는 자유서술형이므로 정규식 기반 파서가 필요하다.

파싱 기준 예시:
- `1. 메인 퀘스트:` -> 새 퀘스트 시작
- `1단계:` -> 새 step 시작
- `내용:` -> `description`
- `목표:` -> `objectiveText`
- `기믹:` -> `gimmickText`
- `결과:` -> `resultText`
- `보상:` -> 상위 `QuestDefinitionRecord.rewardSummary` 또는 step reward로 누적

### 2-6. `TattooSystemConfigRecord`

- `systemId`
- `bodySlotDefinitions`
- `unlockCurrencyId`
- `upgradeCurrencyId`
- `maxLevel`
- `defaultInkItemId`
- `defaultNeedleItemId`
- `supportsDuplicateUpgrade`
- `visualLevelRules`
- `notes`

`bodySlotDefinitions` 내부 필드:
- `slot`
- `role`
- `exampleContent`
- `designIntent`

### 2-7. `TattooPresetRecord`

- `presetId`
- `displayName`
- `archetype`
- `backTattooId`
- `chestTattooId`
- `rightArmTattooId`
- `leftArmTattooId`
- `legsTattooId`
- `summary`

현재 `문신시스템` 시트는 실제 tattoo row보다 규칙과 예시가 많기 때문에, 1차 import에서는 `SystemConfig + Preset` 중심이 더 안전하다.

### 2-8. `KarmaBeadDefinitionRecord`

- `beadId`
- `legacyItemId`
- `displayNameKo`
- `grade`
- `alignment`
- `durationSecondsMin`
- `durationSecondsMax`
- `gaugeGainMinPercent`
- `gaugeGainMaxPercent`
- `passiveSummary`
- `auraId`
- `description`

### 2-9. `KarmaAuraDefinitionRecord`

- `auraId`
- `beadId`
- `alignment`
- `durationSeconds`
- `statModifiers`
- `specialFlags`
- `vfxProfileId`
- `sfxProfileId`
- `postProcessProfileId`

설계 원칙:
- `염주`는 장착 아이템 정의
- `오라`는 실제 발동 효과 정의
- 둘은 `beadId`로 join

### 2-10. `SkillModifierDefinitionRecord`

- `modifierId`
- `displayNameKo`
- `grade`
- `targetTags`
- `mechanicChangeType`
- `mechanicParams`
- `statModifiers`
- `drawbackSummary`
- `uiIconKey`

`targetTags` 예시:
- `Projectile`
- `AoE`
- `Melee`
- `Summon`
- `Buff`

### 2-11. `TakrutDefinitionRecord`

- `takrutId`
- `symbol`
- `displayNameKo`
- `baseModifiers`
- `roleSummary`
- `upgradePathId`

### 2-12. `TakrutRecipeDefinitionRecord`

- `recipeId`
- `displayNameKo`
- `requiredTakrutIds`
- `requiredSymbols`
- `requiresExactCount`
- `grantedModifiers`
- `grantedFlags`
- `displayPrefix`
- `description`

### 2-13. `AffixDefinitionRecord`

- `affixId`
- `affixKind`
- `displayNameKo`
- `displayNameEn`
- `internalStatKey`
- `allowedItemCategories`
- `allowedEquipmentSlots`
- `valueMode`
- `minValue`
- `maxValue`
- `displayTemplate`
- `tierGroup`

`affixKind`:
- `Prefix`
- `Suffix`

`valueMode`:
- `Flat`
- `Percent`
- `Special`

### 2-14. `AffixWeightTableRecord`

- `tableId`
- `itemTier`
- `affixLevel1Weight`
- `affixLevel2Weight`
- `affixLevel3Weight`
- `affixLevel4Weight`
- `affixLevel5Weight`
- `notes`

시트의 `#ERROR!` 구간은 저장하지 않고, weight만 저장한다.

---

## 3. Unity 자산 형태 제안

### 3-1. 기본 원칙

- 에디터 참조와 빌드 안전성이 필요한 데이터는 `ScriptableObject`
- 런타임 로더/외부 검증/원본 보존/비교가 필요한 데이터는 `JSON`
- 3D 모델, 아이콘, 대형 초상화, 사운드, 비디오처럼 무거운 에셋만 `Addressable` 고려

### 3-2. 자산 배치 원칙

#### `Assets/Data`

에디터와 런타임 공용 `ScriptableObject` 카탈로그:

- `Assets/Data/Stages/StageCatalog_Main.asset`
- `Assets/Data/Stages/Stage_*.asset`
- `Assets/Data/Monsters/MonsterCatalog_Main.asset`
- `Assets/Data/Quests/QuestCatalog_Main.asset`
- `Assets/Data/Systems/Tattoos/TattooCatalog_Main.asset`
- `Assets/Data/Systems/Karma/KarmaBeadCatalog_Main.asset`
- `Assets/Data/Systems/Karma/KarmaAuraCatalog_Main.asset`
- `Assets/Data/Systems/Bujeok/SkillModifierCatalog_Main.asset`
- `Assets/Data/Systems/Takrut/TakrutCatalog_Main.asset`
- `Assets/Data/Systems/Takrut/TakrutRecipeCatalog_Main.asset`
- `Assets/Data/Systems/Affixes/AffixCatalog_Main.asset`
- `Assets/Data/Systems/Affixes/AffixWeightTable_Main.asset`

#### `Assets/Resources/Data`

런타임 로더/패치/디버그 비교용 JSON 미러:

- `Assets/Resources/Data/Stages/stage_catalog.json`
- `Assets/Resources/Data/Monsters/monster_catalog.json`
- `Assets/Resources/Data/Quests/quest_catalog_r1.json`
- `Assets/Resources/Data/Systems/tattoo_system.json`
- `Assets/Resources/Data/Systems/karma_beads.json`
- `Assets/Resources/Data/Systems/karma_auras.json`
- `Assets/Resources/Data/Systems/skill_modifiers.json`
- `Assets/Resources/Data/Systems/takrut_catalog.json`
- `Assets/Resources/Data/Systems/takrut_recipes.json`
- `Assets/Resources/Data/Systems/affixes.json`
- `Assets/Resources/Data/Systems/affix_weights.json`

#### `Assets/json`

원본 보존/재임포트 캐시/언어팩/대형 editor-only normalized source:

- `Assets/json/sheets/stages.json`
- `Assets/json/sheets/stage_encounters.json`
- `Assets/json/sheets/monsters.json`
- `Assets/json/sheets/quests.json`
- `Assets/json/sheets/tattoos.json`
- `Assets/json/sheets/karma_beads.json`
- `Assets/json/sheets/karma_auras.json`
- `Assets/json/sheets/skill_modifiers.json`
- `Assets/json/sheets/takrut.json`
- `Assets/json/sheets/takrut_recipes.json`
- `Assets/json/sheets/affixes.json`
- `Assets/json/sheets/affix_weights.json`
- `Assets/json/sheets/import_manifest.json`

### 3-3. Addressable 제안

Addressable 권장:
- 아이콘 팩
- 초상화
- 컷신 텍스처
- 비디오
- 대형 몬스터 모델

Addressable 비권장:
- `ScriptableObject Catalog`
- 작은 시스템 JSON
- 룰 테이블

---

## 4. Importer Editor Tool 설계

### 4-1. 구성 요소

1. `GoogleSheetImportSettings`
- Spreadsheet URL / file id
- 시트명 또는 gid 매핑
- 출력 경로
- import 옵션

2. `GoogleSheetDownloader`
- 공개 export URL 또는 인증 기반 다운로드 지원
- `xlsx`와 `csv` 둘 다 지원

3. `WorkbookParser`
- 시트별 row/section 파싱
- merged/freeform 텍스트 지원

4. `SamsaraSheetNormalizer`
- 각 시트의 자유서술을 DTO로 정규화
- 예: `퀘슽`를 `QuestDefinitionRecord + QuestStepRecord`로 분해

5. `SamsaraCatalogBuilder`
- DTO -> ScriptableObject 갱신
- 기존 asset 유지, ID 매칭 갱신

6. `SamsaraRuntimeJsonBuilder`
- DTO -> `Assets/Resources/Data/...` JSON 출력

7. `SamsaraValidationRunner`
- 참조, 중복, 누락, 수치 오류 검사

8. `SamsaraImportWindow`
- 메뉴 위치: `Tools/SAMSARA/Data Pipeline`
- 버튼:
  - `Download`
  - `Normalize`
  - `Build SO Catalogs`
  - `Build Runtime JSON`
  - `Validate`
  - `Reimport All`

### 4-2. 권장 import 순서

1. 스프레드시트 다운로드
2. raw workbook 스냅샷 저장
3. 시트별 normalized JSON 생성
4. normalized JSON 검증
5. ScriptableObject 카탈로그 생성/업데이트
6. runtime JSON 미러 생성
7. validation report 저장

### 4-3. 재임포트 전략

- 항상 `ID` 기준으로 기존 자산 업데이트
- asset 자체를 삭제 후 재생성하지 않음
- row hash가 동일한 항목은 skip
- `ImportManifest`에 마지막 해시 저장

### 4-4. 시트별 parser 규칙

#### `스테이지`
- 표 기반이므로 row parser

#### `스테이지별 몬스터 배치`
- stage header + table parser
- `[No] 몬스터명 (정예)` 같은 문자열 파서 필요

#### `스테이지별 등장 몬스터`
- `1-1. 침묵의 경계` 같은 섹션 헤더 인식
- 이후 `No | 몬스터 명 | 타입 | 특징` 표를 한 섹션 단위로 읽음

#### `퀘슽`
- 자유서술형 섹션 parser
- 헤더/단계/키워드 기반 정규화

#### `문신시스템`
- 표보다 시스템 규칙 parser
- `부위 | 역할 | 문신 종류 | 기획 의도` 테이블 추출
- 빌드 예시를 preset으로 추출

#### `염주` + `오라`
- 공통 item id로 join
- `염주`는 item metadata
- `오라`는 runtime effect detail

#### `참`
- 기본 참 목록과 조합 레시피를 별도 섹션으로 분리

#### `접두사.접미사 시스템`
- Prefix, Suffix 섹션을 각각 읽음

#### `접사 확률`
- level weights table만 읽고, 오류 셀은 경고 처리

---

## 5. ID 규칙, 지역/스테이지/몬스터 네이밍 규칙

### 5-1. 공통 규칙

- 전부 소문자 snake_case
- 한글 표시는 별도 displayName 필드
- ID는 절대 번역하지 않음
- 시트 순서와 이름이 바뀌어도 ID는 유지

### 5-2. 지역 규칙

- `region_r1_muang_kham`
- `region_r2_pha_keo`
- `region_r3_phu_sawan`
- `region_r4_hoi_narok`

### 5-3. 스테이지 규칙

- `stage_r1_s01_silent_border`
- `stage_r1_s02_rotting_village`
- `stage_r1_s03_leech_swamp`

별도 필드:
- `legacyStageLabel = "1-1"`

### 5-4. 몬스터 규칙

- `monster_r1_s01_brown_monkey`
- `monster_r1_s02_village_zombie`
- `monster_r1_s03_swamp_predator_elite`

별도 필드:
- `legacyNo = 10`

### 5-5. 퀘스트 규칙

- `quest_r1_main_01_broken_bond`
- `quest_r1_side_kaing_blood_log`
- `quest_r1_repeat_01_greed_shards`

### 5-6. 시스템 규칙

- 문신: `tattoo_back_asura_manifestation`
- 염주: `bead_bun_361_practitioner_wood`
- 오라: `aura_bun_361_practitioner_wood`
- 부적: `bujeok_projectile_homing_392`
- 참: `takrut_tiger`
- 참 레시피: `takrut_recipe_three_tigers`
- 접두사: `affix_prefix_cruel`
- 접미사: `affix_suffix_of_blood`
- 접사 가중치 테이블: `affix_weights_tier_1`

### 5-7. 파일명 규칙

- SO asset은 readable 이름 허용
- JSON 파일명은 type 기준 고정

예시:
- `Assets/Data/Stages/Stage_R1_S01_SilentBorder.asset`
- `Assets/Resources/Data/Stages/stage_catalog.json`

---

## 6. 검증 규칙

### 6-1. 공통 무결성 검사

1. 중복 ID 금지
2. 빈 displayName 경고
3. 참조 대상 누락 금지
4. 지역/스테이지 인덱스 역전 금지
5. import 대상 시트 누락 시 실패

### 6-2. Stage / Monster 검사

1. `StageEncounterRecord.stageId`가 존재하는 `StageDefinitionRecord`를 가리켜야 함
2. `monsterIds`는 전부 `MonsterDefinitionRecord`에 존재해야 함
3. 같은 `legacyNo`가 같은 region 안에서 충돌하면 경고
4. 보스/준보스 encounter에 몬스터가 0개면 오류

### 6-3. Quest 검사

1. 퀘스트 step index 연속성 검사
2. `nextQuestStepId` 순환 참조 금지
3. `targetMonsterId`가 존재하지 않으면 오류
4. 메인 퀘스트가 없는 region은 경고

### 6-4. Tattoo / Karma / Takrut 검사

1. 문신 슬롯 중복 금지
2. 염주의 `auraId`가 실제 오라 정의와 연결돼야 함
3. 참 레시피가 존재하지 않는 참을 요구하면 오류
4. exact recipe인데 required count > max slot count면 오류

### 6-5. Affix 검사

1. prefix/suffix 이름 충돌 경고
2. minValue > maxValue 오류
3. 허용 장비 카테고리 비어 있으면 경고
4. weight 총합 0이면 오류
5. item tier별 weight 편차가 지나치면 밸런스 경고

### 6-6. 밸런스 검사

1. Region 1 초반 몬스터의 평균 hp/공격력 급증률 검사
2. 같은 tier 장비 대비 affix 기대값이 역전되는지 검사
3. 선업/악업/중립 염주의 평균 기대 파워가 한쪽으로 과하게 치우치면 경고
4. 동일 rarity 부적 간 평균 효율 차이가 과도하면 경고

검증 결과는:
- Console
- `Assets/json/sheets/validation_report.json`
- 선택적으로 `ScriptableObject` 리포트 asset

---

## 7. 샘플 JSON 또는 C# 데이터 모델

### 7-1. 샘플 C# DTO

```csharp
using System;
using System.Collections.Generic;

[Serializable]
public class StageDefinitionRecord
{
    public string stageId;
    public string regionId;
    public int regionIndex;
    public int stageIndex;
    public string displayNameKo;
    public string displayNameEn;
    public string theme;
    public string mapArchetype;
    public string gimmickSummary;
    public string completionNextStageId;
    public string legacyStageLabel;
}

[Serializable]
public class StageEncounterRecord
{
    public string encounterId;
    public string stageId;
    public List<string> monsterIds = new();
    public List<int> legacyMonsterNos = new();
    public List<string> roles = new();
    public string spawnNotes;
    public bool containsElite;
    public bool containsBoss;
}

[Serializable]
public class MonsterDefinitionRecord
{
    public string monsterId;
    public int legacyNo;
    public string regionId;
    public string stageId;
    public string displayNameKo;
    public string displayNameEn;
    public string monsterRole;
    public List<string> combatTags = new();
    public string summary;
    public string jsonDataId;
}
```

### 7-2. 샘플 normalized JSON

```json
{
  "stages": [
    {
      "stageId": "stage_r1_s01_silent_border",
      "regionId": "region_r1_muang_kham",
      "regionIndex": 1,
      "stageIndex": 1,
      "displayNameKo": "침묵의 경계",
      "displayNameEn": "Silent Border",
      "theme": "정글 입구",
      "mapArchetype": "Field",
      "gimmickSummary": "수풀이 우거져 시야가 가려짐",
      "completionNextStageId": "stage_r1_s02_rotting_village",
      "legacyStageLabel": "1-1"
    }
  ],
  "encounters": [
    {
      "encounterId": "enc_stage_r1_s01_main",
      "stageId": "stage_r1_s01_silent_border",
      "monsterIds": [
        "monster_r1_s01_brown_monkey",
        "monster_r1_s01_slingshot_monkey",
        "monster_r1_s01_baby_boar",
        "monster_r1_s01_spike_rat"
      ],
      "legacyMonsterNos": [1, 2, 6, 10],
      "roles": ["swarm", "ranged", "charger", "elite"],
      "spawnNotes": "입문 구간. 약하고 빠른 동물형 위주",
      "containsElite": true,
      "containsBoss": false
    }
  ]
}
```

### 7-3. 샘플 affix weight JSON

```json
{
  "tables": [
    {
      "tableId": "affix_weights_tier_1",
      "itemTier": 1,
      "affixLevel1Weight": 100.0,
      "affixLevel2Weight": 200.0,
      "affixLevel3Weight": 300.0,
      "affixLevel4Weight": 300.0,
      "affixLevel5Weight": 100.0
    },
    {
      "tableId": "affix_weights_tier_4",
      "itemTier": 4,
      "affixLevel1Weight": 6000.0,
      "affixLevel2Weight": 2500.0,
      "affixLevel3Weight": 1000.0,
      "affixLevel4Weight": 450.0,
      "affixLevel5Weight": 50.0
    }
  ]
}
```

### 7-4. 샘플 SO 매핑 원칙

- `StageDefinitionRecord` -> `StageDefinition` asset 1개
- `MonsterDefinitionRecord` -> `MonsterCatalogEntry` 1개
- `StageEncounterRecord` -> `StageDefinition.stageMonsters` + `objectPoints` + `spawnNotes`용 JSON mirror
- `KarmaBeadDefinitionRecord` -> `KarmaBeadDefinition` asset
- `KarmaAuraDefinitionRecord` -> `KarmaAuraDefinition` asset
- `AffixDefinitionRecord` -> `AffixDefinition` asset 또는 `AffixCatalog` entry

---

## 권장 구현 우선순위

1. `GoogleSheetImportSettings`
2. `WorkbookParser` + 시트별 parser
3. normalized JSON 출력
4. validation report
5. SO Catalog builder
6. runtime JSON builder
7. 재임포트 해시/manifest

---

## 현재 프로젝트 기준 최소 구현 범위

첫 스프린트에서는 아래만 해도 충분하다.

1. `스테이지`
2. `스테이지별 몬스터 배치`
3. `스테이지별 등장 몬스터`
4. `퀘슽`
5. `참`
6. `염주`
7. `오라`
8. `접두사.접미사 시스템`
9. `접사 확률`

`문신시스템`과 `부적`은 규칙 시트 성격이 강하므로 1차는 `SystemConfig + Definition skeleton`으로 가져오고, row-per-definition 시트가 생기면 확장하는 방식이 가장 안전하다.

