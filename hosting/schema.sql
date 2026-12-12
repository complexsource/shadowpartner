CREATE TABLE IF NOT EXISTS players (
 id CHAR(16) PRIMARY KEY, name VARCHAR(16) NOT NULL, avatar TINYINT DEFAULT 0, save MEDIUMTEXT, rev INT DEFAULT 0,
 login INT DEFAULT -1, streak INT DEFAULT 0, loginTotal INT DEFAULT 0,
 recovery CHAR(64) UNIQUE, recoveryUntil BIGINT, invite CHAR(64) UNIQUE, inviteUntil BIGINT,
 created BIGINT, lastSeen BIGINT, hidden TINYINT NOT NULL DEFAULT 0,
 INDEX activity(lastSeen), INDEX creation(created), INDEX by_name(name)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS sessions (
 hash CHAR(64) PRIMARY KEY,id CHAR(16) NOT NULL, expires BIGINT NOT NULL, INDEX expired(expires),
 FOREIGN KEY(id) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS access_checks (
 nonce CHAR(64) PRIMARY KEY, browser CHAR(64) NOT NULL UNIQUE, device CHAR(64) NOT NULL,
 ticket CHAR(64) UNIQUE, subject CHAR(64), confirmed BIGINT, country CHAR(2) NOT NULL,
 threshold TINYINT NOT NULL, revision INT UNSIGNED NOT NULL, notice INT NOT NULL,
 expires BIGINT NOT NULL, INDEX expired(expires), INDEX by_subject(subject)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS online_access (
 session_hash CHAR(64) PRIMARY KEY, subject CHAR(64) NOT NULL, authority CHAR(64) NOT NULL,
 country CHAR(2) NOT NULL, threshold TINYINT NOT NULL, revision INT UNSIGNED NOT NULL,
 notice INT NOT NULL, expires BIGINT NOT NULL, INDEX expired(expires), INDEX by_subject(subject),
 FOREIGN KEY(session_hash) REFERENCES sessions(hash) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS access_revocations (
 subject CHAR(64) PRIMARY KEY, revoked BIGINT NOT NULL
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS providers (
 provider VARCHAR(10), sub CHAR(64), id CHAR(16) NOT NULL, PRIMARY KEY(provider,sub), UNIQUE(provider,id),
 FOREIGN KEY(id) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS friends (
 a CHAR(16), b CHAR(16), confirmed TINYINT DEFAULT 0, PRIMARY KEY(a,b),
 FOREIGN KEY(a) REFERENCES players(id) ON DELETE CASCADE, FOREIGN KEY(b) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS scores (
 id CHAR(16), level TINYINT, mode TINYINT, kind VARCHAR(10), period INT, points INT, ms INT, tape MEDIUMTEXT,
 fast TINYINT, version INT, PRIMARY KEY(id,level,mode,kind,period,fast,version),
 INDEX category(version,kind,period,mode,level,fast,points), FOREIGN KEY(id) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS challenges (
 sender CHAR(16), recipient CHAR(16), level TINYINT, mode TINYINT, points INT, ms INT, tape MEDIUMTEXT,
 expires BIGINT, version INT, PRIMARY KEY(sender,recipient,level,mode), INDEX expired(expires),
 FOREIGN KEY(sender) REFERENCES players(id) ON DELETE CASCADE, FOREIGN KEY(recipient) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS wins (
 id CHAR(16), day INT, level TINYINT, kind VARCHAR(10), clean TINYINT, echo TINYINT, PRIMARY KEY(id,day,level,kind),
 INDEX played(day,level), FOREIGN KEY(id) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS admin_sessions (
 hash CHAR(64) PRIMARY KEY, fingerprint CHAR(64) NOT NULL, expires BIGINT NOT NULL, INDEX expired(expires)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS moderation (
 seq BIGINT AUTO_INCREMENT PRIMARY KEY, player CHAR(16), atTime BIGINT NOT NULL, hidden TINYINT NOT NULL, reason VARCHAR(140) NOT NULL,
 FOREIGN KEY(player) REFERENCES players(id) ON DELETE SET NULL
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS moderation_actors (
 seq BIGINT PRIMARY KEY, operator_id VARCHAR(48) NOT NULL,
 FOREIGN KEY(seq) REFERENCES moderation(seq)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS mail_cooldowns (
 recipient CHAR(64) PRIMARY KEY, available BIGINT NOT NULL, INDEX available_at(available)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS sign_in_codes (
 digest CHAR(64) PRIMARY KEY, provider VARCHAR(10) NOT NULL, subject CHAR(64), session_hash CHAR(64) NOT NULL,
 expires BIGINT NOT NULL, INDEX expired(expires), FOREIGN KEY(session_hash) REFERENCES sessions(hash) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS login_codes (
 hash CHAR(64) PRIMARY KEY, provider VARCHAR(10), sub CHAR(64), expires BIGINT NOT NULL, INDEX expired(expires)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS google_signin_attempts (
 digest CHAR(64) PRIMARY KEY, device CHAR(64) NOT NULL, subject CHAR(64), expires BIGINT NOT NULL,
 INDEX expired(expires)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS player_registration (
 username VARCHAR(20) CHARACTER SET ascii COLLATE ascii_general_ci PRIMARY KEY,
 details TEXT NOT NULL, guest_digest CHAR(64) UNIQUE, player_id CHAR(16) UNIQUE,
 FOREIGN KEY(player_id) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS guest_save_sessions (
 session_hash CHAR(64) PRIMARY KEY, FOREIGN KEY(session_hash) REFERENCES sessions(hash) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS google_return_flow (
 device CHAR(64) PRIMARY KEY, platform VARCHAR(8) NOT NULL, expires BIGINT NOT NULL, INDEX expired(expires)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS google_profile_defaults (
 player_id CHAR(16) PRIMARY KEY,details TEXT NOT NULL,
 FOREIGN KEY(player_id) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS google_pending_defaults (
 digest CHAR(64) PRIMARY KEY,details TEXT NOT NULL,expires BIGINT NOT NULL,INDEX expired(expires)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS google_save_sessions (
 session_hash CHAR(64) PRIMARY KEY, FOREIGN KEY(session_hash) REFERENCES sessions(hash) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS launch_policy (
 id TINYINT PRIMARY KEY, revision INT UNSIGNED NOT NULL, settings TEXT NOT NULL
) ENGINE=InnoDB;
INSERT IGNORE INTO launch_policy(id,revision,settings) VALUES
 (1,0,'{"countries":[],"minimumAge":18,"accounts":false,"social":false,"events":false}');
CREATE TABLE IF NOT EXISTS launch_history (
 revision INT UNSIGNED PRIMARY KEY, operator_id VARCHAR(48) NOT NULL, changed_at BIGINT NOT NULL,
 previous_settings TEXT NOT NULL, settings TEXT NOT NULL, reason VARCHAR(140) NOT NULL
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS player_sharing (
 id CHAR(16) PRIMARY KEY, revision INT UNSIGNED NOT NULL, notice INT UNSIGNED NOT NULL,
 social TINYINT NOT NULL, rankings TINYINT NOT NULL,
 FOREIGN KEY(id) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS sharing_history (
 id CHAR(16), revision INT UNSIGNED, notice INT UNSIGNED NOT NULL, changed_at BIGINT NOT NULL,
 social TINYINT NOT NULL, rankings TINYINT NOT NULL, PRIMARY KEY(id,revision),
 FOREIGN KEY(id) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS player_blocks (
 owner CHAR(16), blocked CHAR(16), created BIGINT NOT NULL, PRIMARY KEY(owner,blocked),
 FOREIGN KEY(owner) REFERENCES players(id) ON DELETE CASCADE,
 FOREIGN KEY(blocked) REFERENCES players(id) ON DELETE CASCADE
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS player_reports (
 ticket BIGINT AUTO_INCREMENT PRIMARY KEY, reporter CHAR(16), subject CHAR(16),
 category VARCHAR(20) NOT NULL, submitted BIGINT NOT NULL, status VARCHAR(12) NOT NULL DEFAULT 'open',
 reviewed BIGINT, reviewer VARCHAR(48), decision VARCHAR(140),
 INDEX report_queue(status,submitted), INDEX abuse_limit(reporter,submitted),
 FOREIGN KEY(reporter) REFERENCES players(id) ON DELETE SET NULL,
 FOREIGN KEY(subject) REFERENCES players(id) ON DELETE SET NULL
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS admin_recovery_used (
 digest CHAR(64) PRIMARY KEY, used_at BIGINT NOT NULL
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS admin_activity (
 seq BIGINT AUTO_INCREMENT PRIMARY KEY, operator_id VARCHAR(48) NOT NULL,
 action VARCHAR(32) NOT NULL, occurred BIGINT NOT NULL, INDEX recent(operator_id,occurred)
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS admin_mfa (
 operator_id VARCHAR(48) PRIMARY KEY, last_step BIGINT NOT NULL
) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS admin_mail_test (
 id TINYINT PRIMARY KEY, reference VARCHAR(24) NOT NULL, operator_id VARCHAR(48) NOT NULL,
 started BIGINT NOT NULL, outcome VARCHAR(16) NOT NULL, detail VARCHAR(96) NOT NULL
) ENGINE=InnoDB;
