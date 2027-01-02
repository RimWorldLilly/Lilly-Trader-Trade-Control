# Lilly Trader Trade Control 개발 계획

## 계획서 관리

| 항목 | 값 |
|---|---|
| 계획 상태 | [~] 초기 구성 및 1차 구현 |
| 최종 갱신일 | 2027-01-02 |
| 모드 이름 | Lilly Trader Trade Control |
| GitHub 저장소 | https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control |
| PackageId | Lilly.TraderTradeControl |
| 기본 브랜치 | main |
| 대상 게임 | RimWorld 1.7 |
| 빌드 환경 | .NET SDK 10 |
| 현재 단계 | 프로젝트 골격 및 핵심 기능 1차 구현 |

상태: [ ] 미착수 · [~] 진행 중 · [?] 조사/결정 필요 · [x] 구현 및 필수 검증 완료 · [!] 차단

## 1. 목적 및 범위

상인 유형별 거래 허용 품목을 설정하고, 상인 재고 생성의 비정상적인 수량 및 int 오버플로우를 방어한다.

### 포함

- 내 상인 이름(기본 Lilly), 방문객, 캐러밴, 궤도, 정착지, 기타 상인 유형별 설정 적용 토글.
- 이 모드가 정의한 전용 `Lilly_OrbitalTrader`를 모드 옵션 및 개발자 메뉴에서 직접 호출.
- 전용 상인의 은화 최소/최대 재고를 Mod Settings에서 설정하고 전용 `StockGenerator_LillySilver`가 직접 생성. 최대 입력은 2,147,483,646이며 바닐라 생성기의 공유 countRange를 변경하지 않음.
- ThingDef 단위 상인 판매/구매 체크를 한 창의 두 열에서 편집.
- 모든 품목 구매 가능 옵션.
- Lilly Framework의 좌측 모드 목록 및 계층형 ThingCategoryDef 카테고리 트리.
- 검색 및 거래 방향별 선택됨/선택 안 됨 보기 필터.
- 현재 검색·모드·카테고리 결과 대상 판매/구매 일괄 허용/해제.
- 비스택 품목 ThingDef별 최대 생성 개수, 기본 5, 정수 입력.
- 가격 가치가 없는 품목에 대한 안전한 수량 계산.
- trader-side 자산 합산을 long으로 처리하고 음수/범위 초과 값을 int.MaxValue로 포화.
- 내 상인 이름과 일치하지 않는 미분류 기타 상인 엔티티 제거 옵션.

### 제외/별도 결정

- 선택된 판매 품목을 원래 StockGenerator가 생성하지 않는 상인에게 강제로 재고 추가하지 않는다.
- 모든 품목 구매 가능은 Tradeable.TraderWillTrade, TradeUtility.EverPlayerSellable 및 TradeUtility.PlayerSellableNow에 적용하며, 비신선 품목과 시체가 착용한 의류는 제외한다.
- 내 상인은 `ITrader.TraderName`과 `ownTraderName`이 대소문자 무시 완전 일치하는 `Own` 그룹이다. 기본 이름은 Lilly.
- 기타 상인 제거는 Own 이름 일치 대상을 보존하고, 방문객/캐러밴/궤도/정착지 이외의 미분류 ITrader를 지원되는 엔티티 수명주기에 따라 제거한다. 공통 수명주기가 없는 제3자 래퍼는 유지하되 거래 UI를 차단하지 않고 경고를 남긴다.
- GTG Trader Core는 구조 참고만 하며 바이너리나 코드 복사, 필수 의존성 추가를 하지 않는다.

## 2. 사용자 요구사항 및 수용 기준

| ID | 요구사항 | 수용 기준 | 상태 |
|---|---|---|---|
| REQ-01 | 상인 유형별 적용 토글 | 방문객/캐러밴/궤도/정착지/기타가 서로 독립적으로 켜지고 꺼짐 | [~] |
| REQ-02 | 상인 판매 품목 선택 | 선택 해제 품목은 trader goods/거래 가능 표시에서 제외 | [~] |
| REQ-03 | 상인 구매 품목 선택 | 선택한 ThingDef만 플레이어의 판매 후보로 등록 | [~] |
| REQ-04 | 모든 품목 구매 가능 | 상인 유형 토글과 개별 구매 필터보다 우선하며 TraderWillTrade/PlayerSellableNow에 반영, 선택 데이터는 보존 | [~] |
| REQ-05 | 비스택 품목 상한 | stackLimit <= 1인 ThingDef마다 기본 5개 제한, 0은 생성하지 않음 | [~] |
| REQ-06 | 무가치 품목 수량 | market value <= 0이고 countRange도 없으면 가격 나눗셈 없이 생성량 0 | [~] |
| REQ-07 | 자산 오버플로우 | trader-side 합산에 음수/범위 초과 결과가 노출되지 않고 int.MaxValue 처리 | [~] |
| REQ-08 | 기타 상인 제거 | 미분류 기타 ITrader를 지원되는 엔티티 수명주기로 물리 제거. 제거 불가능한 래퍼는 거래 목록을 유지하고 경고 | [~] |
| REQ-09 | 별도 품목 창 | 수백/수천 항목을 별도 창에서 스크롤·검색/관리 | [~] |
| REQ-10 | 단일 품목 행에 판매/구매 | 판매·구매 탭 분리 없이 각 ThingDef 행에 체크 열 2개 | [~] |
| REQ-11 | 일괄 체크 | 현재 표시 항목에 판매/구매 각각 허용 및 해제 가능 | [~] |
| REQ-12 | 선택 상태 검색 필터 | 전체/판매 선택/판매 미선택/구매 선택/구매 미선택 | [~] |
| REQ-13 | 비스택 상한 숫자 입력 | 슬라이더가 아닌 정수 필드, 기본값 5 | [~] |
| REQ-14 | 내 상인 식별 | TraderName 완전 일치(대소문자 무시), 기본값 Lilly, 독립 Own 설정 그룹 | [~] |
| REQ-15 | 기타 상인 물리 제거 | 미분류 ITrader 중 Own 이름 비일치 대상을 객체 종류별 제거 수명주기로 제거 | [~] |
| REQ-16 | 모드 전용 상인 호출 | 전용 Lilly_OrbitalTrader Def만 생성하며 Mod Settings와 DebugAction에서 같은 호출 로직 사용 | [~] |
| REQ-17 | 전용 상인 은화 재고 | 전용 StockGenerator_LillySilver가 설정된 최소/최대 수량을 직접 생성하고 스택/단위 수를 보고 | [~] |
| REQ-18 | 점검 도구 | 상인 분류/출처/제거 사유, 초과 재고 및 현재 거래 세션 양방향 항목 수를 로그로 점검 | [~] |
| REQ-19 | 동종 상인 다중 생성 | 같은 TraderKindDef의 Lilly 상인을 같은 맵에 여러 인스턴스로 호출 가능 | [~] |
| REQ-20 | 거래 목록 보존 | 제거 불가 제3자 래퍼의 거래 UI를 억제하지 않고, TradeDeal 구성 중 기존 재고를 변경하지 않음 | [~] |

