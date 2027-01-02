# AI_WORK_GUIDE — Lilly Trader Trade Control

## 프로젝트 기준

- RimWorld 1.7 전용 C# 모드.
- 저장소: https://github.com/RimWorldLilly/Lilly-Trader-Trade-Control
- 기본 브랜치: main. 별도 요청이 없는 한 새 브랜치를 만들지 않고 main에 직접 반영한다.
- 프로젝트: Source/LillyTraderTradeControl.csproj
- FrameworkPath 기본값: `$(GameRoot)\Mods\Lilly-Framework\Assemblies\Lilly.Framework.dll`; CI는 Framework 저장소에서 공개 DLL을 checkout해 참조
- AssemblyName: LillyTraderTradeControl
- RootNamespace: Lilly.TraderTradeControl
- PackageId: Lilly.TraderTradeControl
- Harmony ID: Lilly.TraderTradeControl
- Harmony 초기화: `TraderTradeControlMod`가 패치 클래스를 개별 적용하고 실패를 클래스 단위로 격리한다. 특정 API 대상이 없는 경우 해당 패치만 건너뛰며 Mod Settings 생성자/메뉴를 중단시키지 않는다. 동적 `TargetMethod()` 패치는 `Prepare()`에서 대상 존재를 검사하고, 누락 시 경고 로그를 남긴다.
- 프레임워크 UI: `Lilly.Framework.dll`의 `Lilly.Framework.UI.ModCategoryTreeDrawer` 사용
- 필수 의존성: Harmony 3.0 (brrainz.harmony), Lilly Framework (Lilly.Framework)
- 라이선스: 자체 작성 코드 GPL-3.0-only. GTG Trader Core는 참고만 했으며 해당 바이너리/코드를 저장소에 포함하지 않는다.

## 핵심 설계

