-- Copyright (c) 2026 LEHA. Licensed under the MIT License.
-- Canonical SQLite schema for clipsheet.db across Windows and Android.

CREATE TABLE IF NOT EXISTS clips (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    content TEXT NOT NULL,
    content_type TEXT NOT NULL DEFAULT 'text',     -- text | url | image | file
    source_app TEXT NOT NULL DEFAULT '',
    device TEXT NOT NULL DEFAULT 'PC',             -- PC | Android
    created_at INTEGER NOT NULL,                   -- Unix epoch milliseconds
    pinned INTEGER NOT NULL DEFAULT 0,             -- 0 | 1
    category TEXT NOT NULL DEFAULT '',
    sync_status TEXT NOT NULL DEFAULT 'pending',   -- pending | synced | failed
    exported INTEGER NOT NULL DEFAULT 0,           -- 0 | 1
    sort_order INTEGER NOT NULL DEFAULT 0,
    image_path TEXT NOT NULL DEFAULT '',
    last_sync_error TEXT NOT NULL DEFAULT ''
);

CREATE INDEX IF NOT EXISTS idx_clips_created_at ON clips(created_at DESC);
CREATE INDEX IF NOT EXISTS idx_clips_sync_status ON clips(sync_status);
CREATE INDEX IF NOT EXISTS idx_clips_pinned ON clips(pinned DESC, sort_order DESC, created_at DESC);

CREATE TABLE IF NOT EXISTS snippets (
    id INTEGER PRIMARY KEY AUTOINCREMENT,
    title TEXT NOT NULL,
    content TEXT NOT NULL,
    category TEXT NOT NULL DEFAULT 'General',
    created_at INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS categories (
    name TEXT PRIMARY KEY,
    color_hex TEXT NOT NULL DEFAULT '#10B981'
);

INSERT OR IGNORE INTO categories (name, color_hex) VALUES
    ('Work', '#10B981'),
    ('Contacts', '#3B82F6'),
    ('Links', '#8B5CF6'),
    ('Codes', '#F59E0B'),
    ('Notes', '#71717A');
