# SAMSARA Narrative Cycle Design

이 문서는 SAMSARA의 1회차와 2회차 내러티브를 현재 Unity 프로젝트에서 구현 가능한 퀘스트/이벤트 구조로 변환한 설계안이다.

기준 소스:
- 공개 기획 시트 `스토리3`, `Sheet32`
- 현재 프로젝트의 `StageDefinition`, `StorySceneManager`, `FullscreenStorySceneManager`, `StorySceneRuntimeJsonDatabase`

기준 전제:
- 1회차는 `아수라 처치 -> 강제 리셋`으로 끝난다.
- 2회차는 동일 지역/동일 스테이지를 재사용하지만 의미, 대사, 시각, 시스템 개입 주체가 바뀐다.
- 최종 확장 목표는 `Mara`와 `윤회 관리자`를 별도의 계층으로 분리해 진엔딩과 엔드콘텐츠까지 연결하는 것이다.

주요 5인 캐릭터 축은 다음으로 고정한다.
- `아수라 검사`: 끝내기 충동, 분노, 책임을 대신 짊어지려는 파괴성
- `하누만`: 생존 집착, 도망친 자의 죄책감
- `가루다`: 방관과 책임 회피, 추락한 초월의 잔재
- `정령사`: 기억 보존 집착, 사라짐에 대한 공포
- `야차`: 의무 집착, 이미 무너진 질서를 지키려는 강박

---

## 1. 메인 스토리 비트 시트

### 1-1. 캐릭터 업보 / 대립 / 동행 동기

| 캐릭터 | 업보 | 대립 축 | 동행 동기 | 2회차 분신 주제 |
| --- | --- | --- | --- | --- |
| 아수라 검사 | 끝내면 해결된다고 믿는 분노 | 끝내기 vs 감당하기 | 자신의 기억과 선택의 진실을 확인 | 분노의 마지막 잔재 |
| 하누만 | 도망쳐 살아남은 죄책감 | 생존 vs 책임 | 다시 도망치지 않기 위해 | 생존 집착 |
| 가루다 | 내려오지 않고 방관한 죄 | 초월 흉내 vs 책임 인정 | 추락의 원인을 직면하기 위해 | 방관의 책임 회피 |
| 정령사 | 모든 것을 기록해 붙잡아 두려는 집착 | 보존 vs 놓아줌 | 사라지는 영혼들의 목소리를 증언하기 위해 | 기록 집착 |
| 야차 | 이미 끝난 수호를 계속하는 강박 | 의무 vs 현실 인식 | 무너진 약속의 의미를 확인하기 위해 | 의무 집착 |

### 1-2. 지역별 번뇌 축

| Region | 핵심 테마 | 불교 개념 | 1회차 의미 | 2회차 의미 |
| --- | --- | --- | --- | --- |
| Region 1 무앙 캄 | 부정, 왜곡된 일상, 탐욕 | `Tanha`, `Kamma` | 비극과 책임 회피의 시작 | 반복과 이미 본 비극 |
| Region 2 파 케오 | 보존이라는 폭력, 기억 산업화 | `Anicca` | 끝을 미루는 자비 | 시스템화된 반복 |
| Region 3 푸 사완 | 초월의 착각, 권력화된 깨달음 | 교만, `Avidya` | 신성의 실패 | 권력 구조의 잔존 |
| Region 4 호이 나록 | 직면, 분노, 선택의 결과 | `Narak`, `Dosa` | 끝내기의 유혹 | 끝을 허락받지 못한 상태 |

### 1-3. 1회차 메인 비트

1. `Cycle 1 Opening`
- 플레이어는 기억 결손 상태로 `무앙 캄`에 진입한다.
- 세계는 아직 “망가졌지만 끝나지 않은 상태”로 보인다.

2. `Region 1`
- 인간의 탐욕과 부정이 좀비화된 일상으로 드러난다.
- 하누만의 죄책감과 정령사의 불안이 처음 표면화된다.
- 황금 불상은 “구원을 원했다”는 말로 왜곡된 자비의 출발점을 제시한다.