## 3. 기술 조사 결과

### 바닐라 거래 API

- TraderKindDef.WillTrade(ThingDef): 해당 trader stock generator가 ThingDef를 취급하는지 판정.
- TradeDeal.AddAllTradeables(): ITrader.ColonyThingsWillingToBuy에서 플레이어측 판매 후보를 추가하고, ITrader.Goods에서 trader측 재고를 추가.
- TradeDeal.AddToTradeables(Thing, Transactor): Colony/Trader 쪽 Thing을 거래 목록으로 결합.
- TradeUtility.EverPlayerSellable(ThingDef): 기본 거래 가능성, market value 및 ThingCategory 검사.
- Tradeable.TraderWillTrade: 현재 TraderKindDef가 해당 ThingDef를 취급하는지 보여 주는 거래 행별 판정.
- TradeUtility.PlayerSellableNow(Thing): 실제 플레이어 물품을 거래 후보에 넣는 런타임 판정. 모든 품목 구매 가능은 ThingDef 기본 거래성/시장 가치 검사를 우회하고 비신선/시체 착용 의류 조건을 유지한다.
- Tradeable.CountHeldBy(Transactor): 여러 Thing.stackCount를 int로 더하는 경로.
- Tradeable.CountPostDealFor(Transactor): 거래 후 보유 수량을 int로 계산.
- ThingOwner.TotalStackCount / TotalStackCountOfDef: ThingOwner 안의 stackCount 합산.
- TradeShip.CountHeldOf 및 ChangeCountHeldOf: 선박의 개별 재고 보유량 및 변경.

근거: RimWorldLib Assembly-CSharp 소스 및 첨부 GTG Trader Core DLL 분석.

### GTG 구조 참고

GTG의 StockGenerator/ThingSetMaker 구조에서 카테고리·거래 태그·고정 Def 후보, 유효성 검사, 후보 캐시, 가중치 선택, 비스택 수량 방어를 조사했다. 이 저장소에서는 사용 목적에 필요한 수량 보호와 거래 필터만 독립 구현한다. GTG DLL은 배포물로 포함하지 않는다.

## 4. UI 설계

### 기본 Mod Settings

- 상단: 내 상인(TraderName 기본 Lilly), 방문객, 캐러밴, 궤도, 정착지, 기타 상인 적용 토글.
- 중단: 기타 상인 제거, 상인이 모든 품목 구매 가능.
- 호출 행: 모드 전용 Lilly_OrbitalTrader 호출 버튼과 거래 품목 관리 버튼.
- 숫자 입력: 비스택 품목 최대 생성 개수 (기본 5).
- 하단: 별도 거래 품목 관리 창 열기.
- 검색 목록 전체를 기본 Mod Settings 창에 넣지 않는다.

### 거래 품목 관리 창

- Lilly Framework `ModCategoryTreeDrawer`의 모드 / 카테고리 / 품목 3열 탐색을 사용한다. 모드와 카테고리 목록은 품목 목록 왼쪽에 둔다.
- 모드 열은 출처 모드별 항목 범위를 선택한다. 카테고리 열은 ThingCategoryDef의 부모/자식 계층으로 구성하고, 부모 선택 시 하위 카테고리 품목도 포함한다.
- 검색은 프레임워크 `DrawSearchOnly`를 사용해 검색 : 라벨을 입력란 왼쪽에 둔다.
- 보기 필터: 전체, 판매 선택됨, 판매 선택 안 됨, 구매 선택됨, 구매 선택 안 됨.
- 품목 행에는 상인 판매/상인 구매 체크박스 두 개를 유지한다. 모드 열은 좌측 탐색으로 이동하므로 품목 행에는 반복 표시하지 않는다.
- 명령 영역: 현재 검색·모드·카테고리·보기 필터로 표시된 항목의 판매 허용/해제, 구매 허용/해제.
- 검색/탐색/필터는 표시만 변경하고 ModSettings의 DefName 설정 데이터를 지우지 않는다.
- Framework 탐색 상태는 개별 Window의 인스턴스 상태로 유지한다. 카테고리 접기/펼치기는 현재 창에만 적용한다.
- Framework는 탐색 UI만 담당하며 거래 선택 데이터와 저장은 소비 모드가 소유한다.
- Framework 가상 스크롤 방식으로 보이는 행 중심 렌더링.

## 5. 구현 구조

