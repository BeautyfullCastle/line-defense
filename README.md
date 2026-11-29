# 요새 노선도 (Line Defense)

노선을 이어 보급을 나르는 운송 퍼즐과 타워 디펜스를 섞은 웹 게임 프로토타입입니다. Unity 6.3 LTS(6000.3.28f1)로 만들었고 WebGL로 빌드해 GitHub Pages에 올립니다.

플레이: https://beautyfullcastle.github.io/line-defense/

## 규칙

- 마굿간을 지으면 노선과 마차 한 대가 생깁니다. 마굿간에서 농장(원), 대장간(삼각형), 요새(육각형)로 드래그해 길을 잇습니다.
- 농장은 식량, 대장간은 무기를 만듭니다. 마차가 이를 요새로 나릅니다.
- 마차에는 자원별 칸이 없고 총 적재량만 있습니다. 앞으로 지날 요새에서 가장 먼저 바닥나는 자원부터, 앞으로 지날 생산 건물에서 실을 수 있는 양을 보고 몫을 정합니다. 다음 창고까지 요새가 없으면 그 창고의 빈 칸만큼, 덜 찬 자원부터 실어 창고에 쌓습니다.
- 요새는 성벽 위에만 지을 수 있습니다. 무기가 화살 수를 정하고, 공격력은 보유 식량의 비율입니다(식량 칸이 가득하면 100%, 절반이면 50%). 식량이 없으면 공격하지 않습니다. 식량은 전투와 상관없이 `FORT_FOOD_EVERY`초마다 1개씩 줄어듭니다.
- 침투로에서 몬스터가 와서 성벽을 공격합니다. 성벽이 무너지면 게임이 끝납니다.
- 보급은 시간제입니다. 게임 시작 60초 뒤에 첫 보급이 오고 그 뒤 60초마다 옵니다(시트 `SUPPLY_FIRST`, `SUPPLY_EVERY`). 침공 중에도 시간이 흐르며, 보급 선택지 셋 중 하나를 고르는 동안은 게임이 멈춥니다. 웨이브를 막으면 4웨이브마다 개척지가 넓어지고, 3웨이브마다 침투로가 늘며 요새 권한이 1 추가됩니다.
- 창고(X 사각형)는 여러 노선이 짐을 주고받는 환승 거점입니다. 처음부터 노선 3개까지 이을 수 있고, 게임을 창고 건설권 1개로 시작합니다. 마차는 짐을 싣거나 내릴 때만 정거장에 멈춥니다. 실을 것도 내릴 것도 없으면 그대로 지나가고, 창고에서는 다른 정거장의 `WH_DWELL_RATE`배(기본 절반)만 멈춥니다. 자원별 칸 없이 총 보관량만 있습니다. 한 자원만 들어오면 그 자원으로 다 채우고, 둘 다 들어오면 연결된 요새의 부족분에 비례해 자원별 몫을 정하되 각 자원에 3분의 1은 남깁니다.
- 처치 골드로 하나씩 업그레이드합니다. 마차 칸수는 마차마다 따로 올립니다. 마굿간은 그 노선 마차의 이동 속도·상하차 속도, 창고는 적재 수량·연결 노선 수, 요새는 공격력·공격 속도입니다. 한계 돌파 보급은 그 종류 건물의 모든 업그레이드 최대 레벨을 1 올립니다.
- 캐릭터마다 스킬이 하나씩 있습니다. 기사단장(이영지 장군)의 "기사단 출격"은 화면 왼쪽 위 스킬 버튼을 누른 뒤 위치를 클릭해 씁니다. 지정한 원 안에 기사단이 5초 동안 나타나 원 안의 적에게 달려들고, 닿는 적 모두에게 피해를 줍니다. 재사용 대기는 쓴 순간부터 120초이고 우클릭이나 Esc로 지정을 취소합니다. 수치는 시트 "캐릭터"에서 바꿉니다.

## 조작

