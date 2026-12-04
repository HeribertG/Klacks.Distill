// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Package sqlitestore opens a store file encrypted at rest (ncruces/go-sqlite3, adiantum VFS, design D14 K1).
// storePath is the file, storeKey the 32-byte key from start; the key is set by PRAGMA, never put into the DSN.
package sqlitestore

import (
	"database/sql"
	"encoding/hex"
	"net/url"
	"strings"

	"github.com/ncruces/go-sqlite3"
	"github.com/ncruces/go-sqlite3/driver"
	_ "github.com/ncruces/go-sqlite3/vfs/adiantum"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
)

const (
	maxOpenConnections = 1
	busyTimeoutMillis  = 10000
	adiantumVFSQuery   = "?vfs=adiantum"
)

func dsn(path string) string {
	return "file:" + (&url.URL{Path: strings.ReplaceAll(path, `\`, "/")}).EscapedPath() + adiantumVFSQuery
}

// Open opens or creates the encrypted store. Errors are mapped to the session's sentinels and never carry the key.
func Open(path string, key []byte) (*sql.DB, error) {
	hexKey := hex.EncodeToString(key)
	db, err := driver.Open(dsn(path), func(c *sqlite3.Conn) error {
		for _, pragma := range []string{
			"PRAGMA hexkey='" + hexKey + "'",
			"PRAGMA busy_timeout=10000",
			"PRAGMA foreign_keys=ON",
			"PRAGMA temp_store=MEMORY",
			"PRAGMA journal_mode=DELETE",
		} {
			if err := c.Exec(pragma); err != nil {
				return err
			}
		}
		return nil
	})
	if err != nil {
		return nil, session.ErrStoreUnreadable
	}
	db.SetMaxOpenConns(maxOpenConnections)
	if err := db.Ping(); err != nil {
		_ = db.Close()
		if strings.Contains(err.Error(), "locked") || strings.Contains(err.Error(), "busy") {
			return nil, session.ErrStoreLocked
		}
		return nil, session.ErrStoreUnreadable
	}
	var count int
	if err := db.QueryRow("SELECT count(*) FROM sqlite_master").Scan(&count); err != nil {
		_ = db.Close()
		return nil, session.ErrStoreUnreadable
	}
	return db, nil
}