| 파일 | 책임 |
|---|---|
| TraderTradeControlMod.cs | 모드 진입, Settings, Harmony 시작 |
| TraderTradeControlSettings.cs | 유형별 토글과 DefName 선택 예외 저장 |
| TraderTypeResolver.cs | Own 이름 우선 판별 및 ITrader 유형 판별 |
| OtherTraderRemoval.cs | 미분류 ITrader 월드 제거, 생성/추가 시점과 주기 재검사 |
| LillyTraderCaller.cs | 전용 Lilly TraderKindDef의 맵 조건 검사, 다중 TradeShip 생성/재고/도착 편지 및 개발자 호출 |
| Defs/TraderKindDefs/Lilly_OrbitalTrader.xml | 모드 소유 궤도 상인 종류, Silver 재고 및 Item category stock generator |
| TradeFilterManager.cs | 방향별 거래 허용 판단 |
| TradePatches.cs | TraderKindDef/TradeDeal/TradeUtility 패치 |
| TraderStockGuardPatches.cs | 무가치 수량 및 재고 생성/재생성 단계 비스택 상한 |
| OverflowGuardPatches.cs | trader-side 수량 합계 보호 |
| TraderSettingsWindow.cs | 기본 Mod Settings 레이아웃 |
| TradeItemsWindow.cs | 별도 대량 품목 UI |
| MyLog.cs | Verse.Log 기반 로깅 |

### 유형 판별 가정

- TraderName이 ownTraderName과 일치 → 내 상인(Own), 기본값 Lilly
- Pawn trader → 방문객
- Caravan → 캐러밴
- TradeShip → 궤도
- Settlement → 정착지
- 알 수 없는 ITrader 구현 → 기타

실제 게임 실행 및 타 모드 거래 UI에서 유형이 이 가정과 일치하는지 검증해야 한다.

## 6. 저장 데이터

- 유형별 관리 토글은 ModSettings bool로 저장.
- 판매 금지는 ThingDef.defName 리스트로 저장하며, 기본은 허용.
- 구매 허용/거부 예외는 ThingDef.defName 리스트로 저장. 예외가 없는 항목의 기본은 ThingDef.tradeability.PlayerCanSell().
- 모든 품목 구매 가능은 별도 bool이며, 개별 예외 목록을 삭제하지 않는다.
- 비스택 상한은 정수이며 기본값 5, 최소 0.
- 삭제되거나 모드가 제거한 DefName은 조회 시 무시하고 설정 저장 데이터는 안전하게 유지한다.

## 7. 작업 및 테스트 계획

| ID | 작업 | 상태 |
|---|---|---|
| TASK-01 | 저장소, README, AI_WORK_GUIDE, About, LICENSE, CHANGELOG 생성 | [x] |
| TASK-02 | Source csproj, Build.bat, .NET 10 CI 추가 | [x] |
| TASK-03 | ModSettings 및 거래 방향별 모델 | [~] |
| TASK-04 | 기본 옵션 및 별도 품목 UI | [~] |
| TASK-05 | TradeDeal/TradeUtility/TraderKindDef 거래 패치 | [~] |
| TASK-06 | 무가치 수량 및 비스택 재고 상한 | [~] |
| TASK-07 | long 기반 trader asset 합계 및 TradeShip 보호 | [~] |
| TASK-08 | 다른 모드 ITrader 분류 및 기타 상인 제거 동작 확정 | [?] |
| TASK-09 | .NET SDK 10 Release 컴파일 | [x] |
| TASK-10 | 새 세이브/기존 세이브/상인 유형별 게임 내 거래 테스트 | [ ] |
| TASK-11 | 대량 ThingDef UI 성능 및 작은 창 크기 테스트 | [ ] |
| TASK-12 | Lilly Framework 모드/카테고리 트리 연결 및 CI 참조 설정 | [x] |
| TASK-13 | 내 상인 이름 식별(기본 Lilly) 및 별도 설정 그룹 | [~] |
| TASK-14 | 미분류 기타 ITrader 실제 객체 제거와 주기 재검사 | [~] |
| TASK-15 | 모드 전용 Lilly_OrbitalTrader Def 및 모드 옵션/개발자 메뉴 호출 | [~] |
| TASK-16 | 전용 상인의 StockGenerator_LillySilver 추가 및 수량 설정 | [~] |
| TASK-17 | 은화 최소/최대 Mod Settings 및 int 상한 보호 | [~] |
| TASK-18 | 비스택 재고 최종 단계 상한 및 수동 적용 | [~] |
| TASK-19 | 상인/재고 진단 로그와 수동 기타 상인 정리 | [~] |

### 필수 테스트

