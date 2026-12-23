# Slider and fill bar structural baselines

Accepted on 2026-12-23 with explicit user approval. This immutable set starts
from `textwidget-portable-baselines` and updates one Structure Only case:

- `options`: two Key Bounds change; structure and Diagnostics do not.
  - One slider handle moves 31 pixels right. Its position now ignores artwork that
    is wider than the slider
    ([issue 36](https://github.com/DasNeo/Bannerlord.XmlPreview/issues/36)).
  - The video memory fill narrows from 321 to 300 pixels, the width of the bar
    that contains it
    ([issue 34](https://github.com/DasNeo/Bannerlord.XmlPreview/issues/34)).

The other eight cases keep their previous accepted expectations. Prior sets are
preserved. No Reference Screenshots, pixel tolerance or pixel acceptance are
included. The portable Native suite now
uses `wrapping-portable-baselines`.
