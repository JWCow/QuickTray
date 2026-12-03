# ADR-0001: Pinterest-Style Masonry Grid with Viewport-Windowed GIF Animation

- **Status:** Accepted
- **Date:** 2026-12-03

## Context

QuickTray displays GIFs of mixed orientations (portrait, square, landscape, ultrawide). A uniform-height row grid (`VirtualizingStackPanel` of `UniformGrid` rows) crops portrait/wide GIFs and stretches partial final rows. Switching to a Pinterest-style shortest-column Masonry collage preserves each GIF's natural aspect ratio, but WPF's built-in `VirtualizingStackPanel` does not virtualize variable-height multi-column layouts. Decoding all loaded GIFs simultaneously would push RAM well past QuickTray's ~20–40 MB target.

## Decision

Render `N` vertical column `ItemsControl`s inside a single `ScrollViewer`, placing each GIF into the currently shortest column with height scaled proportionally (`columnWidth * (Height / Width)`). To bound memory without `VirtualizingStackPanel`, drive each tile's `AnimationBehavior.SourceUri` from a viewport-windowed `ActivePreviewUrl` property: only tiles within `viewport ± 1 screen` keep an active URI, while off-screen tiles clear `ActivePreviewUrl` to `null` so `XamlAnimatedGif` releases their decoded frames.

## Consequences

- **Positive:** True uncropped Pinterest-style collage for any aspect ratio; partial final rows never stretch; `ScrollViewer` bottom padding cleanly reveals the final tile; decoded GIF memory stays bounded to the visible window (~20–40 MB).
- **Negative:** Keyboard navigation (`← ↑ ↓ →`) cannot use simple index arithmetic and instead steps within a column (`↑`/`↓`) or finds the closest vertical center (`Y`) in the adjacent column (`←`/`→`).
- **Reversibility:** Moderate — encapsulated inside `GiphyPickerView` and `GiphyGifItem.ActivePreviewUrl`.
