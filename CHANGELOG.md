# Changelog

All notable changes to this project are documented here. Format: [Keep a Changelog](https://keepachangelog.com), versioning: [SemVer](https://semver.org).

## [0.3.0](https://github.com/LevyArsOS/custom-twitch-chat-gamebar/compare/v0.2.0...v0.3.0) - 2026-12-09

### Added
- **config:** add VIP, Mod, and Broadcaster highlight schema parity and UI [#16] (635d43c)

## [0.2.0](https://github.com/LevyArsOS/custom-twitch-chat-gamebar/compare/v0.1.1...v0.2.0) - 2026-12-06

### Added
- **packaging:** add AppInstaller auto-updates, in-app banner and signing docs [#11] (05f0fff)
- **config:** add Tier 2+ subscriber GIF schema parity and Game Bar UI controls [#9] (b14f8fa)

### Fixed
- **packaging:** export public .cer when signing with self-signed MSIX_PFX_BASE64 [#11] (063739d)

## [0.1.1](https://github.com/LevyArsOS/custom-twitch-chat-gamebar/compare/v0.1.0...v0.1.1) - 2026-11-24

### Fixed
- **packaging:** build real custom-twitch-chat bundle in CI and enforce --require-real [#6] (63a3ad0)

## [0.1.0] - 2026-11-24

### Added
- **settings:** add desktop configurator mode with web/file import and Twitch OAuth [#1] (1c581f5)

### Fixed
- **app:** marshal async UI updates onto CoreDispatcher thread [#1] (3b5e618)

### Documentation
- add MIT license and bilingual documentation [#1] (50c96ca)