- [ ] 각 상인 유형을 한 종류씩 활성/비활성해 다른 유형에 영향이 없는지 확인.
- [ ] 상인 판매와 상인 구매가 반대 방향으로 정확하게 적용되는지 확인.
- [ ] 모든 품목 구매 가능을 켜면 trader-group 토글과 무관하게 TraderWillTrade 및 PlayerSellableNow가 허용되는지 확인. 비신선 품목/시체 착용 의류는 제외되는지 확인.
- [ ] 모든 품목 구매 가능을 끈 뒤 상인 유형 토글 및 개별 구매 선택이 다시 적용되는지 확인.
- [ ] 시장 가치 0, 음수, 유효값과 countRange 유무를 조합해 재고 수량 검사.
- [ ] 타 모드가 추가하는 비스택 ThingDef가 StockGeneratorUtility 및 ThingSetMaker_TraderStock 단계에서 상한을 넘지 않는지 확인. TradeShip.GenerateThings 완료 후 생성 재고가 유지되는지 확인.
- [ ] 재고 점검 로그가 ThingDef, 수량, 출처 모드를 정확히 표시하는지 확인.
- [ ] 재고 상한 적용 버튼이 기존 TradeShip/Settlement 재고를 실제로 줄이는지 확인.
- [ ] trader-side CountHeldBy/CountPostDealFor/TradeShip count가 overflow 상황에서 음수가 아닌지 확인.
- [ ] Pawn, Caravan, TradeShip, Settlement 및 미분류 ITrader 유형 판별 테스트.
- [ ] 상인 점검 로그에 런타임 타입, TraderKindDef, 출처 모드, 분류 그룹 및 제거/보존 사유가 표시되는지 확인.
- [ ] 타 모드 TradeShip이 Orbital 그룹으로 보존되는 이유를 로그에서 확인하고 사용자 기대와 일치하는지 결정.
- [ ] ITrader.TraderName이 Lilly인 대상이 Own 그룹으로 분류되고 제거 대상에서 보호되는지 확인.
- [ ] 내 상인 이름 비교가 대소문자를 무시하고 완전 일치하는지 확인.
- [ ] 기타 ITrader인 WorldObject, PassingShip, Thing이 각 수명주기 API로 월드에서 제거되는지 확인.
- [ ] 방문객 Pawn, Caravan, TradeShip, Settlement는 기타 상인 제거 설정으로 삭제되지 않는지 확인.
- [ ] 기타 ITrader 제거를 켠 상태에서 저장 로드 및 제3자 상인 생성 시점에 정리되는지 확인.
- [ ] 제거 불가능한 제3자 래퍼 상인은 경고만 남기고 거래창 양쪽 목록이 표시되는지 확인.
- [ ] 활성 거래창에서 현재 거래 세션 점검 버튼이 trader Goods, player offers 및 각 필터 통과 개수를 정확히 기록하는지 확인.
- [ ] Pawn/Caravan 개인 소지품 건수가 NotMutable가 아닌 PersonalPawnOrCaravanSkipped로 분리되는지 확인.
- [ ] 옵션 버튼과 개발자 메뉴가 전용 Lilly_OrbitalTrader만 호출하고 바닐라/제3자 상인을 생성하지 않는지 확인.
- [ ] 전용 상인의 거래창 은화가 설정된 최소/최대 범위로 표시되고 int.MaxValue 입력이 차단되는지 확인.
- [ ] 동일 맵에 Lilly_OrbitalTrader가 이미 있어도 두 번째/세 번째 호출이 각각 별도 TradeShip으로 생성되는지 확인.
- [ ] 통신 단말기/무역 비콘이 없는 맵에서 호출이 안전하게 거부되는지 확인.
- [ ] 호출된 TradeShip이 Own 그룹으로 분류되고 기타 상인 제거 대상에서 보호되는지 확인.
- [ ] 사용자 지정 내 상인 이름이 생성된 TradeShip 이름과 Own 판별에 반영되는지 확인.
- [ ] 검색/거래 상태 필터/모드/카테고리/일괄 체크가 수백~수천 항목에서 반응하는지 확인.
- [ ] 부모 카테고리 선택 시 모든 하위 카테고리 품목이 표시되는지 확인.
- [ ] 카테고리 접기/펼치기, 검색 중 조상 경로 임시 표시, 검색 해제 후 접힘 상태 복원을 확인.
- [ ] 모드 및 카테고리 탐색 상태가 다른 품목 창 인스턴스와 섞이지 않는지 확인.
- [ ] 저장 후 재시작하고 DefName 선택 및 숫자 설정이 유지되는지 확인.
- [ ] GitHub Actions 빌드 및 생성 DLL 결과 확인.

## 8. 미해결 사항 및 위험

| ID | 내용 | 영향 | 다음 확인 |
|---|---|---|---|
| OPEN-01 | 일부 제3자 ITrader 구현이 Thing/WorldObject/PassingShip 이외의 래퍼일 수 있음 | 공통 엔티티 제거 수명주기가 없어 물리 제거 불가 | 거래 목록 제외 및 타입별 경고 처리; 실제 모드 사례가 나오면 전용 어댑터 조사 |
| OPEN-02 | Pawn/Caravan/TradeShip/Settlement의 TraderName 실제 문자열과 자체 모드 표시 이름이 다를 수 있음 | ownTraderName은 `TraderName` 완전 일치이므로 문자열이 다르면 Own으로 판별되지 않음 | 인게임 상인 대화창의 실제 표시 이름과 설정 필드 비교 |
| OPEN-03 | 모든 trader inventory 저장 경로의 합계 메서드 | 일부 제3자 상인 자산 계산은 별도 보호 필요 | 재현 로그와 스택 보유자 타입 확인 |
| OPEN-04 | 원래 StockGenerator가 생성하지 않는 판매 품목도 강제 생성해야 하는지 | 품목 허용과 신규 재고 주입은 서로 다른 기능 | 현재는 기존 generator의 재고만 제한 |

## 9. 결정 이력

| 날짜 | 결정 |
|---|---|
| 2026-12-30 | 판매/구매를 같은 품목 행의 두 체크 열로 관리하고 별도 창으로 분리 |
| 2026-12-30 | 모든 품목 구매 가능은 상인이 플레이어에게서 구매하는 방향 |
| 2026-12-30 | 비스택 ThingDef별 최대 생성 개수 기본값 5, 숫자 입력 |
| 2026-12-30 | 음수 trader asset aggregate는 오버플로우로 간주해 int.MaxValue로 처리 |
| 2026-12-30 | GTG Trader Core는 구조 참고만 하며 의존성 또는 바이너리 포함을 하지 않음 |

## 10. 현재 상태

- 품목 창은 Lilly Framework `ModCategoryTreeDrawer` 기반 모드 / 카테고리 / 품목 탐색으로 전환 완료. Framework 필수 의존성과 컴파일 참조를 추가했고, Windows/.NET SDK 10 Release 빌드 및 DLL 커밋까지 CI에서 성공 확인. [CI run 52712701291](https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52712701291).
- 상인 이름 설정(기본 Lilly), Own 그룹 우선 판별, 미분류 기타 ITrader 제거 코드와 WorldComponent 재검사 및 생성 진입점 Harmony 후킹을 추가함. 이번 변경의 CI 빌드는 대기 중이며, 실제 게임 동작은 미검증.