3. `Region 2`
- 죽음과 기억이 관리 가능한 자원처럼 다뤄진다.
- 정령사는 보존 욕망에 흔들리고, 아수라 검사는 파괴를 정당화하기 시작한다.
- 낭 매는 “기억하게 해주고 싶었다”는 명분으로 마라 사상의 중간 형태를 보여준다.

4. `Region 3`
- 초월과 깨달음이 권력으로 변질된 구조가 드러난다.
- 가루다의 방관 서사와 야차의 수호 논리가 충돌한다.
- 아수라 검사는 “끝내야 한다”는 논리에 점점 가까워진다.

5. `Region 4`
- 도망친 선택들이 모여 지옥이 되었다는 진실이 드러난다.
- 플레이어는 자신의 방식이 아수라와 가까워지고 있음을 본다.
- 아수라는 “선택하지 못하는 자들을 위해 내가 끝을 선택해 주었다”는 논리를 제시한다.

6. `Cycle 1 Finale`
- 아수라 처치.
- 지옥은 멈추지만 사라지지 않는다.
- 마지막 대사: `“끝냈다고 생각하지 마라. 마라는… 아직 웃고 있다.”`
- 강제 리셋 진입.

### 1-4. 2회차 메인 비트

1. `Cycle 2 Reset`
- 1회차 엔딩 장면이 반복되다가 멈춘다.
- 마라의 첫 음성이 개입한다.
- 플레이어는 다시 `무앙 캄` 입구에 서 있지만, 세계는 더 답답하고 더 많이 겹쳐져 있다.

2. `Cycle 2 Traversal`
- 동일 사건 반복.
- 그러나 NPC는 `“또 왔네.”`, `“이번엔 더 빨리네.”` 같은 메타성 반응을 보인다.
- Mara는 직접 공격하지 않고 보상, 편의, 포기 유도 팝업 같은 “유혹형 시스템 개입”을 한다.

3. `Cycle 2 Revelation`
- 플레이어는 1회차에서 해결하지 못한 감정이 `Kamma Shade`로 남았음을 알게 된다.
- 이 분신들은 “파티원 그 자체”가 아니라, 플레이어가 놓지 못한 집착의 형상이다.

4. `Cycle 2 Final Route`
- 아수라는 완전한 보스가 아니라 잔재로 재전한다.
- 이후 진짜 최종 적은 Mara.
- 마지막은 `윤회 유지` 또는 `윤회 단절`의 선택으로 수렴한다.

5. `True End Split`
- `윤회 유지`: 세계는 유지되지만 고통도 유지된다.
- `윤회 단절`: Mara 소멸, 사이 신 붕괴, 시스템적 반복 종료.

---

## 2. 지역별 진입 / 중간 / 클라이맥스 이벤트

### Region 1. 무앙 캄

`Entry`
- `BeforeStageStart`: 무앙 캄 폐허 소개, 정글과 폐사원, 기도 깃발.
- `OnNpcInteract`: 정령사 첫 경고, 하누만의 불편한 침묵.

`Mid`
- `1-2`: 좀비가 공격보다 일상을 반복하는 장면으로 윤리적 혼란 제공.
- `1-3`: 하누만이 “난 여기서 도망쳤다”를 암시.
- `1-5`: 죽은 승려가 기도를 반복하는 사원, 마라 사상의 원형 노출.

`Climax`
- `1-7`: 황금 불상 보스.
- 클리어 후 “구원은 실패했지만 끝은 시작된다”를 남기고 다음 리전으로 진행.

`Cycle 2 Delta`
- 좀비, 승려, 생존자 반복 행동이 더 정교하고 더 비인간적으로 보인다.
- NPC는 이미 한 번 본 사람처럼 말한다.

### Region 2. 파 케오

`Entry`
- 수정 절벽과 보존 시스템 소개.
- 정령과 인간의 경계가 이미 무너져 있음.