- 상인 종류별 관리 토글: 내 상인, 방문객 Pawn, Caravan, TradeShip(궤도), Settlement, 기타 ITrader.
- 내 상인은 ModSettings의 `ownTraderName`(기본값 `Lilly`)과 `ITrader.TraderName`의 대소문자 무시 완전 일치로 분류한다. 이 모드 전용 `Lilly_OrbitalTrader` Def는 이름 설정과 별도로 TradeShip의 DefName으로도 Own 그룹임을 판별한다. Pawn은 Visitor로, Settlement는 TraderName/TraderKind 메타데이터 조회 전에 Settlement 그룹으로 먼저 분류한다. 나머지 상인은 이름 기반 Own 판별 후 런타임 유형을 확인한다.
- 모드 전용 궤도 상인 호출은 `LillyTraderCaller`와 XML `Lilly_OrbitalTrader` TraderKindDef를 사용한다. 바닐라/다른 모드 TraderKindDef를 무작위로 선택하지 않는다. Mod Settings 버튼과 LudeonTK DebugAction은 같은 호출 메서드를 사용한다.
- 자동 방문은 기본 OFF이며, 활성화하면 첫 호출을 즉시 시도하고 이후 고급 설정의 방문 간격(기본 15일)을 적용한다. 유지 시간(기본 2일)은 생성한 전용 TradeShip의 `ticksUntilDeparture`에만 적용하고 다른 TradeShip에는 적용하지 않는다. 통신 단말기/비콘이 준비되지 않으면 방문 기한을 유지하고 조건이 충족될 때까지 다시 검사한다. 기존 Lilly 전용 상인이 방문 중이면 중복 호출하지 않고 다음 주기를 예약한다. 첫 방문 즉시 예약 상태와 호출 보류 사유/결과는 `logAutomaticTraderVisits` 설정으로 기록을 제어하며, 같은 보류 사유는 상태가 바뀔 때까지 반복 기록하지 않는다. 다음 방문 틱과 최초 일정 초기화 여부는 WorldComponent 세이브 데이터에 저장한다.
- 모드 옵션 메인창은 상인 유형 / 거래 및 재고의 2열 패널로 구성하고, 진단 도구는 하단 별도 영역에 둔다.
- 거래 품목 창은 단일 목록이며 ThingDef마다 상인 판매와 상인 구매를 두 열로 편집한다.
- 판매/구매는 서로 다른 방향이다. 상인 판매는 trader stock 쪽을 제한하고, 상인 구매는 플레이어 쪽의 판매 가능 목록을 제한한다.
- 모든 품목 구매 가능은 상인 유형 토글보다 우선하며 Tradeable.TraderWillTrade, TradeUtility.EverPlayerSellable, TradeUtility.PlayerSellableNow의 실제 거래 경로에 적용한다. 신선하지 않은 품목과 시체가 착용한 의류는 계속 제외한다.
- 기타 상인 제거는 이름이 Own으로 일치하지 않고 방문객/캐러밴/궤도/정착지에 해당하지 않는 미분류 ITrader만 대상으로 한다. 물리 제거 함수는 trader/entity 양쪽의 Pawn, Caravan, TradeShip, Settlement를 마지막 단계에서 재검사해 삭제 경로를 차단한다.
- 구매 목록의 기본 선택 상태는 vanilla Tradeability.PlayerCanSell()을 반영한다. 명시적 허용/거부 예외는 DefName으로 저장한다.
- 비스택 품목 상한은 ThingDef별로 적용한다. 기본값 5, 0은 생성 금지.
- 전용 Lilly 상인의 상품 재고는 LillyTraderStockCacheWorldComponent가 준비한다. 기존 deniedTraderSellDefs 목록을 후보 필터로 그대로 사용하며, 별도 판매 목록을 만들지 않는다.
- 상품 총가치 목표는 별도 최소/최대 설정(기본 30,000~60,000)이며 Silver는 합산하지 않는다. 실제 생성 가치 초과 허용률은 고급 설정에서 조정한다(기본 110%). 스택형 품목의 품목별 수량 제한은 두지 않고 전체 스택 상한을 사용한다.
- BaseMarketValue가 0 이하인 후보와 실제 Thing.MarketValue가 0 이하로 생성된 상품은 가치 합산에서 제외하고 별도 서로 다른 Def 상한(기본 5종)을 적용한다.
- 후보 스캔량/틱과 상품 Def 생성량/틱은 고급 Mod Options 숫자 설정을 사용한다. 기본 후보 조사량은 160 Def/틱, 실제 상품 생성량은 1 Def/틱이다. 재고 준비 실패 재시도 간격, 가치 초과 허용률, 무가치 품목 수량 범위, 가격 가중치 및 수량 변동률도 고급 설정에서 조정한다. 후보 스캔과 Thing 생성은 메인 스레드의 WorldComponentTick에서 여러 틱에 나눈다. 백그라운드 Task는 DefName/float/int 복사 데이터만 받으며 System.Random만 사용한다. DefDatabase, ThingDef, Rand, ThingMaker, Verse 및 Unity API는 백그라운드 작업에서 호출하지 않는다.
- StockGeneratorUtility, PostGeneratedForTrader, ThingOwner 생성/이동은 메인 스레드에서만 실행한다. 준비된 캐시는 WorldComponent의 저장 가능한 ThingOwner에 보관한다.
- 상품 계획은 남은 추정 가치 예산으로 생성 가능한 Def만 선택하고, 단가가 예산보다 높은 항목을 필수 1개로 넣지 않는다. 가치가 있는 스택형 상품에는 ThingDef별 수량/스택 상한을 적용하지 않는다. 수량은 남은 가치 예산으로 결정하며 전체 500스택 및 목표 가치 110% 상한을 유지한다. 비스택 품목은 기존 설정 상한을 따르고, 가치가 없는 스택형 품목은 별도 5~30개 범위를 사용한다. 재고 준비 실패 보고서는 계획 수, 건너뛴 항목, 생성 스택, 목표/실제 가치 및 저가 후보를 기록한다.
- 상인 호출은 캐시가 준비된 경우에만 실행하며, 호출 경로에서 Root 스캔이나 상품 생성·가격 계획·Task 대기를 수행하지 않는다. 준비 중 호출은 타일별 대기 요청으로 등록하고 즉시 반환한다. WorldComponentTick이 캐시 준비를 완료하면 요청을 한 번만 자동 실행하며, 부분 인계/자동 호출 실패 로그를 남긴다.
- 자동 방문 일정은 WorldComponent의 nextAutomaticVisitTick으로 저장한다. 수동 호출은 자동 방문 토글과 독립적으로 계속 사용할 수 있다.
- trader-side aggregate count는 long으로 누산하고 결과가 음수 또는 int 범위 초과면 int.MaxValue로 포화한다.

## UI 규칙

