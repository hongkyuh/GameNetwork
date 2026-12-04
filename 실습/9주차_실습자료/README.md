# 9주차 실습 — TICKET-051 랭킹이 실시간으로

8주차에 MySQL 에 저장한 판 결과로 **Redis 실시간 랭킹**을 만듭니다.
이 폴더의 8주차 부분(DB 저장)은 완성본입니다. 8주차를 다 못 했어도 여기서 시작하면 됩니다.

## 준비

1. MSOpenTech Redis 3.0.504 를 설치합니다 (msi — Windows 서비스로 포트 6379 에서 켜짐)
   <https://github.com/microsoftarchive/redis/releases>
2. 8주차에 만든 `battlearena_game` DB와 실습 계정을 그대로 사용합니다. 처음 준비할 때는 [DB 초기화 SQL](Database/00_setup.sql)을 확인하세요. 이 스크립트는 기존 실습 DB와 계정을 삭제하고 다시 만듭니다.
3. `BattleArenaServer/dbsettings.sample.json` 을 복사해 `dbsettings.json` 으로 만들고 비밀번호 칸 채우기
   (`"Redis": "127.0.0.1:6379"` 줄도 있어야 합니다)
4. `BattleArena.sln` 열기 → NuGet 복원
5. **RedisLab**(예제 R) 실행 → 1번에서 `연결됨 : True`

## 구현한 내용

| # | 파일 | 내용 | 막히면 |
|---|---|---|---|
| 1 | `Cache/RedisCache.cs` | Redis 연결 · PING | 예제 R 1번 |
| 2 | `Cache/RankingCache.cs` | 최고 점수 갱신 (`ZSCORE` → 비교 → `ZADD`) | 예제 R 6번 |
| 3 | 〃 | TOP N (`ZREVRANGE`) | 예제 R 5번 |
| 4 | 〃 | 내 순위 (`ZREVRANK`) | 예제 R 5번 · 7번 |
| 5 | 〃 | MySQL 에서 다시 채우기 | 예제 R 8번 앞부분 |
| 6 | `Db/SaveQueue.cs` | 판 저장 뒤 랭킹 반영 + 본인에게 알림 | 주석 |
| 7 | `ClientSession.cs` | 로그인 인사에 전체 순위 | TODO 4 |

경기를 한 번 이상 마친 플레이어가 랭킹에 들어갑니다. 최고 점수가 같으면 닉네임의 바이트 값을 내림차순으로 비교합니다.

## 실행

이 폴더에서 서버와 콘솔 클라이언트를 각각 다른 터미널에서 실행합니다.

```powershell
dotnet run --project BattleArenaServer -- --round 15
```

```powershell
dotnet run --project TestClient
```

닉네임을 입력하고 이동 키를 한 번 누르면 경기에 참가합니다. 서버에 `[저장]`과 `[랭킹]`이 차례로 표시되면 클라이언트에서 내 순위를 확인할 수 있습니다.

## 확인

- 서버 창 `rank` (Redis) 와 `rankdb` (MySQL) 결과가 같은지
- 판이 끝나면 TestClient 화면에 `랭킹 : 전체 N위 (최고 N점)`
- 다시 접속하면 인사에 `· 전체 N위`
- 서버 창에서 `rebuild`를 입력하면 MySQL의 최고 점수로 실습 순위표 `ba:rank:best`를 다시 채웁니다. Redis 연결이 끊긴 동안에는 `rank`가 MySQL을 사용하고, 재연결되면 순위표가 갱신됩니다.

로컬 연결 설정 파일 `dbsettings.json`은 Git에서 제외합니다.