- 저장소 초기 문서/프로젝트/코드 골격 작성.
- 빌드: GitHub Actions Windows/.NET SDK 10 Release 빌드 성공. Framework 참조 DLL 체크아웃, 빌드 및 출력 검증 단계 성공 (run 52712701291).
- DLL: Assemblies/LillyTraderTradeControl.dll 생성 및 자동 커밋 확인 (commit 5379d761).
- 게임 로드: 미실행.
- 인게임 기능 테스트: 미실행.
- 게임 로드 및 인게임 UI·거래 기능 테스트는 미실행이며 별도 검증이 필요.
- 모드 전용 `Lilly_OrbitalTrader` 정의와 모드 옵션/개발자 메뉴 호출 기능을 추가했으며 Windows/.NET SDK 10 Release 빌드와 DLL 자동 커밋이 CI에서 성공함. [CI run 52714769673](https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52714769673).
- 전용 상인 Def에 Silver StockGenerator_SingleDef를 추가하고 Mod Settings에서 최소/최대 생성량을 조절하도록 수정함. 실제 게임 내 보유량 표시는 별도 검증 대상.
- 상인 점검/재고 점검 로그와 기타 상인 즉시 정리/상한 재적용 버튼을 추가함. CI 빌드와 실제 게임 내 검증은 별도 대상.
- 게임 내 상인 호출 및 거래 동작은 아직 테스트하지 않음.
- 다음 우선 작업: 전용 Lilly 상인 호출, Own 이름 분류와 미분류 상인 실제 제거를 인게임에서 검증하고, Framework 트리 UI·거래 방향·상인 유형·오버플로우·비스택 상한도 테스트.


## 2026-12-30 진단/재고 보강 빌드 결과

- Windows/.NET SDK 10 Release 컴파일 성공 및 `Assemblies/LillyTraderTradeControl.dll` 자동 커밋 성공.
- CI: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52722312338
- 생성 DLL 커밋: `8d5cf1833e9bd332178391e3098fca2aaf579caa`
- 실제 게임 내 상인 분류/삭제, Silver 범위, 비스택 초과 제거 동작은 아직 테스트 전.
- 상인 점검 로그에서 `TradeShip`이 `Orbital`로 표시되는 것은 현재 분류 정책상 정상이며, 기타 상인 제거 대상이 아니다.


## 2026-12-30 최종 진단 빌드

- CI Windows/.NET SDK 10 Release 컴파일 성공 및 DLL 자동 커밋 성공.
- CI run: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52722707793
- DLL commit: `c9a0c93f8b7c4d2fef3df1d70816d0a0a1e00443`
- 상인 진단 결과를 통해 모든 TradeShip이 현재 규칙상 Orbital 그룹으로 보존됨을 확인 가능. 따라서 타 모드 TradeShip을 제거하려는 경우 현재 '기타 상인 제거' 정책과는 다른 분류 기준이 필요하다.
- 실제 게임 내 상인 제거, 은화 생성량, 타 모드 비스택 재고 제한 및 수동 적용은 미검증.


## 2026-12-30 거래 목록/다중 상인 수정

- 기타 상인 제거를 거래 방향 전체를 차단하는 용도로 사용하지 않도록 변경. 지원되지 않는 제3자 래퍼는 자동 제거할 수 없으므로 거래 UI를 유지하고 경고를 남긴다.
- 거래창 생성 단계의 비스택 상한 적용은 기존 재고를 직접 제거할 수 있어 제거했다. 상한은 재고 생성 및 재생성 시점에만 적용.
- 동일 맵에 같은 Lilly_OrbitalTrader가 있어도 추가 호출 가능.
- 현재 거래 세션 점검 버튼을 추가해 ITrader.Goods, ITrader.ColonyThingsWillingToBuy와 각 거래 필터 통과 개수를 Player.log에 기록.
- Pawn/Caravan 개인 소지품은 비스택 재고 점검에서 별도 건수로 분리.
- 코드 컴파일/CI 및 인게임 거래 UI 동작 검증은 별도 확인 대상이며, 완료로 간주하지 않는다.


## 2026-12-30 Settlement 상인 유형 판별 오류 수정

- 세이브 로드의 WorldComponent.FinalizeInit에서 Settlement 상인을 정리할 때 `Settlement_TraderTracker.TraderKind`가 아직 초기화되지 않아 발생하던 NullReferenceException을 수정.
- `TraderTypeResolver`에서 Pawn과 Settlement를 TraderName/TraderKind 메타데이터 조회 전에 런타임 타입으로 분류한다. 나머지 상인은 기존 이름 기반 Own 판별을 유지한다.
- 전용 `Lilly_OrbitalTrader` DefName 검사는 TradeShip에 한해 수행해 Settlement의 TraderKind getter를 호출하지 않도록 보호.
- `OtherTraderRemovalUtility.TryRemove`도 최종 안전 경계에서 trader/entity 양쪽의 Pawn, Caravan, TradeShip, Settlement를 명시적으로 제외한다. 지원 가능 여부 진단에서도 이 유형들을 제거 가능으로 표시하지 않는다.
- 코드 및 문서 변경은 반영 대상이며, Windows CI 빌드 결과와 실제 게임의 기존 세이브 로드 검증은 별도로 확인해야 한다.


## 2026-12-30 실제 구매 경로/재고 회귀 확인

- GTG Trader Core DLL에서 확인한 `Patch_Tradeable_TraderWillTrade`와 `Patch_TradeUtility_PlayerSellable` 패치 경로를 RimWorld 1.7 코드에 독립 구현했다. 첨부 DLL의 Assembly-CSharp 참조는 1.6이므로 DLL/코드를 의존성으로 포함하지 않는다.
- 전용 Lilly 상인 재고는 생성 직후 추가로 파괴적 상한을 적용하지 않는다. 생성기 유틸리티와 TraderStock ThingSetMaker 단계 제한만 사용한다.
- 전용 상인 호출 로그에 StockGenerator 수, Goods 개수, Silver 총량과 생성 Def 목록을 남긴다.


## 2026-12-30 Mod Settings 초기화 안정화
- Harmony 전체 `PatchAll()` 호출에서 개별 Harmony patch class 적용으로 변경한다.
- 하나의 patch target이 누락되거나 시그니처가 달라 실패하더라도 나머지 패치와 `Mod Settings` 등록은 계속 진행한다.
- `TraderWillTrade` getter 및 `PlayerSellableNow(Thing)` 동적 대상은 `Prepare()`에서 존재 여부를 확인하고, 없으면 해당 패치만 경고 후 생략한다.
- CI 빌드 성공 여부 및 인게임 옵션 표시 복구는 별도 확인한다.