- Options > Mod Settings에는 상인 유형(Own 포함), 내 상인 이름, 기타 상인 제거, 모든 품목 구매 가능, 비스택 숫자 입력, 내 상인 호출 버튼과 별도 품목 관리 창 진입을 둔다.
- 거래 품목 창은 탭을 분리하지 않고 판매/구매 두 체크 열을 한 목록에 둔다.
- 검색 입력 왼쪽에 반드시 검색 : 라벨을 둔다.
- 좌측 탐색은 프레임워크 `ModCategoryTreeDrawer`의 모드 / 계층형 카테고리 / 품목 3열 구성을 사용한다.
- 검색 입력은 프레임워크 `DrawSearchOnly`를 사용하고 한국어 표시 라벨은 `검색 :`이다.
- 보기 필터: 전체, 판매 선택됨, 판매 선택 안 됨, 구매 선택됨, 구매 선택 안 됨. 각 선택지는 라디오 표시를 항목 텍스트 왼쪽에 배치하고 원형 표시와 텍스트를 모두 클릭할 수 있게 한다.
- 일괄 허용/해제는 현재 검색·모드·카테고리·보기 필터 결과에 적용하고 적용 범위를 명시한다.
- 프레임워크 `ModCategoryTreeState`는 창 인스턴스 필드로 유지한다. 선택 데이터는 기존 ModSettings에 남기고 탐색/접기 상태는 창 단위로만 유지한다.
- 목록 항목은 버튼 스타일이 아니라 일반 행과 체크박스로 표시한다.
- 대량 목록은 검색 결과를 캐시하고 스크롤 뷰에서 보이는 행만 렌더링한다. 대량 목록에서는 Framework `showNavigationCounts: false`를 사용해 모드/카테고리별 전체 선택 개수를 매 프레임 계산하지 않는다.
- GUI Draw마다 `visibleDefs`를 전체 복사하지 않는다. 일괄 작업은 기존 캐시 목록을 직접 사용한다. 검색 및 개수 행과 라디오 필터는 별도 행으로 그린다.
- 전체 보기에서 개별 항목 체크가 바뀌면 전체 목록을 재생성하지 않는다. 거래 상태 필터가 활성화된 경우에만 결과 목록을 갱신한다.
- 사용자 실행 진단 결과와 버튼 실행 기록은 `Config/LillyTraderTradeControl/ButtonActions.log`에 기록하고 일반 런타임/오류 로그는 Player.log를 사용한다. Mod Settings 하단의 로그 폴더 열기 버튼은 ButtonActions.log가 저장된 디렉터리를 연다.
- 설정 변경은 `TraderTradeControlMod.WriteSettings()`에서 활성 `TraderTradeControlSettings.Mod` 연결을 검증한 뒤 `settings.NormalizeForSave()` 및 `settings.Write()`로 즉시 저장한다. 품목 관리 창의 개별/일괄 편집 직후와 `PostClose()`에서도 저장한다. 저장 예외는 Player.log에 기록하며 조용히 무시하지 않는다.
- 전용 TraderKindDef XML에는 Silver를 직접 생성하는 StockGenerator_LillySilver와, Root 상품의 HandlesThingDef 판정만 제공하고 GenerateThings에서는 yield break하는 StockGenerator_LillyRootCategory를 둔다. StockGenerator_LillySilver는 설정된 IntRange를 읽어 ThingMaker로 Silver 스택을 직접 구성하고 바닐라 StockGenerator_SingleDef의 공유 countRange를 변경하지 않는다. RimWorld 1.7의 TraderKindDef.WillTrade는 StockGenerators의 HandlesThingDef 결과를 확인하므로 이 등록용 생성기를 제거하면 캐시에 들어 있는 상품도 거래 불가로 판정된다. 실제 상품은 LillyTraderStockCacheWorldComponent가 기존 판매 허용 설정과 Root/기술 수준 조건으로 준비한다. 상품 생성은 메인 스레드에서 StockGeneratorUtility.TryMakeForStock 및 Thing.PostGeneratedForTrader를 직접 수행하고, 상인 호출 시에는 준비된 ThingOwner만 TradeShip으로 이전한다.
- 창을 닫았다 다시 열거나 검색/필터를 변경해도 선택 데이터는 ModSettings의 DefName 예외 목록에서 유지한다.

## 코드 책임

| 파일 | 책임 |
|---|---|
| TraderTradeControlMod.cs | 모드 진입, ModSettings 로드, Harmony 초기화 |
| TraderTradeControlSettings.cs | 상인 그룹/품목 예외/수량 설정 저장 |
| TraderTypeResolver.cs | Pawn/Settlement 안전 분류, Own 이름 판별 및 TradeShip 전용 Def 판별 |
| OtherTraderRemoval.cs | 월드 초기화/주기 스캔 및 WorldObject, PassingShip, Thing 수명주기별 미분류 상인 제거 |
| TradeFilterManager.cs | 방향별 거래 허용 판단 |
| TradePatches.cs | TraderKindDef/TradeDeal/TradeUtility 패치 |
| TraderStockGuardPatches.cs | 가격 기반 수량 및 비스택 재고 제한 |
| LillyTraderStockCacheWorldComponent.cs | Root 후보 분할 스캔, 순수 데이터 백그라운드 계획, 메인 스레드 분할 생성, 저장 가능한 재고 캐시 및 TradeShip 인계 |
| StockGenerator_LillyRootCategory.cs | 재고를 생성하지 않고 WillTrade용 Root 판매 가능 ThingDef만 등록 |
| OverflowGuardPatches.cs | trader-side 집계 수량 오버플로우 방어 |
| TraderSettingsWindow.cs | 기본 Mod Settings 레이아웃, Own 식별 이름, 제거 및 호출 버튼, 진단 로그 폴더 열기 |
| StockGenerator_LillySilver.cs | 전용 상인 은화 최소/최대 설정을 직접 스택으로 생성하고 생성 수량을 보고 |
| Defs/TraderKindDefs/Lilly_OrbitalTrader.xml | 모드 전용 궤도 TraderKindDef 및 Root 전체 ThingCategory 계층 재고 생성기 |
| OtherTraderRemoval.cs | 기타 ITrader 월드 제거 수명주기 |
| TradeItemsWindow.cs | 별도 대량 품목 관리 UI 및 Framework 모드/카테고리 트리 연결 |
| MyLog.cs | Verse.Log 기반 로깅 및 Debug 설정 연결 |

