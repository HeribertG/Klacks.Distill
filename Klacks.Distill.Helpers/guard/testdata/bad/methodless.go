// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package bad

import "fmt"

func methodless[T interface{ ~string }](
	value T,
	anything interface{},
) interface{ fmt.Stringer } {
	_, _ = value, anything
	return nil
}