## 2026-12-30 거래 품목 보기 필터 UI 변경
- 기존 순환형 `보기: ...` 버튼을 라디오 버튼 5개로 변경한다.
- 선택지는 전체 항목, 판매 선택됨, 판매 선택 안 됨, 구매 선택됨, 구매 선택 안 됨이다.
- 보기 필터 변경은 목록 표시만 변경하며 ModSettings의 개별 품목 허용/거부 상태를 수정하지 않는다.
- 검색, 모드/카테고리 탐색 및 현재 표시 항목 대상 일괄 작업 동작을 유지한다.
- Windows/.NET SDK 10 CI 빌드와 DLL 자동 커밋을 확인한다.


## 2026-12-30 전용 판매 재고 및 UI 안정화
- Lilly_OrbitalTrader의 StockGenerator_Category 범위를 Items 단일 범주에서 Root 전체 ThingCategory 계층으로 변경한다.
- 판매 재고 성공 여부는 Silver를 제외한 실제 판매 품목 개수로 확인한다. 0개이면 출항/성공 처리하지 않고 Root/기존 Items의 Stockable 후보 수와 생성 Def 목록을 로그로 남긴다.
- 사용자 실행 버튼 기록과 진단 결과는 Player.log와 분리해 Config/LillyTraderTradeControl/ButtonActions.log에 저장한다.
- Mod Settings 메인창은 상인 유형 / 거래 및 재고의 2열 패널과 하단 진단 도구 영역으로 재배치한다.
- 대량 품목창은 Framework `showNavigationCounts: false`, 캐시된 visibleDefs 재사용 및 전체 보기의 선택 변경 목록 유지로 반복 계산을 줄인다.


## 2026-12-30 1.7 API 및 품목창 레이아웃 보정
- RimWorld 1.7 Tradeability enum에 없는 Stockable 사용을 금지한다. 상인이 판매할 수 있는 Def 진단은 Buyable 또는 All 값을 확인한다.
- 검색 및 표시 개수 행과 라디오 필터 행을 분리해 컨트롤이 겹치지 않게 한다.
- 품목창에서 개별 체크가 변경될 때 Framework 선택 키 캐시도 동기화한다.


## 2026-12-30 전용 Root 재고 생성기 독립화

- 바닐라 `StockGenerator_Category.GenerateThings`를 직접 사용하지 않고 모드 전용 `LillyTraderStockCacheWorldComponent`를 추가했다. 제3자 모드의 바닐라 카테고리 생성기 패치와 독립적으로 Root 하위 Def를 선택한다.
- 실제 1.7 기준 `Tradeability.TraderCanSell()` 및 `maxTechLevelGenerate`와 동일한 조건으로 후보를 만든다. ThingDef 중복을 방지하고 Silver는 Root 생성기에서 제외해 별도 SingleDef 생성기만 사용한다.
- 아이템 생성은 바닐라 `StockGeneratorUtility.TryMakeForStock`을 유지하고, 최종 `ThingSetMaker_TraderStock`가 수행하는 `PostGeneratedForTrader` 흐름을 유지한다.
- 생성 후보/선택/실제 Thing 수량/실패 Def 및 Trader Sells 설정 통과 개수를 ButtonActions.log에 기록한다.
- 빌드 성공과 실제 게임 거래창 표시 성공은 구분한다. 인게임에서 생성 및 표시를 확인해야 최종 검증 완료로 처리한다.


## 2026-12-30 Mod Settings 저장 및 라디오 위치 보강

- `TraderTradeControlMod.WriteSettings()`를 명시적으로 구현해 현재 ModSettings 객체가 활성 모드 인스턴스에 연결됐는지 확인하고, 숫자/문자열/목록 데이터를 정규화한 뒤 `ModSettings.Write()`로 직접 저장한다.
- 저장 예외는 숨기지 않고 Player.log에 기록한다.
- 거래 품목 관리 창의 개별 항목/일괄 변경 뒤 저장을 유지하고, 창의 `PostClose()`에서도 재저장해 닫기 전 마지막 상태를 플러시한다.
- 보기 필터 라디오 버튼 원형 표시를 텍스트 왼쪽으로 이동하고 텍스트 클릭도 같은 선택 동작을 수행하게 한다.
- CI 컴파일과 DLL 커밋은 인게임 저장/재시작 검증과 별개로 확인한다.


## 2026-12-30 상품 가치 기반 사전 재고 준비

- [x] 기존 Trader Sells 설정(deniedTraderSellDefs)을 전용 상인 상품 후보 필터로 재사용한다. 별도 상품 선택 목록은 만들지 않는다.
- [x] Silver와 분리된 상품 재고 시장 가치 최소/최대 설정을 추가한다. 기본값은 30,000~60,000이다.
- [x] 시장 가치가 0 이하인 후보와 실제 생성 후 가치가 0 이하인 Thing을 가치 합산에서 제외하고, 서로 다른 Def 수량을 별도 제한한다. 기본값은 5종이다.
- [x] 후보 스캔을 틱마다 분할하고, 이름/숫자 복사 데이터만 백그라운드에서 계획한다.
- [x] Thing 생성, PostGeneratedForTrader, ThingOwner 보관은 메인 스레드에서 나누어 실행한다.
- [x] 준비된 상품을 WorldComponent 소유의 저장 가능한 ThingOwner에 캐싱하고, 호출 시 TradeShip으로 이동한다.
- [x] 호출 경로에서 대량 상품 생성이나 후보 전수 스캔을 실행하지 않는다. 캐시가 준비되지 않았다면 상태를 알리고 호출을 거부한다.
- [ ] RimWorld 1.7 실제 게임에서 사전 준비 중 프레임 지연, 캐시 세이브/로드, 상품 가치 상한, 실제 거래창 표시를 검증한다.
- [ ] 여러 정착지 맵을 오가며 호출할 때 캐시 타일 재구성과 중복/누락이 없는지 검증한다.

코드 변경과 정적 검토는 반영 대상이지만, 인게임 성능 및 세이브/로드 검증은 실행하지 않았으므로 완료로 표시하지 않는다.


### 구현 빌드 확인

