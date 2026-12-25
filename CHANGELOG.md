# Changelog

## 1.1.0

- Renamed the project author and update repository to friendcodes. Existing settings are copied from the old AppData folder on first run.
- Automatic updates: the app now downloads the right package, verifies its checksum and installs it with a restart. Portable copies update in place and installed copies run setup silently.
- Connection reliability: the built in pipe client is tried first, pipes are probed with short timeouts, stale connection events are ignored, and manual disconnect no longer triggers reconnect.
- Lower resource use: settings and preview redraws are debounced, the RPC log only records warnings and errors, the preview image cache is bounded, artwork downloads have size and time limits, media searches use a short cache and the shared thread pool.
- The clock and background work pause while the window is hidden in the tray or minimised.
- Cleaner modern palette with stronger contrast in every theme.
- New appearance options: accent presets and an Apply and restart button.
- Accessibility: visible keyboard focus, Space and Enter support on buttons and switches, screen reader names for fields, and keyboard shortcuts for pages, presets, help and updates.
- Preset list supports Enter to load and Delete to remove the selected preset.
- Fixed layout and spacing of the bottom status bar, the sidebar and form fields.

## 1.0.0

- Added simple and full interface modes.
- Added structured content profiles for games, movies, anime, TV, visual novels, books and software.
- Added preset colour tags and expanded sorting.
- Added GitHub Releases update checks and release channels.
- Added public documentation, contribution guidance and screenshots.
- Added automated portable and installer release packaging.
