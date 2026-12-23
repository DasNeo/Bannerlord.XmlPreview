# TextWidget children structural baselines

Accepted on 2026-12-10 with explicit user approval. This immutable set starts
from `presentation-portable-baselines` and updates one Structure Only case:

- `options`: the renderer now draws the children of TextWidgets. Ten widget
  snapshots inside button labels and a group title gain their resolved
  properties: the input-key glyphs in the Done/Cancel labels and the group
  collapse indicator. The widget tree is unchanged (933 widgets). All 109 Key
  Bounds stay within the 0.5 pixel portable tolerance, and all 11 Diagnostics
  are expected.

The other eight cases keep their previous accepted expectations. Prior sets are
preserved. The explicit `accept` command verified the candidate's scenario,
structure/layout hashes, completion and Diagnostics before producing this set.
No Reference Screenshots, pixel tolerance or pixel acceptance are included. The
portable Native suite now uses `layout-portable-baselines`.