`Mid`
- `2-3`: 수정 회랑에서 타인의 기억이 섞여 보임.
- `2-4`: 업의 정제소에서 “업은 정화될 수 있다. 비용만 치르면.” 기록 노출.
- `2-5`: 살아 있는 고치로 “보존이라는 폭력”을 체험.

`Climax`
- `2-7`: 낭 매 보스.
- “나는 모두를 기억하게 해주고 싶었다”라는 명분을 제시.
- 클리어 후 정령사 대사: `“보존은 끝났어. 이제… 떠날 수 있어.”`

`Cycle 2 Delta`
- 수정은 기억이 아니라 시스템 로그처럼 보인다.
- 저장, 복원, 반복의 UI적 감각을 강하게 준다.

### Region 3. 푸 사완

`Entry`
- 하늘의 문과 “인간은 여기서 멈춘다”는 선언.
- 가루다가 첫 본격 대사를 통해 위선적 초월을 비판.

`Mid`
- `3-2`: 안개 숲에서 확신이 진실을 대체하는 구조 체험.
- `3-5`: 심판의 전당에서 플레이어의 과거 선택이 “죄목”으로 호명됨.
- `3-6`: 가루다가 자기 종족의 실패를 인정하는 구간.

`Climax`
- `3-7`: 거짓 신 보스.
- 처치 후 야차 수호자가 등장하고 동행 당위성이 완성됨.

`Cycle 2 Delta`
- 추락한 천상 구조가 더 노골적인 행정/권력 장치처럼 보인다.
- 승려/수행자 대사는 “가르침”보다 “유지”에 집착한다.

### Region 4. 호이 나록

`Entry`
- “지옥은 아래에 있지 않다. 버려진 선택이 쌓이면 그곳이 곧 지옥이다.”
- 플레이어는 적의 땅이 아니라 도망친 선택의 퇴적층에 들어왔음을 이해한다.

`Mid`
- `4-3`: 하누만의 죄책감이 물리화된다.
- `4-4`: 강한 힘을 주는 대신 대가를 치르는 구조로 아수라 논리를 체험.
- `4-5`: 정령사는 “기억을 잃으면 사라져”라고 말하며 존재 상실 공포를 드러낸다.

`Climax`
- `4-7`: 아수라 보스전.
- “책임을 질 수 없다면, 끝내는 게 자비다.”
- 처치 후 1회차 종료, 강제 리셋.

`Cycle 2 Delta`
- 같은 구간이지만 이미 한 번 결론을 낸 플레이어에게 “더 쉬운 선택”을 권한다.
- Mara는 공격이 아니라 유혹으로 개입한다.

### Cycle 2 Final. Mara

`Entry`
- 아수라 잔재 재전.

`Mid`
- 5인의 `Kamma Shade` 전투.
- 적을 죽이는 게 아니라 집착을 인정하고 내려놓는 전투.

`Climax`
- Mara 본체전.
- HP가 낮아질수록 공격보다 포기 유도와 회복 기회가 늘어난다.
- 마지막 선택: `윤회 유지` / `윤회 단절`

---

## 3. NPC 대사 상태 분기 규칙

### 3-1. 평가 우선순위

NPC 대사는 아래 우선순위로 평가한다.

1. `Emergency/System Override`
- Mara 개입
- 윤회 오류
- 강제 경고

2. `Cycle-Specific Variant`
- 1회차
- 2회차
- 진엔딩 이후

3. `Quest State Variant`
- 퀘스트 미수락
- 진행 중
- 완료 직전
- 완료 후

4. `Companion / Karma Variant`
- 특정 동료 합류 여부
- 특정 캐릭터 업보 인정 여부

5. `Stage Progress Variant`
- 해당 스테이지 보스 처치 전/후
- 리전 클리어 전/후

6. `Ambient Fallback`
- 일반 배경 대사

### 3-2. 권장 데이터 구조

`NpcDialogueSet`
- `npcId`
- `defaultEntries`
- `cycleEntries`
- `questEntries`
- `flaggedEntries`
- `ambientBarks`

