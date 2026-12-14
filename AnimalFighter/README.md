# 애니멀 파이터

여우들이 한 화면에서 싸우는 탑다운 슈팅 게임이다. 기본 체력은 100, 총알 한 발의 피해는 20이다. 한 명만 남으면 승리하고 마지막 두 명이 같은 서버 틱에 쓰러지면 무승부다. 한 판은 최대 120초이며 60초가 남으면 발사 간격이 짧아지고 총알이 빨라진다.

## Windows에서 두 명으로 플레이하기

1. 제출 ZIP을 풀고 `Build/Server/AnimalFighter.Server.exe`를 실행한다. 기본 맵은 평지이며 한 방의 정원은 4명이다.
2. `Build/Client/AnimalFighter.Client.exe`를 두 번 실행한다. 두 창에서 서로 다른 닉네임으로 같은 서버에 입장한다. 한 PC에서는 주소 `127.0.0.1`을 그대로 쓴다.
3. 최소 2명이 입장하고 현재 참가자가 모두 준비하면 경기가 시작된다. 3명이나 4명이 같이 할 때는 마지막 사람이 준비하기 전에 같은 방에 입장한다. 시작한 방에는 새 참가자가 들어오지 않는다.
4. 방향키 또는 WASD로 이동하고 스페이스바로 쏜다. 멈춘 상태에서는 마지막으로 바라본 방향을 유지한다. 한 PC에서는 조작할 창을 클릭해 전환한다.
5. 결과창에서 순위·킬·획득 점수를 확인한다. 대기실로 돌아가 다시 준비하면 같은 사람끼리 다음 판을 시작할 수 있다.

맞은 캐릭터 위에는 실제로 잃은 체력이 숫자로 뜬다. 내가 맞으면 전장 모서리도 잠깐 강조된다. 한 PC에서 여러 창을 띄웠을 때 피격음은 현재 조작하는 창에서 한 번만 재생한다. 남은 시간이 1분이 되면 서든데스 안내와 전장 테두리가 나타나고, 마지막 10초에는 타이머를 크게 표시한다.

자기장 맵을 열려면 서버를 종료한 뒤 압축을 푼 폴더에서 아래 명령을 실행한다. 이 맵에서는 서든데스 중 안전 구역 밖에 있으면 체력이 줄어든다. 정확히 네 명이 모일 때까지 기다리는 방은 명령 뒤에 `--players 4`를 붙인다.

```powershell
.\Build\Server\AnimalFighter.Server.exe --map zone
```

## 전적 저장과 MySQL

경기당 결과 파일 하나를 서버 옆 `data/matches/`에 저장한다. 처치당 10점, 단독 승리 시 추가 30점이다. 생존 중 이탈하면 해당 판 점수는 0점이다.

1. 로컬 MySQL에서 `sql/schema.sql`을 실행한다. DB 이름은 `animal_fighter`다. 기존 전적이 있는 DB에도 다시 실행할 수 있다.
2. 서버 실행 파일 옆의 `dbsettings.sample.json`을 `dbsettings.json`으로 복사한다. MySQL 주소는 `localhost:3306`으로 두고, 해당 DB에 쓰기 권한이 있는 로컬 계정과 암호를 입력한다. 소스에서 실행할 때는 `Server/dbsettings.json`에 둔다.
3. 서버를 다시 실행하고 한 판을 끝낸 뒤 아래 SQL로 확인한다. MySQL 연결이 끊긴 동안의 결과는 파일에 남고, 다시 연결되면 서버가 저장을 재시도한다.

```sql
SELECT match_id, nickname, placement, kills, points
FROM animal_fighter.match_results ORDER BY match_id, placement;
SELECT * FROM animal_fighter.ranking ORDER BY total_points DESC, nickname;
```

## 소스에서 실행하기

Windows와 .NET 8 SDK가 필요하다. 이 폴더에서 아래 명령을 서로 다른 터미널에서 실행하고 클라이언트를 하나 더 연다.

```powershell
dotnet run --project Server
dotnet run --project Client/Standalone
```

`Client/Assets`에는 Unity 클라이언트도 들어 있다. 제출용 플레이어는 Windows Forms로 실행하며, 두 클라이언트 구현이 같은 패킷 형식을 사용한다.

서버 규칙만 빠르게 확인할 때는 `dotnet run --project Tests/AnimalFighter.MatchChecks.csproj`를 실행한다. 동시 처치, 이탈, 서든데스 전환, 시간 만료 판정을 검사한다.

## 강의 내용 적용

| 강의에서 사용한 방식 | 게임에서 사용한 곳 |
| --- | --- |
| TCP 비동기 다중 접속, 4바이트 길이 머리말 | `Server/PacketHelper.cs`, `GameServer.cs`에서 입장·준비·시작·종료를 같은 방에 전달한다. |
| UDP 위치 동기화와 서버 틱 | 서버가 초당 30회 입력과 충돌을 계산한다. 경기 ID가 다르거나 순서가 뒤진 입력은 걸러낸다. |
| MySQL 트랜잭션과 저장 큐 | 게임 루프 밖에서 한 판과 참가자 전적을 함께 저장한다. 경기 ID로 중복 반영을 막는다. |

[GitHub 저장소](https://github.com/hongkyuh/GameNetwork)
