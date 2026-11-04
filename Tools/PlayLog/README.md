# 플레이 로그 수집 (Apps Script + Drive)

임의의 테스터(동아리원)에게 배포한 데모(APK)가 남기는 익명 플레이 기록을 서버 없이 Google Drive 폴더로 모으고,
그 기록으로 `프로필 봇`을 만들어 실제 플레이어 습관으로 밸런스를 시뮬레이션하기 위한 도구 모음이다.

### 목차
1. 수집 서버 만들기
2. 로그 헤더 종류
3. 프로필 봇(모방 봇), 리플레이 봇 사용 방법

## 1. 수집 서버 만들기 (최초 1회)

1. Google Drive에 빈 폴더를 만든다(예: `ISD playlogs`). 주소창의 `folders/` 뒤 문자열이 **폴더 ID**다.
2. https://script.google.com 에서 새 프로젝트를 만든다.
3. 기본 `Code.gs` 내용을 지우고 이 폴더의 `apps_script.gs`를 통째로 붙여 넣는다.
4. 맨 위의 두 상수를 바꾼다.
   - `FOLDER_ID` = 1번의 폴더 ID
   - `TOKEN` = 아무 긴 임의 문자열(공유 비밀번호). 예: `isd-8f3k2...`
5. 우상단 **배포 → 새 배포** → 유형 **웹 앱**
   - 실행 사용자(Execute as): **나**
   - 액세스 권한(Who has access): **모든 사용자(Anyone)**
   - 처음이면 권한 승인 화면이 뜬다 — 본인 계정으로 허용한다("확인되지 않은 앱"이면 고급 → 이동).
6. 배포 후 나오는 **웹 앱 URL**(`https://script.google.com/macros/s/.../exec`)을 복사한다.
7. Unity 에셋 `Assets/Script/Data/PlayLogConfig.asset`(②단계에서 생성됨)에 **URL과 토큰**을 입력하고 업로드를 켠다.

### 스크립트를 고칠 때 (중요)

**배포 관리 → 기존 배포 연필(수정) → 버전: 새 버전 → 배포**로 한다.
"새 배포"를 만들면 URL이 바뀌어서 이미 나눠 준 APK가 더는 업로드하지 못한다.

### 동작 확인

```
curl -L -H "Content-Type: text/plain" -d '{"token":"<TOKEN>","installId":"test","sessionId":"test-1","body":"{\"t\":\"header\"}\n"}' "<웹 앱 URL>"
```
(테스트는 제가 해봐서 안 하셔도되는데 하실거면 git bash에서 하셔야됩니다!)

`ok`가 돌아오고 Drive 폴더에 `test-1.jsonl`이 생기면 성공이다(`bad`면 토큰/ID 형식 문제). 브라우저로 URL을 열면 `alive`가 보인다.
테스트 파일은 확인 후 폴더에서 지운다.

### 동아리 공지 추천 문구

> 이번 데모는 밸런스 조정을 위해 **익명 플레이 기록**을 수집합니다.
> - 수집 항목: 하루마다의 상점 상태(골드·재고·시세)와 내가 한 행동(매입·제작·진열·수리·연구 등), 각 행동에 걸린 시간, 하루 결과. 무작위로 만든 설치 ID가 붙지만 이름·기기 정보·연락처 등 **개인정보는 전혀 수집하지 않습니다.**
> - 첫 실행 때 뜨는 팝업에서 **[거부]** 를 누르면 기록도 전송도 하지 않습니다.
> - 이후 마음이 바뀌면 앱을 지우고 다시 설치하면 팝업이 다시 뜹니다. (PC 판은 설정이 레지스트리에 남으므로, 지운 뒤 `HKCU\Software\<회사명>\<제품명>` 키를 삭제해야 다시 뜹니다.)
> - 기록은 게임 밸런스를 보는 데에만 쓰고 외부에 공개하지 않습니다.

## 2. 로그 형식 (JSON Lines, 한 줄 = 한 객체)

판 하나가 파일 하나(`<sessionId>.jsonl`)다. 위험도·인구 같은 **숨은 값은 기록하지 않는다**(플레이어 화면에 보이는 값뿐 — 필요하면 시드로 시뮬레이터에서 재계산).

