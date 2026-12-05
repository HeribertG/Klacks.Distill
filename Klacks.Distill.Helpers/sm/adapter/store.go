// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package adapter

import (
	"context"
	"database/sql"

	"go.mau.fi/mautrix-signal/pkg/signalmeow/store"
	"go.mau.fi/util/dbutil"

	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/session"
	"github.com/HeribertG/Klacks.Distill/Klacks.Distill.Helpers/core/sqlitestore"
)

const sqliteDialect = "sqlite3"

// openStore opens the account's encrypted store and the signalmeow container on it. The key stays in memory. The returned
// *sql.DB is the one sqlitestore opened (one connection, foreign_keys=ON set in its connection hook), so the container's
// cascading deletes work; the caller closes it.
func openStore(ctx context.Context, path string, key []byte) (*sql.DB, *store.Container, error) {
	db, err := sqlitestore.Open(path, key)
	if err != nil {
		return nil, nil, err
	}
	wrapped, err := dbutil.NewWithDB(db, sqliteDialect)
	if err != nil {
		_ = db.Close()
		return nil, nil, session.ErrStoreUnreadable
	}
	container := store.NewStore(wrapped, dbutil.NoopLogger)
	if err := container.Upgrade(ctx); err != nil {
		_ = db.Close()
		return nil, nil, session.ErrStoreUnreadable
	}
	return db, container, nil
}
