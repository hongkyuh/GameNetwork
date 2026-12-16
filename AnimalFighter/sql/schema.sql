CREATE DATABASE IF NOT EXISTS animal_fighter CHARACTER SET utf8mb4;
USE animal_fighter;
SET NAMES utf8mb4;

CREATE TABLE IF NOT EXISTS players (
    player_id VARCHAR(34) PRIMARY KEY,
    username VARCHAR(24) NOT NULL UNIQUE,
    password_hash VARCHAR(160) NOT NULL,
    nickname VARCHAR(20) NOT NULL UNIQUE,
    created_utc DATETIME(6) NOT NULL
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS characters (
    character_id VARCHAR(16) PRIMARY KEY,
    name VARCHAR(20) NOT NULL,
    ability VARCHAR(100) NOT NULL
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS maps (
    map_id VARCHAR(32) PRIMARY KEY,
    name VARCHAR(20) NOT NULL,
    map_rule VARCHAR(100) NOT NULL
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS item_types (
    item_id VARCHAR(16) PRIMARY KEY,
    name VARCHAR(20) NOT NULL,
    effect VARCHAR(32) NOT NULL,
    effect_value INT NOT NULL,
    duration_seconds INT NOT NULL
) ENGINE=InnoDB;

INSERT IGNORE INTO characters VALUES
    ('fox', '여우', '탄속 10% 증가'), ('rabbit', '토끼', '이동 속도 10% 증가'),
    ('turtle', '거북', '1초간 정지 후 첫 피격 피해 10 감소'), ('raccoon', '너구리', '획득 반경 2배');
INSERT IGNORE INTO maps VALUES
    ('plain', '기본맵', '상자 4개'), ('zone', '폭풍 초원', '서든데스부터 안전 구역 축소'),
    ('ice', '균열 빙판', '8초마다 빙판 붕괴'), ('train', '폭주 열차', '20초마다 열차 통과');
INSERT IGNORE INTO item_types VALUES
    ('heal', '회복', 'hp', 25, 0), ('speed', '가속', 'move_speed_percent', 25, 5),
    ('rapid', '속사', 'fire_interval_percent', -25, 5), ('large', '대형탄', 'bullet_size_percent', 50, 5);

CREATE TABLE IF NOT EXISTS matches (
    match_id VARCHAR(64) PRIMARY KEY,
    map_id VARCHAR(32) NOT NULL,
    outcome VARCHAR(12) NOT NULL,
    started_utc DATETIME(6) NULL,
    finished_utc DATETIME(6) NOT NULL,
    end_reason VARCHAR(32) NULL,
    FOREIGN KEY (map_id) REFERENCES maps(map_id)
) ENGINE=InnoDB;

-- player_id는 접속 번호이고 player_key는 재접속해도 유지되는 계정 또는 게스트 식별자다.
CREATE TABLE IF NOT EXISTS match_players (
    match_id VARCHAR(64) NOT NULL,
    player_id INT NOT NULL,
    player_key VARCHAR(34) NOT NULL,
    account_id VARCHAR(34) NULL,
    character_id VARCHAR(16) NOT NULL,
    slot INT NULL,
    joined_utc DATETIME(6) NULL,
    PRIMARY KEY (match_id, player_id),
    INDEX (player_key),
    FOREIGN KEY (match_id) REFERENCES matches(match_id),
    FOREIGN KEY (account_id) REFERENCES players(player_id),
    FOREIGN KEY (character_id) REFERENCES characters(character_id)
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS match_results (
    match_id VARCHAR(64) NOT NULL,
    player_id INT NOT NULL,
    nickname VARCHAR(64) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
    character_id VARCHAR(16) NOT NULL DEFAULT 'fox',
    placement INT NOT NULL,
    kills INT NOT NULL,
    remaining_hp INT NOT NULL,
    points INT NOT NULL,
    disconnected BOOLEAN NOT NULL,
    out_tick INT NULL,
    elimination_order INT NULL,
    PRIMARY KEY (match_id, player_id),
    FOREIGN KEY (match_id, player_id) REFERENCES match_players(match_id, player_id)
) ENGINE=InnoDB;

-- 기존 데이터베이스에는 빠진 열만 추가한다.
SET @change = IF(EXISTS (SELECT 1 FROM information_schema.columns
    WHERE table_schema = DATABASE() AND table_name = 'matches' AND column_name = 'started_utc'),
    'SELECT 1', 'ALTER TABLE matches ADD COLUMN started_utc DATETIME(6) NULL');
PREPARE migration FROM @change;
EXECUTE migration;
DEALLOCATE PREPARE migration;

SET @change = IF(EXISTS (SELECT 1 FROM information_schema.columns
    WHERE table_schema = DATABASE() AND table_name = 'matches' AND column_name = 'end_reason'),
    'SELECT 1', 'ALTER TABLE matches ADD COLUMN end_reason VARCHAR(32) NULL');
PREPARE migration FROM @change;
EXECUTE migration;
DEALLOCATE PREPARE migration;

SET @change = IF(EXISTS (SELECT 1 FROM information_schema.columns
    WHERE table_schema = DATABASE() AND table_name = 'match_results' AND column_name = 'character_id'),
    'SELECT 1', 'ALTER TABLE match_results ADD COLUMN character_id VARCHAR(16) NOT NULL DEFAULT ''fox'' AFTER nickname');
PREPARE migration FROM @change;
EXECUTE migration;
DEALLOCATE PREPARE migration;

SET @change = IF(EXISTS (SELECT 1 FROM information_schema.columns
    WHERE table_schema = DATABASE() AND table_name = 'match_results' AND column_name = 'out_tick'),
    'SELECT 1', 'ALTER TABLE match_results ADD COLUMN out_tick INT NULL');
PREPARE migration FROM @change;
EXECUTE migration;
DEALLOCATE PREPARE migration;

SET @change = IF(EXISTS (SELECT 1 FROM information_schema.columns
    WHERE table_schema = DATABASE() AND table_name = 'match_results' AND column_name = 'elimination_order'),
    'SELECT 1', 'ALTER TABLE match_results ADD COLUMN elimination_order INT NULL');
PREPARE migration FROM @change;
EXECUTE migration;
DEALLOCATE PREPARE migration;

INSERT IGNORE INTO match_players (match_id, player_id, player_key, character_id)
SELECT r.match_id, r.player_id, CONCAT('g:', UPPER(LEFT(SHA2(UPPER(r.nickname), 256), 32))), r.character_id
FROM match_results r LEFT JOIN match_players p USING (match_id, player_id)
WHERE p.player_id IS NULL;

CREATE OR REPLACE VIEW ranking AS
    SELECT p.player_key, MAX(r.nickname) AS nickname, SUM(r.points) AS total_points, COUNT(*) AS games_played
    FROM match_results r JOIN match_players p USING (match_id, player_id)
    GROUP BY p.player_key;