| `t` | 시점 | 내용 |
|---|---|---|
| `header` | 판 시작 | `v`(형식 버전), `installId`(무작위 GUID), `sessionId`, `build`, `platform`, `seed`, `paramsHash`(밸런스 값 지문), `startedUtc` |
| `morning` | 매일 아침(ShopOps 진입) | 날짜, 골드, 창고/매대/작업장 사용량·용량(손상 여부·수리비), 품목별 `[창고, 매대, 작업장]`, 시세 `[가격, 오늘 더 살 수 있는 수량]`, 마석 수 |
| `act` | 확정 명령마다 | `day`, `phase`, `k`(Buy/Craft/Display/CounterNow/Discard/Repair/Research/OpenBusiness/Continue), 품목별 수량 `items`, 비용 `cost`, 연구 ID `research`, `ms`(그 단계에 들어온 뒤 경과 ms = 고민 시간) |
| `result` | 결산 진입 | 매출, 매입비, 유지비(낸/못 낸), 기타 비용(수리), 골드, 품목별 판매·제작 수량 |
| `night` | 밤 진입 | `day`, `grade`(Fail/Success/GreatSuccess) |
| `end` | 정상 종료 | `reason` (시뮬레이터 기록은 `completed`) |

초안(슬라이더) 조작은 기록하지 않고, 거절된 명령도 기록하지 않는다. 앱이 강제로 꺼져 마지막 줄이 잘려도 분석기는 그 줄만 건너뛴다.

## 3. 기록 회수 → 프로필 봇(4번은 리플레이 봇)

1. Drive 폴더의 `*.jsonl`을 모두 내려받아 `Tools/Sim/logs/`에 넣는다(이 폴더는 `.gitignore`라 커밋되지 않는다 — 플레이어 데이터이므로 올리지 말 것).
2. 분석해서 프로필을 만든다(요약이 콘솔에 나온다).

   ```
   dotnet run --project Tools/Sim/Sim.Runner -- --analyze Tools/Sim/logs --profile-out Tools/Sim/out/profile.json
   ```

   옵션: `--platform Android`(모바일만; PC 판은 `WindowsPlayer` 등으로 기록됨), `--player <installId>`(한 사람만).
   PC와 모바일은 화면·조작이 달라 행동 습관이 다를 수 있으니, 프로필을 만들 때 플랫폼을 섞을지 나눌지 정하고 `--platform`으로 걸러 쓸 수 있도록 변경
3. 프로필 봇으로 200일 시뮬레이션:

   ```
   dotnet run --project Tools/Sim/Sim.Runner -- --bot profile --profile Tools/Sim/out/profile.json --days 200
   ```

4. 로그 재생으로 결정성 확인 / 같은 행동을 다른 밸런스에 재생:

   ```
   dotnet run --project Tools/Sim/Sim.Runner -- --bot replay --log Tools/Sim/logs/<파일>.jsonl --summary-only
   ```

   기록의 시드·확정 명령을 그대로 다시 실행해 아침·정산 값을 대조하고 마지막에 한 줄을 낸다: 
   `replay: days=21/21 result=MATCH`(종료 코드 0) 또는
   `replay: result=DIVERGED day=5 phase=ShopOps field=... expected=... actual=...`(처음 어긋난 지점, 종료 코드 1). 
   같은 빌드·같은 밸런스·같은 사건 설정이면 MATCH여야 하고, 
   어긋나면 밸런스 변경(`paramsHash differs` 경고)이나 결정성 깨짐을 의심한다. 
   (즉, result=MATCH가 안 뜨면 현재 시험중인 빌드와 로그가 수행된 빌드가 다를 가능성이 높음)
   `--set`으로 밸런스를 바꿔 같은 행동을 재생하면 어디서부터 달라지는지 볼 수 있다.

실제 로그 없이 파이프라인만 시험하려면 `Tools/Sim/out/smart.jsonl`을 아무 봇 실행에 붙이면 같은 형식의 기록이 만들어진다.