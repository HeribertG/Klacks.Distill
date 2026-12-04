// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

package storefs

import "testing"

func TestPrivateDACL(t *testing.T) {
	me := "S-1-5-21-1-2-3-1001"
	cases := []struct {
		name, sddl     string
		allowInherited bool
		ok             bool
	}{
		{"distill layout", "O:" + me + "D:P(A;OICI;FA;;;" + me + ")(A;OICI;FA;;;SY)", false, true},
		{"read back form with auto-inherited flag", "D:PAI(A;OICI;FA;;;" + me + ")(A;OICI;FA;;;SY)", false, true},
		{"not protected", "D:(A;OICI;FA;;;" + me + ")(A;OICI;FA;;;SY)", false, false},
		{"users can read", "D:P(A;OICI;FA;;;" + me + ")(A;OICI;FR;;;BU)", false, false},
		{"everyone", "D:P(A;OICI;FA;;;" + me + ")(A;;FR;;;WD)", false, false},
		{"administrators", "D:P(A;OICI;FA;;;" + me + ")(A;OICI;FA;;;BA)", false, false},
		{"inherited ace", "D:P(A;OICIID;FA;;;" + me + ")", false, false},
		{"deny is fine", "D:P(D;;FA;;;WD)(A;OICI;FA;;;" + me + ")", false, true},
		{"system only when running as system", "D:P(A;OICI;FA;;;SY)", false, true},
		{"no dacl", "O:SY", false, false},
		{"empty dacl", "D:P", false, false},
		{"file inherits", "D:(A;ID;FA;;;" + me + ")(A;ID;FA;;;SY)", true, true},
		{"file inherits users", "D:(A;ID;FR;;;BU)", true, false},
		{"object allow for everyone", "D:P(A;OICI;FA;;;" + me + ")(OA;;FR;;;WD)", false, false},
		{"conditional allow for everyone", "D:P(A;OICI;FA;;;" + me + ")(XA;;FR;;;WD;(Member_of{SID(WD)}))", false, false},
		{"owner-only trailing sacl", "D:P(A;OICI;FA;;;" + me + ")S:(AU;FA;FA;;;WD)", false, true},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			if got := privateDACL(c.sddl, me, c.allowInherited); got != c.ok {
				t.Fatalf("got %v", got)
			}
		})
	}
}