- Windows/.NET SDK 10 Release CI 빌드 성공: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52765966478
- 생성 DLL 자동 커밋: 64070897b69dc8dbee0991845d6634163d888801
- RimWorld 1.7 게임 내 프레임 지연, 상품 생성 결과, 캐시 세이브/로드 및 실제 거래창 표시 검증은 아직 수행하지 않음.

- [x] 스택형 품목의 ThingDef별 수량/스택 상한은 두지 않고 전체 재고 스택 상한(기본 500)은 고급 설정에서 변경할 수 있게 한다.
- [x] 후보 조사량/틱, 상품 Def 생성량/틱, 재시도 간격, 가치 초과 허용률, 무가치 상품 수량, 가격 가중치 및 기타 상인 정리 간격을 Mod Options에서 변경할 수 있게 한다.
- [x] 기존 판매 거부 목록을 스캔 시작 시 HashSet으로 복사해 후보 필터링 비용을 줄인다.
- [x] 캐시 인계가 부분 실패하면 잔여 캐시를 폐기하고 재생성해 부분 재고를 다음 호출에 재사용하지 않는다.

### TraderKindDef 거래 가능 판정 호환성 보완

- [x] RimWorld 1.7 `TraderKindDef.WillTrade(ThingDef)`가 `stockGenerators[].HandlesThingDef`를 통해 거래 허용 여부를 판정하는 것을 확인.
- [x] 전용 XML에 재고를 생성하지 않는 `StockGenerator_LillyRootCategory`를 유지해 Root 판매 가능 상품 Def를 등록하고, 실제 상품 생성은 사전 캐시에만 맡김.
- [ ] 인게임 거래창에서 캐시 상품이 모두 거래 가능 상태로 표시되는지 확인.


### 최종 빌드 상태

- Windows/.NET SDK 10 Release 빌드 성공 및 DLL 자동 커밋: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52766486236 (DLL commit 3ad14d1a972ee12cbee0304f5b69d1a377735cbe).
- TraderKindDef.WillTrade 호환성 등록용 StockGenerator 추가 후 Windows/.NET SDK 10 Release 빌드 성공 및 DLL 자동 커밋: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52766812782 (DLL commit 1856d804651af96c707c1f63937f353e0187a751).
- main 누적 커밋 수는 구현 커밋 후 About.xml modVersion을 다시 동기화한다.
- 인게임 성능, 실제 재고 가치/상품 분포, 세이브/로드 캐시 유지, 거래창 표시 검증은 아직 수행하지 않음.


## 2026-12-30 준비 완료 시 상인 자동 호출

- [x] 재고 준비 중 호출을 대기 요청으로 등록하고 버튼 핸들러는 즉시 반환.
- [x] WorldComponentTick에서 캐시 준비 완료를 감지해 지정된 정착지 TradeShip을 자동 생성하고 캐시 상품을 인계.
- [x] 자동 호출 요청은 실행 직전에 해제해 매 틱 중복 호출 방지.
- [x] README/AI_WORK_GUIDE/About/CHANGELOG에 대기 호출 동작을 문서화.
- [ ] 인게임에서 호출 대기 → 캐시 준비 완료 → TradeShip 생성 → 거래창 상품 전체 표시를 검증.

로그 분석: 23:20:33에 38스택의 준비 완료 기록이 있지만, 이후 제공된 구간에는 두 번째 호출 성공 기록이 없다. 23:31 호출은 준비 중으로 거부되었고, 23:32 준비 완료 이후 자동 호출이 없었던 것이 대기열 부재와 일치한다. 23:33 거래창의 6개 품목 기록은 준비 캐시 인계 성공을 의미하지 않는다.


### 진단 로그 보강

- [x] 시작 시 RimWorld Mod Settings 파일 경로/존재 여부 및 주요 로드 설정값 기록.
- [x] 저장 후 설정 파일 경로/크기와 주요 설정값 기록.
- [x] 전용 상인 호출 결과에 거래 허용/차단 품목 수를 추가해 생성 결과와 거래 필터 결과를 구분.


## 옵션창 숫자 설정 표시 복원

- [x] `Widgets.TextFieldNumeric`가 전달된 비어 있지 않은 buffer를 유지하고 설정값에서 다시 동기화하지 않는 1.7 동작 확인.
- [x] 숫자 입력 버퍼를 첫 옵션창 표시 시 로드된 `TraderTradeControlSettings` 값으로 초기화.
- [x] 내 상인 이름 버퍼도 같은 초기화 시점에 동기화.
- [ ] 실제 게임 재시작 후 숫자 필드에 저장값이 표시되는지 확인.


최종 메타데이터 동기화: 2026-12-31 은화·상품 재고 진단 및 로그 폴더 버튼을 추가하기 전 main 누적 커밋 수 68개, About.xml modVersion 1.2.68. 이후 작업은 새 빌드·DLL 자동 커밋·최종 버전 동기화를 별도로 기록한다.


## 2026-12-31 은화·상품 재고 생성 및 로그 접근 보강

- [x] 은화 생성에 모드 전용 StockGenerator_LillySilver를 사용해 공유 StockGenerator_SingleDef.countRange 런타임 수정을 제거.
- [x] 설정에서 선택한 은화 수량을 Silver.stackLimit 이하의 여러 Thing 스택으로 분할하고, 실제 생성 단위/스택과 설정 범위를 기록.
- [x] 상품 계획에서 단가가 남은 추정 가치 예산보다 높은 Def를 제외하고, 생성 가능한 후보 수만큼만 선택해 전 품목이 생성 후 폐기될 수 있는 기존 경로를 제거.
- [x] 상품별 생성 결과 0개, ThingDef 누락/거래 불가, 생성 예외와 전체 준비 실패 요약을 ButtonActions.log에 기록.
- [x] Mod Settings 진단 영역에 로그 폴더 열기 버튼을 추가.
- [ ] RimWorld 1.7 인게임에서 은화 설정 범위, 실제 TradeShip Silver 합계, 판매 상품 생성 및 거래창 표시를 확인.
- [ ] 로그 폴더 열기 버튼이 파일 탐색기에서 Config/LillyTraderTradeControl을 여는지 확인.