| 입력 | 동작 |
|---|---|
| 하단 버튼, 1 / 2 / 3 | 마굿간 / 요새 / 창고 건설 모드 |
| 드래그 | 노선 끝 막대나 마굿간에서 끌어 정거장을 잇기 |
| 클릭 | 마굿간, 창고, 요새 설정창 열기 |
| 스킬 버튼, 클릭 | 캐릭터 스킬의 대상 위치 지정 |
| 우클릭, Esc | 건설·스킬 지정 취소 |
| Space | 일시정지 |
| Enter | 대사 넘기기 |
| F1, ` | 치트 패널 |
| F2, 왼쪽 위 "레벨툴" 버튼 | 레벨툴 |

치트 패널에는 골드, 건설 권한, 성벽 회복, 무적, 침공 시작, 몬스터 전멸, 웨이브 클리어와 스킵, 5/10/20배속, 자동 플레이(봇), 밸런스 시트 불러오기가 있습니다.

## 레벨툴

플레이하면서 밸런스를 고치는 오른쪽 패널입니다. F2로 열고 닫습니다.

- 스킬, 요새, 운반, 몬스터, 경제 탭에 `Balance.cs`의 모든 상수가 있습니다. 보급 선택지의 값과 가중치는 아직 없습니다.
- 항목마다 적용 시점이 있습니다. "즉시"는 진행 중인 게임에, "다음부터"는 다음에 만들거나 쓰거나 일어날 때, "새 게임"은 패널의 "새 게임"이나 다시 시작할 때 반영됩니다.
- 칸수를 줄이면 넘친 짐은 바로 사라집니다.
- 테스트 탭에서 웨이브 이동, 적 소환과 제거, 스킬 대기 초기화, 보급 받기, 골드, 건설 권한, 성벽 회복, 무적, 보급 시간 정지, 자동 플레이를 씁니다. 앞 웨이브로 건너뛰면 그 사이의 개척과 침투로 추가도 적용합니다.
- 아래의 "검토·저장"을 누르면 기준과 달라진 값을 보고 남길 값을 고릅니다. 창이 열린 동안 게임은 멈춥니다.
  - 안 저장: 이름과 메모를 붙여 이 PC(PlayerPrefs)에 남기고 다시 불러옵니다. 다른 PC로는 옮겨지지 않습니다.
  - xlsx 내보내기: 지금 쓰는 시트(불러온 시트가 있으면 그것)를 복사해 남길 값의 칸만 바꿉니다. 에디터는 저장 위치를 묻고, 웹은 내려받고, 그 밖의 빌드는 `persistentDataPath/BalanceExports`에 저장합니다.
  - 시트 불러오기: 치트 패널의 "밸런스 불러오기"와 같습니다. Windows 실행 파일에서는 불러올 수 없습니다.
  - 기본 시트에 반영: Unity 편집기에서만 보입니다. `BalanceSheet.bytes`를 고치며 커밋은 따로 합니다.
- 저장하거나 내보내지 않은 값은 게임을 끄거나 시트를 불러오면 사라집니다.
- 항목을 늘릴 때는 `Balance`에 상수를 추가하고 `TuningCatalog`에도 넣습니다. 빠지면 Core 테스트가 실패합니다.

## 밸런스 시트

밸런스 값은 기획 시트(xlsx)에서 읽습니다.

- 기본 시트는 `Assets/Game/Contents/Balance/BalanceSheet.bytes`입니다. `요새노선도_밸런스_v2.xlsx`를 확장자만 바꿔 넣었습니다. 게임과 SimRunner가 모두 이 파일을 읽습니다. v1 형식("밸런스" 시트 한 장)은 읽지 못합니다. 원본과 다르게 칸 업그레이드만 1칸 단위로 바꿨습니다: `STB_CAP`은 마차 한 대마다 +1칸 8회(18G부터 2G씩 증가, 한 대 총 200G. 시트의 "이 노선 마차의 칸수"와 달리 마차별), `WH_CAP`은 +1칸 12회(11G부터 1G씩 증가, 총 198G). 보급 시간 `SUPPLY_FIRST`, `SUPPLY_EVERY`를 "공통" 시트에 추가했습니다. 창고 활용을 위해 `START_WAREHOUSE`를 1, `WH_BASE_LINES`를 3으로 바꾸고 "창고" 시트에 `WH_DWELL_RATE`(0.5)를 추가했습니다. 캐릭터 스킬 값(`KNIGHT_*` 8개)은 새 시트 "캐릭터"에 추가했습니다. 이후 레벨툴로 조정해 기본 시트에 반영한 값(원본 시트와 다름)은 `BETWEEN` 28, `SPD_BASE` 7, `THREAT_START` 0.2, `PRODUCER_EVERY` 70, `SUPPLY_EVERY` 60, `CART_BASE_SPEED` 60, `DWELL` 0.9, `FORT_FOOD_EVERY` 15, `KNIGHT_CD` 120, `KNIGHT_DAMAGE` 50입니다. 레벨표 등 설명용 칸은 Excel로 열면 다시 계산됩니다.
- "공통", "마굿간·마차", "창고", "요새", "캐릭터" 시트에서 "코드 상수"와 "값" 열을 찾아 읽습니다. 업그레이드 표는 "ID" 행마다 "레벨당 변화", "부가 레벨당 변화", "최대 레벨", "1레벨 비용", "레벨당 비용 증가"를 `ID_STEP`, `ID_SIDE`, `ID_MAX`, `ID_COST`, `ID_COSTUP` 상수로 읽습니다. 계산값 행은 건너뜁니다.
- "보급 선택지" 시트에서 "ID", "값", "등장 가중치", "최대 선택 횟수", "첫 등장 웨이브" 열을 읽습니다. 최대 선택 횟수가 빈 칸이면 제한이 없습니다. 성벽 보수 자재의 회복량은 `WALL_REPAIR` 상수를 씁니다. 값과 가중치가 모두 빈 행(목록에서 뺀 선택지)은 건너뜁니다. `SUP_GOLD_GROW` 행은 군자금 지원의 웨이브당 증가량입니다.
- 같은 ID가 두 번 있으면 첫 행만 쓰고 경고합니다. 코드에 없는 ID는 무시하고 알림에 개수를 보여 줍니다.
- 시트에 없는 상수와 선택지는 코드 값(`Balance.cs`, `Supply.cs`)을 씁니다. 지금 기본 시트에는 모든 상수가 있습니다.
- 기본 밸런스를 바꾸려면 기본 시트 파일을 새 xlsx로 바꿉니다.
- 플레이 중에 시험하려면 치트 패널의 "밸런스 불러오기"로 xlsx를 고릅니다. 값을 적용하고 새 게임으로 시작합니다. 불러온 값은 브라우저에 남고, "밸런스 기본값"을 누르면 기본 시트로 돌아갑니다.

시트 읽기 테스트:

```bash
dotnet test Tools/CoreTests
```

## 구조

| 경로 | 내용 |
|---|---|
| `Assets/Scripts/Core` | UnityEngine에 의존하지 않는 시뮬레이션(`Game`), 밸런스 값(`Balance`), 캐릭터와 스킬(`Characters`, `CharacterSkill`), 레벨툴 편집 로직(`BalanceTuner`, `TuningCatalog`), 자동 플레이 봇(`Bot`) |
| `Assets/Scripts/Game` | 입력, 월드 그리기, uGUI 뷰 컴포넌트 |
| `Assets/Scripts/Game/World` | 건물·마차·몬스터·굴·건설 미리보기 프리팹의 뷰 컴포넌트 |
| `Assets/Scripts/Game/Ui` | 화면 UI 뷰 컴포넌트(머리말, 꼬리말, 설정창, 보급, 대사 등) |
| `Assets/Art/Sprites` | 스프라이트 원본 PNG. 흰색으로 그려 두고 코드에서 색을 입힘 (`World`, `Icons`, `UI`) |
| `Assets/Art/WorldArt.asset`, `IconSet.asset` | 월드 프리팹·스프라이트·메시 머티리얼 목록, UI 아이콘 목록 |
| `Assets/Art/*.spriteatlasv2` | 월드, UI 스프라이트 아틀라스 |
| `Assets/Game/Contents` | contents-loader가 팩으로 묶는 콘텐츠. `Game.prefab`(게임 루트), `Balance/BalanceSheet.bytes`(기본 밸런스 시트) |
| `Assets/Prefabs/World` | 월드 프리팹 |
| `Assets/Prefabs/UI` | UI 프리팹. `Ui.prefab`이 캔버스와 모든 뷰를 묶음. `Items`는 실행 중에 재사용하는 항목 |
| `Assets/Scripts/Editor/BuildScript.cs` | WebGL 빌드 진입점 |
| `Tools/SimRunner` | Core를 그대로 컴파일해 봇으로 수백 판을 돌리는 밸런스 시뮬레이터 |
| `Tools/CoreTests` | Core 단위 테스트(xUnit) |
| `Assets/Tests/EditMode` | 프리팹과 에셋의 직렬화 참조가 비지 않았는지 확인하는 Unity 테스트 |
| `Assets/Tests/PlayMode` | 게임을 띄워 버튼이 포인터를 받고 눌리는지 확인하는 Unity 테스트 |
| `.editorconfig` | Microsoft .NET 코딩 규칙(이름, 중괄호, 한 줄에 문장 하나) |
| `site/` | 배포용 WebGL 빌드 결과 |

## 그림과 UI

- 모양이 정해진 그림(건물, 마차, 몬스터, 굴, 자원 칸, 아이콘, 둥근 사각형)은 `Assets/Art/Sprites`의 PNG입니다. 같은 이름의 파일로 바꾸면 게임에 바로 반영됩니다.
- 플레이에 따라 모양이 바뀌는 것(땅, 성벽, 침투로, 노선, 사거리, 효과)은 코드가 메시 세 장(바닥, 노선, 효과)으로 만들고, 머티리얼은 `Assets/Art/Materials/WorldMesh.mat`입니다.
- 색은 `Palette`에서 정하고 스프라이트에 입힙니다.
- UI 캔버스는 바뀌는 빈도로 나눴습니다. 월드 글자 캔버스와 UI 캔버스가 있고, UI 캔버스 아래에 머리말, 꼬리말, 설정창, 치트, 팝업, 연출 하위 캔버스가 있습니다. 입력을 받는 하위 캔버스에만 레이캐스터가 있습니다.
- 노선 칩, 설정창 칸, 보급 선택지, 날아가는 아이콘, 월드 글자는 `Prefabs/UI/Items`의 프리팹을 만들어 두고 재사용합니다.

## 콘텐츠 로딩

애셋은 [contents-loader](https://github.com/BeautyfullCastle/contents-loader) 패키지(`com.h.contents-loader`)로 읽습니다. Resources 폴더는 쓰지 않습니다.

- `Assets/Game/Contents` 아래의 애셋은 경로로 읽습니다. 예: `Content.Load<GameObject>("Game")`.
- `Main` 씬에는 `Boot`만 있습니다. `Boot`가 `await Content.Download("")`로 팩을 받은 뒤 `Game` 프리팹을 만듭니다. WebGL은 팩을 웹 주소에서 받아야 해서 이 순서가 필요합니다.
- 프리팹이 쓰는 스프라이트, 글꼴, 셰이더는 패키지가 의존성을 따라가 팩에 넣습니다. 지금은 게임, 밸런스 시트, 셰이더 팩 3개가 앱(StreamingAssets)에 들어갑니다.
- 에디터 플레이 모드는 빌드 없이 AssetDatabase에서 바로 읽습니다.

## 빌드와 배포

```bash
Unity -batchmode -quit -nographics -projectPath . -buildTarget WebGL -executeMethod BuildScript.BuildWebGL
```

빌드 스크립트는 `ContentsBuilder.BuildPlayer`로 콘텐츠 팩을 먼저 만든 뒤 플레이어를 빌드합니다. 팩 빌드 결과와 리포트는 `ContentsBuild/WebGL`에 생깁니다. 빌드 결과는 `Build/WebGL`에 생깁니다. 이를 `site/`로 복사해 `main`에 푸시하면 `.github/workflows/pages.yml`이 Pages로 배포합니다. CI에는 Unity 라이선스가 없어 빌드는 로컬에서 합니다.

## 테스트

```bash
dotnet test Tools/CoreTests
unity test . --mode EditMode --output Temp/editmode.xml --timeout 900
unity test . --mode PlayMode --output Temp/playmode.xml --timeout 900
```

Unity 테스트는 에디터가 열려 있지 않을 때 배치 모드로 돕니다. 직렬화 필드 이름을 바꾸면 프리팹에 저장된 키도 같이 바꿔야 합니다. 바꾸지 않으면 EditMode 테스트가 빈 참조로 잡습니다.

## 코드 규칙

`.editorconfig`가 Microsoft .NET 코딩 규칙을 정합니다. 이름은 줄이지 않고 끝까지 씁니다. 밸런스 상수(`FORT_ATK` 등)는 밸런스 시트의 코드 상수 열과 같은 이름이라 대문자 그대로 둡니다.

```bash
dotnet format LineDefense.Game.csproj --verify-no-changes --severity warn
```

## 밸런스 시뮬레이션

```bash
dotnet run -c Release --project Tools/SimRunner -- --runs 100 --seed 1
```

기본으로 기본 시트를 읽습니다. `--sheet 파일.xlsx`로 다른 시트를 읽고, `--no-sheet`는 `Balance.cs` 값만 씁니다. `--set KEY=VALUE`는 시트 값 위에 덮어씁니다. `--trace`는 10초마다 노선과 요새 재고를 출력합니다. 캐릭터 스킬을 넣고 사기를 없애기 전 측정에서 봇은 2000판 평균 5.98웨이브(표준오차 0.05, 중앙값 6, 최소 1, 최대 14)까지 버팁니다. 봇은 더 이을 것이 없으면 요새가 있는 노선을 순환으로 닫고, 골드는 운반 업그레이드부터 쓰며, 창고는 짓지 않습니다. 스킬은 적이 3마리 이상 모였거나 성벽에 붙으면 씁니다. 지금 규칙의 평균은 아직 측정하지 않았습니다. 게임 규칙을 바꿀 때 봇을 맞추는 절차와 측정 기록은 `CLAUDE.md`에 있습니다.

## 글꼴

NanumGothic (SIL Open Font License 1.1). `Assets/Art/Fonts/OFL.txt` 참고.
