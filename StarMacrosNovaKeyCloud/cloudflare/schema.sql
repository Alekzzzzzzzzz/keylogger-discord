-- StarMacrosNovaKeyCloud · D1 schema
-- Apply with: wrangler d1 execute star-macros-key --remote --file=schema.sql

CREATE TABLE IF NOT EXISTS keys (
  key        TEXT PRIMARY KEY,
  issued_at  TEXT NOT NULL,
  expires_at TEXT NOT NULL,
  revoked    INTEGER NOT NULL DEFAULT 0,
  ip_hash    TEXT NOT NULL DEFAULT ''
);

CREATE INDEX IF NOT EXISTS idx_keys_expires ON keys(expires_at);
CREATE INDEX IF NOT EXISTS idx_keys_issued  ON keys(issued_at);

CREATE TABLE IF NOT EXISTS starts (
  token      TEXT PRIMARY KEY,
  created_at INTEGER NOT NULL,
  expires_at INTEGER NOT NULL,
  used       INTEGER NOT NULL DEFAULT 0,
  ip_hash    TEXT NOT NULL DEFAULT ''
);

CREATE INDEX IF NOT EXISTS idx_starts_expires ON starts(expires_at);

CREATE TABLE IF NOT EXISTS rate_log (
  id         INTEGER PRIMARY KEY AUTOINCREMENT,
  bucket     TEXT NOT NULL,
  ip_hash    TEXT NOT NULL,
  created_at INTEGER NOT NULL
);

CREATE INDEX IF NOT EXISTS idx_rate_log_lookup ON rate_log(bucket, ip_hash, created_at);
CREATE INDEX IF NOT EXISTS idx_rate_log_time   ON rate_log(created_at);