상품 계획은 ThingDef.BaseMarketValue를 기준으로 사전 예산을 배분하지만, 실제 Thing.MarketValue는 Stuff/품질/컴포넌트 등 생성 결과에 따라 달라질 수 있다. 따라서 최종 목표 가치와 실제 재고는 별도로 기록하며 인게임 검증이 필요.

- [빌드 이력] 구현 커밋 #69의 첫 CI에서 LillyTraderCaller.cs(168,69) CS1003이 발생했고, 성공 메시지 문자열의 불필요한 닫는 괄호를 후속 커밋 #70에서 수정. 재빌드 결과는 해당 CI를 기준으로 기록한다.

- [빌드 이력] 커밋 #70 CI에서 TraderActionLog.cs의 MessageTypeDefOf 네임스페이스 누락을 확인했고, 커밋 #71에서 RimWorld using을 추가.

- [빌드 완료] main commit #71의 Windows/.NET 10 Release 빌드 성공, 자동 DLL 커밋 #72: `e88a2e76d2e2740e1691d251a5e4a8d0e3fbeaf9`. CI run: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52932810382
- [메타데이터] 현재 main 누적 커밋 72개에서 이 동기화 커밋이 #73이므로 About.xml modVersion을 1.2.73으로 설정.
- [인게임 검증 대기] actual TradeShip Silver total, merchandise presence in Trade window, and Open Log Folder shell behavior were not verified in the game runtime.


## 2026-12-31 스택형 품목별 수량 상한 제거
- [x] 가치 기반 상품 계획에서 ThingDef별 최대 1,500개 및 최대 8스택 제한 제거.
- [x] 전체 재고 최대 500스택 제한은 유지하고, 남은 전체 스택 용량을 기준으로 StockGenerator 요청 수량을 제한해 초과 Thing의 대량 생성/폐기를 방지.
- [x] 비스택 품목의 기존 ThingDef별 설정 상한, 가치 없는 스택형 품목의 별도 5~30개 수량 범위, 총 시장 가치 목표 및 110% 상한 유지.
- [ ] 실제 인게임에서 저가 스택형 품목이 1,500개를 초과해 생성되는지, 전체 500스택 및 가치 목표 제한이 계속 적용되는지 확인.


## 2027-01-01 전용 상인 자동 방문 주기 및 유지 시간
- [x] 자동 방문 사용 여부(기본 OFF), 방문 간격(기본 15일), 새 전용 TradeShip 유지 시간(기본 2일)을 ModSettings 및 고급 옵션 창에 추가.
- [x] 다음 자동 방문 틱을 WorldComponent 세이브 데이터에 저장하고, 세이브/로드 후 일정 복원 및 설정 변경 시 재예약.
- [x] 통신 단말기/궤도 무역 비콘이 준비되지 않았거나 기존 Lilly 전용 TradeShip이 머무는 동안 자동 호출을 보류.
- [x] 전용 TradeShip의 ticksUntilDeparture에 유지 시간을 직접 적용해 타 모드/바닐라 TradeShip에는 영향을 주지 않음.
- [x] Windows/.NET SDK 10 Release CI 빌드 성공 및 DLL 자동 커밋 확인: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/52994941995 (DLL commit 47e9998c2cc7d83d0a46a12f7832c59970e04b4e).
- [ ] RimWorld 1.7 인게임에서 일정 저장/복원, 자동 호출, 유지 시간에 따른 실제 출항 동작 검증.

## 2026-12-31 하드코딩된 동작 수치 고급 설정화
- [x] 상품 종류 수, 전체 생성 스택 수, 틱당 후보 조사량/상품 생성량, 재시도 간격을 저장 가능한 ModSettings로 이동.
- [x] 시장가치 초과 허용률, 무가치 스택/비스택 상품 수량, 가격 가중치, 상품별 수량 변동률을 고급 설정에 노출.
- [x] 기타 상인 정리 주기를 숫자 설정으로 노출하고 기존 기본값을 유지.
- [x] 고급 설정값 변경 시 준비 중/준비 완료 상품 캐시를 즉시 무효화해 새 설정으로 다시 준비하도록 연결.
- [ ] 실제 게임에서 값 저장/로드, 설정 변경 후 캐시 재생성, 생성 처리량 및 전체 스택 상한을 검증.


## 2027-01-02 자동 방문 첫 호출 및 진단 로그 개선
- [x] 자동 방문 활성화 직후 첫 Lilly 전용 상인 호출을 즉시 시도하고, 이후부터 설정된 방문 간격을 적용.
- [x] 기존 세이브에서 이전 버전이 저장한 초기 15일 대기 상태를 최초 일정 초기화 필드로 판별해 즉시 호출 방식으로 마이그레이션.
- [x] 통신 단말기/궤도 무역 비콘/플레이어 정착지 맵 조건을 별도로 진단하고, 충족되지 않은 상태에서는 방문 기한을 유지해 조건 충족 시 다시 시도.
- [x] 이미 Lilly 전용 상인이 방문 중이면 중복 호출을 막고 이후 주기를 예약.
- [x] 자동 방문의 예약/호출 결과/보류 사유를 상태 변화 중심으로 기록하고, 동일한 보류 사유가 매 틱 반복 기록되지 않도록 제한.
- [x] 고급 설정에 자동 방문 진단 로그 ON/OFF를 추가. 자동 방문 로그 OFF 시 자동 호출 경로의 일반 진단 기록도 억제하며 수동 호출 로그는 유지.
- [x] CI 선행 검사에서 PowerShell 네이티브 명령 오류 승격을 비활성화하고 git merge-base의 정상 종료 코드 1을 직접 판정한 뒤 `$LASTEXITCODE`를 0으로 초기화.
- [x] Windows/.NET SDK 10 Release CI 빌드 성공 및 자동 DLL 커밋 확인: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control/actions/runs/53281140359 (DLL commit d18f5b252ee589aac796590ab8d96bf660ac8324).
- [ ] RimWorld 1.7 인게임에서 즉시 첫 호출, 조건 미충족 후 재시도, 설정 토글/세이브 로드 및 로그 ON/OFF 확인.
