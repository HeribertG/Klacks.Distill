// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

// Linux part of the lifetime binding: no core dump, not dumpable, own process group and umask 077 before anything else runs.

package lifetime

import "syscall"

const (
	privateUmask = 0o077
	WatchParent  = true

	prSetDumpable = 4
)

// Prepare runs as the first action: no core file (RLIMIT_CORE 0/0) and the dumpable flag off (no ptrace attach or memory read
// by another process of the same user, no core dump even if the limit were raised by a parent), own process group, private file
// mode for everything SQLite creates. The keys and the message text are in memory and are not wiped after use; this only closes
// the two ways memory would leave the process on Linux without a privileged reader.
func Prepare() error {
	syscall.Umask(privateUmask)
	if err := syscall.Setrlimit(syscall.RLIMIT_CORE, &syscall.Rlimit{}); err != nil {
		return err
	}
	if _, _, errno := syscall.RawSyscall(syscall.SYS_PRCTL, prSetDumpable, 0, 0); errno != 0 {
		return errno
	}
	return syscall.Setpgid(0, 0)
}