`NpcDialogueEntry`
- `entryId`
- `priority`
- `requiredFlags`
- `blockedFlags`
- `requiredCycleMin`
- `requiredCycleMax`
- `requiredQuestStates`
- `requiredRegionState`
- `speakerOverride`
- `bodyText`
- `storySceneJsonKey`

### 3-3. 2회차 전용 분기 규칙

반드시 필요한 2회차 규칙:
- `meta.current_cycle >= 2` 이면 기본 인사말 교체 가능
- `npc.memory_residue_enabled == true` 이면 동일 NPC가 “이미 본 사람”처럼 반응
- `meta.mara_revealed == true` 이후 일부 NPC는 말이 끊기거나 문장 끝이 반복됨
- `meta.mara_offer_taken_count > 0` 이면 NPC가 플레이어의 나태함을 감지
- `flag.region_x_truth_seen == true` 이면 배경 대사에서 해석이 바뀜

예시:
- 1회차: `“조심해. 저 사원은 이상해.”`
- 2회차: `“또 사원으로 가는 거야? 지난번이랑 다를 거라 믿어?”`

### 3-4. Unity 구현 메모

현재 구조에 맞는 최소 구현:
- `StageStoryScene.storySceneId`를 JSON 키로 유지
- `StorySceneRuntimeJsonDatabase`에 `cycle_1`, `cycle_2` 패치 레이어 추가
- `NpcDefinition`에는 최소한 `npcId`, `displayName`, portrait 유지
- `NarrativeStateRuntime`가 현재 flags를 평가해 `storySceneId`를 다른 key로 매핑

---

## 4. 퀘스트 상태 머신 설계

### 4-1. 메인 상태

```mermaid
stateDiagram-v2
    [*] --> Hidden
    Hidden --> Available: "unlock 조건 충족"
    Available --> Accepted: "수락"
    Accepted --> InProgress: "첫 목표 시작"
    InProgress --> AwaitingTurnIn: "목표 충족"
    AwaitingTurnIn --> Completed: "보고 완료"
    Completed --> CycleEchoAvailable: "2회차 변형 퀘스트 열림"
    InProgress --> Failed: "실패 조건 충족"
    Failed --> Available: "재도전 가능"
```

### 4-2. 퀘스트 타입

- `Main`
- `Companion`
- `RegionTruth`
- `Repeatable`
- `CycleEcho`
- `SystemAnomaly`

### 4-3. 권장 Step 타입

`QuestStepType`
- `TalkToNpc`
- `ReachStage`
- `ReachCell`
- `DefeatBoss`
- `DefeatEnemyCount`
- `CollectItem`
- `InspectObject`
- `WitnessStoryScene`
- `MakeChoice`
- `SurviveEvent`
- `ResolveShade`

### 4-4. 1회차 / 2회차 퀘스트 구조

1회차 메인 라인:
- 지역 진입
- 진실 단서 획득
- 지역 보스 처치
- 캐릭터 업보 단서 획득
- 다음 지역 진입 조건 해금

2회차 메인 라인:
- 같은 리전 재진입
- 기억 잔재 감지
- NPC 변화 목격
- Mara 개입 이벤트 경험
- Shade 해결
- Mara 최종 선택 진입

Companion 퀘스트는 전부 `CycleEcho`로 확장 가능해야 한다.

예시:
- `quest_hanuman_r1_confession`
- 1회차: 하누만의 도망 고백
- 2회차: 하누만의 분신을 마주하고 “도망과 생존의 차이”를 인정

### 4-5. 현재 프로젝트에 맞는 트리거 연결

현재 `StageStoryTriggerType`:
- `BeforeStageStart`
- `OnSavePointEnter`
- `OnReachCell`
- `OnNpcInteract`

내러티브 퀘스트를 위해 추가 권장:
- `OnBossDefeated`
- `OnQuestAdvanced`
- `OnRegionCleared`
- `OnCycleStarted`
- `OnChoiceCommitted`

