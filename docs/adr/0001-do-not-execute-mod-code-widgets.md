---
status: accepted
---

# Do Not Execute Mod Code for Widgets

Bannerlord.XmlPreview does not execute third-party mod code. It reproduces standard Gauntlet behavior faithfully, while recognized Code Widgets render with `Partial` status, as their standard base type or as visible placeholders, because loading third-party assemblies would sacrifice determinism, stability, and a clear preview execution boundary.

## Amendment (2026-12-23): render as the standard base type

A Code Widget often only adds behavior to a standard widget, and a placeholder then hides content the preview could show. The preview reads mod assemblies as metadata, never loads them, and follows a class's inheritance to its nearest standard base.

- If that base is `ScrollablePanel`, `ListPanel`, `BrushListPanel`, `GridWidget`, `ButtonWidget`, `TextWidget`, `RichTextWidget`, `EditableTextWidget` or `ScrollbarWidget`, the widget renders as that type. A Diagnostic names both types, and the result stays `Partial` because the custom behavior is missing.
- Any other class, such as a direct `Widget` or `BrushWidget` subclass, keeps its placeholder because it may draw everything itself. So does a class whose base cannot be resolved, or which several modules define with different bases.

A widget that would keep its placeholder shows a loose PNG or JPG instead when exactly one of its attributes resolves to such a path. The path is relative to the module that owns the prefab and cannot leave it. When mod code builds the path, the Preview Scenario supplies the binding. The result stays `Partial`.
