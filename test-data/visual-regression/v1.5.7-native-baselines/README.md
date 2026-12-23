# Bannerlord v1.5.7 installed expectations

Accepted with explicit user approval on 2026-12-23 through the CLI `accept`
command. This note covers three packages, split because Baseline Acceptance
does not mix Capture Profiles:

- `v1.5.7-native-baselines`: nine Native cases.
- `v1.5.7-image-baselines`: scoped conversation and banner-builder images.
- `v1.5.7-sandbox-baselines`: the full quests, army management and kingdom
  policies screens, and the mission quest bar.

Mods are excluded: baselines cover only modules shipped with the game, because
mods change independently of it.

Inputs are in `v1.5.7-scenarios`. The nine Native scenarios follow the current
portable scenarios, with the native Capture Profile and zero bounds tolerance.
Every Diagnostic is an Expected Warning with a reason.

## Differences from v1.4.7

A control run rendered the same scenarios with v1.4.7 Native GUI files and the
same renderer. The SandBox cases are new and were not part of it. Eight of the eleven other cases had identical structure and Key Bounds.
`standard-dropdown`, `option-item` and `options` differ because the game changed:

- Dropdown items use `DropdownItemButtonWidget` instead of `ButtonWidget`.
- Grouped option pages reduce their bottom margin from 200 to 100.

Other differences from the older installed packages come from renderer changes
made since those were accepted. Pixels remain NotRun.

## Known limits

- `sandbox-quests` hides the task checkmarks through `WidgetStates`, as the game
  does for these values. The preview does not derive that state, and it leaves the
  selected "Sort by" text empty.
- `sandbox-army-screen` uses white ovals for portraits, and its "Key" placeholders
  overlap some button labels.