---

## 5. 세이브 플래그와 회차 플래그 설계

### 5-1. 저장 계층 분리

`RunSave`
- 현재 진행 퀘스트
- 현재 스테이지별 임시 연출 소비 상태
- 현재 NPC 방문 상태
- 현재 리전 내 일회성 이벤트

`MetaSave`
- 회차 수
- 메인 스토리 진행도
- 아수라 처치 여부
- Mara 해금 여부
- 동료별 업보 인정 여부
- 진엔딩 해금 여부

### 5-2. 필수 메타 플래그

- `meta.current_cycle`
- `meta.cycle_1_cleared`
- `meta.asura_defeated_once`
- `meta.forced_reset_completed`
- `meta.cycle_2_unlocked`
- `meta.mara_revealed`
- `meta.true_end_unlocked`
- `meta.true_end_completed`

### 5-3. 리전 플래그

- `region.r1_entered`
- `region.r1_truth_seen`
- `region.r1_boss_cleared`
- `region.r2_entered`
- `region.r2_truth_seen`
- `region.r2_boss_cleared`
- `region.r3_entered`
- `region.r3_truth_seen`
- `region.r3_boss_cleared`
- `region.r4_entered`
- `region.r4_truth_seen`
- `region.r4_boss_cleared`

### 5-4. 동료 플래그

- `comp.hanuman_joined`
- `comp.garuda_joined`
- `comp.spiritist_joined`
- `comp.yaksha_joined`

- `comp.hanuman_karma_acknowledged`
- `comp.garuda_karma_acknowledged`
- `comp.spiritist_karma_acknowledged`
- `comp.yaksha_karma_acknowledged`
- `comp.protagonist_karma_acknowledged`

### 5-5. 2회차 전용 플래그

- `cycle2.memory_residue_seen_r1`
- `cycle2.memory_residue_seen_r2`
- `cycle2.memory_residue_seen_r3`
- `cycle2.memory_residue_seen_r4`
- `cycle2.npc_repeat_reaction_seen`
- `cycle2.mara_offer_seen`
- `cycle2.mara_offer_taken_count`
- `cycle2.shade_hanuman_resolved`
- `cycle2.shade_garuda_resolved`
- `cycle2.shade_spiritist_resolved`
- `cycle2.shade_yaksha_resolved`
- `cycle2.shade_protagonist_resolved`

### 5-6. 루프 리셋 규칙

1. 아수라 처치
2. `meta.asura_defeated_once = true`
3. `meta.current_cycle = 2`
4. `RunSave` 초기화
5. `MetaSave` 유지
6. `forced_reset_completed = true`
7. `Cycle 2 Start` 전용 인트로 호출

---

## 6. 1회차와 2회차에서 재사용 가능한 씬 / 연출 구조

### 6-1. 씬 재사용 원칙

- 지역 씬은 분리하지 않는다.
- 동일 `StageDefinition`을 재사용한다.
- 회차 차이는 `NarrativeStateRuntime + VisualOverrideProfile + StoryScene JSON Patch`로 처리한다.

### 6-2. 현재 코드 기준 재사용 포인트

사용 가능:
- `StageDefinition.storyScenes`
- `StorySceneManager`
- `FullscreenStorySceneManager`
- `StorySceneRuntimeJsonDatabase`
- `NpcCatalog`

권장 추가:
- `NarrativeStateRuntime`
- `CycleVisualOverrideProfile`
- `StageNarrativePatchDefinition`
- `NpcDialogueCatalog`
- `QuestRuntime`

### 6-3. 회차별 연출 분리 방법

1. `BeforeStageStart`
- 1회차: 지역 소개
- 2회차: 같은 장면이지만 문장/톤/시각 필터만 변경

2. `OnReachCell`
- 1회차: 진실 단서
- 2회차: 기억 잔재 또는 glitch 단서

3. `OnNpcInteract`
- 1회차: 정보 제공
- 2회차: 인식 오류, 반복 대사, Mara의 간섭

