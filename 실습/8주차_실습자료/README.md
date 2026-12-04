# 8주차 실습 - MySQL에 경기 결과 저장

닉네임으로 플레이어를 찾아 로그인하고, 경기가 끝나면 참가자의 점수와 순위를 MySQL에 저장한다. 서버 콘솔에서 `rank`를 입력하면 최고 점수 기준 상위 10명을 볼 수 있다.

## 실행

1. MySQL Workbench에서 [DB 초기화 스크립트](Database/00_setup.sql)를 확인한다. 이 파일은 기존 `battlearena_game` 데이터베이스와 로컬 `ba_server` 계정을 삭제하고 다시 만든다. 처음 준비하는 실습용 DB에서 실행한다.
2. `BattleArenaServer/dbsettings.sample.json`을 같은 폴더에 `dbsettings.json`으로 복사한다. 연결 문자열의 비밀번호를 초기화 스크립트에서 설정한 실습 계정 비밀번호로 바꾼다.
3. 이 폴더에서 서버와 클라이언트를 각각 다른 터미널로 실행한다.

```powershell
dotnet run --project BattleArenaServer -- --round 15
```

```powershell
dotnet run --project TestClient
```

## 확인

서버 콘솔에 MySQL 버전이 표시되는지 확인한다. 클라이언트에서 닉네임을 입력하고 이동 키를 한 번 누르면 경기에 참가한다. 경기가 끝나고 서버에 `[저장]`이 표시되면 [검산 쿼리](Database/01_check.sql)를 실행한다. 4번 쿼리의 `diff`가 모두 0이고 5번 쿼리의 결과가 0행이면 누적 점수와 경기 기록이 일치한다.

DB 연결에 실패하면 손님으로 플레이할 수 있다. 손님 기록은 저장 대상에서 제외한다. `dbsettings.json`은 Git에서 제외한다.

강의의 별도 콘솔 예제인 `SqlLab`과 `CheatClient`는 11월 13일자 학생용 원본 압축파일에 있다. 제출 항목은 서버 저장 로그, 검산 결과, 강의 예제 G의 7번 결과 화면이다.
