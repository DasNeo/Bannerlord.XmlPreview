# Text wrapping structural baselines for Bannerlord v1.5.7

Accepted on 2026-12-23 with explicit user approval through the CLI `accept`
command. This immutable set starts from `v1.5.7-native-baselines` and updates
one Structure Only case:

- `hint-tooltip`: the Key Bounds of `HintInnerPanel` change; structure and
  Diagnostics do not. "Sample Text" now fits on one line, because CoverChildren
  text wraps at its own `MaxWidth` instead of its parent's temporary width. The
  panel changes from 25 x 57 to 70.5 x 19. Found while fixing word wrapping
  ([issue 33](https://github.com/DasNeo/Bannerlord.XmlPreview/issues/33)).

The other eight cases keep their previous accepted expectations. Prior sets are
preserved. No Reference Screenshots, pixel tolerance or pixel acceptance are
included. The installed Native suite uses this set.

Known limit: the panel bounds do not include the text's margins, so the text
extends slightly past the tooltip frame.
