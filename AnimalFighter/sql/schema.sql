CREATE DATABASE IF NOT EXISTS animal_fighter CHARACTER SET utf8mb4;
USE animal_fighter;

CREATE TABLE IF NOT EXISTS matches (
    match_id VARCHAR(64) PRIMARY KEY,
    map_id VARCHAR(32) NOT NULL,
    outcome VARCHAR(12) NOT NULL,
    finished_utc DATETIME(6) NOT NULL
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS match_results (
    match_id VARCHAR(64) NOT NULL,
    player_id INT NOT NULL,
    nickname VARCHAR(64) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
    placement INT NOT NULL,
    kills INT NOT NULL,
    remaining_hp INT NOT NULL,
    points INT NOT NULL,
    disconnected BOOLEAN NOT NULL,
    PRIMARY KEY (match_id, player_id),
    FOREIGN KEY (match_id) REFERENCES matches(match_id)
) ENGINE=InnoDB;

CREATE OR REPLACE VIEW ranking AS
    SELECT nickname, SUM(points) AS total_points, COUNT(*) AS games_played
    FROM match_results GROUP BY nickname;