## 검증 주의

- API 시그니처의 조사 근거는 RimWorld 1.7 RimWorldLib의 Assembly-CSharp 소스와 프로젝트 참조 DLL이다. 실제 CI 빌드 및 게임 테스트는 별도로 해야 한다.
- Framework 공개 API 사용 전 `Skills/category-tree-picker/SKILL.md`와 해당 저장소 공개 소스를 확인한다. `ModCategoryTreeDrawer`는 탐색 UI만 소유하고 품목 선택/ModSettings 저장/거래 동작은 이 모드가 계속 소유한다.
- 실제 거래창의 ITrader 구현 타입이 예상과 다르면 TraderTypeResolver를 수정하고 각 유형의 테스트를 갱신한다. 특히 Settlement는 세이브 로드 초기화 중 `TraderName` 및 `TraderKind` getter를 직접 호출하지 않으며, 유형 판별은 Settlement 런타임 타입을 우선 사용한다. 물리 제거 경계에서도 Settlement와 다른 기본 보호 유형을 재검사한다.
- 호출 시 `LillyTraderCaller`는 플레이어 정착지 맵, 작동 중인 Building_CommsConsole, Building_OrbitalTradeBeacon.AllPowered 조건을 확인한다. 동일한 TraderKindDef의 TradeShip이 이미 있어도 추가 호출을 허용한다. TradeShip 이름을 PassingShipManager.AddShip보다 먼저 설정해 기타 상인 제거 패치에서 Own으로 인식되도록 한다.
- removeOtherTraders는 Own 이름 일치 대상을 제외하고, 방문객/캐러밴/궤도/정착지로 분류되지 않는 미분류 ITrader만 물리 제거한다. WorldObject, PassingShip, Thing의 생성/추가 진입점과 WorldComponent 재검사를 함께 사용한다. 별도 래퍼 등 공통 수명주기가 없는 제3자 구현은 물리 제거하지 못하므로 거래 UI를 유지하고 제거 불가 경고를 유형별 한 번 기록한다. 제거 설정은 거래 양쪽 목록을 억제하는 용도로 사용하지 않는다.
- `ITrader.TraderName`은 유형별 실제 표시 이름이다. Pawn 상인은 Pawn LabelShort, 캐러밴은 trader tracker 이름을 반환하므로 DefName이나 모드 이름과 혼동하지 않는다.
- 비스택 상한은 StockGeneratorUtility 및 ThingSetMaker_TraderStock 단계에서 적용한다. TradeShip.GenerateThings 완료 후 재고를 다시 잘라내지 않고, TradeDeal.AddAllTradeables 단계에서도 기존 재고를 변경하지 않는다.
- 로그는 MyLog/Verse.Log를 사용한다. UnityEngine.Debug.Log 및 Harmony FileLog를 일반 게임 로그로 쓰지 않는다.
- 구현 완료, 컴파일 성공, 게임 로드 성공, 인게임 기능 테스트 성공을 구분해 기록한다.

## 공통 지침

모든 작업 전에 RimWorldModBase README.MD 및 관련 .agents/skills 문서를 확인한다. 기능 변경은 plan.md와 CHANGELOG를 같은 커밋에서 갱신하고 About modVersion의 PATCH를 main 누적 커밋 수와 맞춘다.

- 숫자 옵션 필드가 `Widgets.TextFieldNumeric`을 사용할 경우 static buffer를 기본값 문자열로만 초기화하지 않는다. 최초 설정창 표시 시 로드된 ModSettings 값으로 모든 buffer를 한 번 초기화한다. 버퍼가 null이 아니면 Widgets.TextFieldNumeric은 현재 값으로 자동 동기화하지 않는다.