4. `OnSavePointEnter`
- 1회차: 안도
- 2회차: 저장조차 반복의 일부처럼 느껴지게 구성

### 6-4. 2회차 글로벌 시각 규칙

- 색감 desaturate
- 사이 신 밀도 증가
- 연꽃 문양 시듦
- UI 실선 겹침
- 배경 오디오에 미세한 이중 음성
- 저장 포인트 주변에 같은 흔적이 반복 배치

이 변경은 씬 복제가 아니라 `CycleVisualOverrideProfile` 하나로 처리하는 게 안전하다.

---

## 7. 컷신 없이도 전달 가능한 환경 스토리텔링 규칙

### 7-1. 기본 원칙

- 스토리는 설명보다 배치와 반복으로 보여준다.
- 같은 오브젝트도 회차에 따라 의미가 바뀌어야 한다.
- 플레이어는 “본 적 있는 풍경인데 느낌이 다르다”를 체감해야 한다.

### 7-2. 오브젝트 배치 규칙

- `기도 깃발`, `공물`, `사이 신`, `연꽃`, `금빛 덩굴`, `수정 고치`, `무너진 경전`, `가면 없는 불상`을 핵심 상징으로 고정한다.
- 1회차는 상징이 원인처럼 보이게 한다.
- 2회차는 같은 상징이 결과 또는 반복 흔적으로 보이게 한다.

### 7-3. 적 배치 규칙

- 적이 단순히 공격하지 않고 “행동 반복”을 보여야 한다.
- Region 1 좀비는 일상을 반복한다.
- Region 2 고치는 아직 살아 있음을 들려준다.
- Region 3 적은 죄목과 판단을 외친다.
- Region 4 영혼은 자기 정당화를 반복한다.

### 7-4. 텍스트 단서 규칙

- 긴 설명문 대신 짧은 기록 1문장으로 정리한다.
- 각 리전은 반드시 `경전`, `공식 기록`, `개인 독백`, `왜곡된 교훈` 4종 단서를 섞는다.

예시:
- `경전`: 이상적 진리
- `공식 기록`: 제도화된 왜곡
- `개인 독백`: 업보의 감정
- `왜곡된 교훈`: Mara적 유혹

### 7-5. 회차 반영 규칙

- 2회차에서는 같은 단서가 문장 하나만 바뀌어도 된다.
- 핵심은 신규 볼륨보다 “의미 반전”이다.

예시:
- 1회차: `“우리는 자비를 선택했다.”`
- 2회차: `“우리는 자비라는 이름으로 끝을 미뤘다.”`

### 7-6. 시스템 연출 규칙

- Mara는 보스전 이전부터 UI와 보상 구조로 이야기해야 한다.
- 강한 보상, 쉬운 우회, 포기 유도, 휴식 제안은 모두 Mara의 언어다.
- 즉, 시스템의 편의가 곧 내러티브가 되도록 설계한다.

---

## 구현 권장 순서

1. `NarrativeStateRuntime` 설계
2. `MetaSave / RunSave` 플래그 분리
3. `QuestDefinition / QuestRuntime` 도입
4. `NpcDialogueCatalog`와 cycle-aware dialogue resolver 추가
5. `StageStoryScene` 확장 트리거 추가
6. `StorySceneRuntimeJsonDatabase`에 cycle patch 지원
7. `CycleVisualOverrideProfile` 적용

---

## 최종 권고

- 1회차는 “끝내기”의 유혹이 설득력 있게 느껴져야 한다.
- 2회차는 “같은 길이지만 더 편해 보이는 선택이 함정”이라는 감각을 줘야 한다.
- Mara는 마지막에만 등장하는 보스가 아니라, 2회차 전체에 퍼지는 시스템 철학으로 구현해야 한다.
- 따라서 내러티브 구현의 핵심은 새 컷신 추가보다 `플래그`, `반복`, `의미 반전`, `시스템 UI 개입`이다.
