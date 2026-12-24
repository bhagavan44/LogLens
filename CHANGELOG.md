# Changelog

## [1.4.1](https://github.com/bhagavan44/LogLens/compare/v1.4.0...v1.4.1) (2026-12-24)


### Bug Fixes

* harden grid wheel input and high-contrast selection ([#44](https://github.com/bhagavan44/LogLens/issues/44)) ([b884eaa](https://github.com/bhagavan44/LogLens/commit/b884eaa9e9a0cbc51f6626dc09464a583c77d4d1))

## [1.4.0](https://github.com/bhagavan44/LogLens/compare/v1.3.0...v1.4.0) (2026-12-24)


### Features

* query suggestions, single event view and design review fixes ([#50](https://github.com/bhagavan44/LogLens/issues/50)) ([da81d8f](https://github.com/bhagavan44/LogLens/commit/da81d8f660bb3f9962a41624461a6f1a7bc29cb6))


### Documentation

* add the LogLens code signing policy ([#47](https://github.com/bhagavan44/LogLens/issues/47)) ([1e2453e](https://github.com/bhagavan44/LogLens/commit/1e2453ec3e7a1d8ae332576a083aec95e5352796))

## [1.3.0](https://github.com/bhagavan44/LogLens/compare/v1.2.4...v1.3.0) (2026-12-21)


### Features

* severity row tints, level stripe and live tail colour ([#43](https://github.com/bhagavan44/LogLens/issues/43)) ([c04a8db](https://github.com/bhagavan44/LogLens/commit/c04a8dbe9589324b7db1c461615ec8a15fc7893c))

## [1.2.4](https://github.com/bhagavan44/LogLens/compare/v1.2.3...v1.2.4) (2026-12-10)


### Bug Fixes

* compare SFTP file paths case-sensitively ([#38](https://github.com/bhagavan44/LogLens/issues/38)) ([347aa35](https://github.com/bhagavan44/LogLens/commit/347aa3546a2ddeb25245331bac6641cbc45b3b0b))
* stop the remote host filter from clearing itself while typing ([#30](https://github.com/bhagavan44/LogLens/issues/30)) ([90af69e](https://github.com/bhagavan44/LogLens/commit/90af69e87380dc6d477548fb45b7dfdeeae07239))

## [1.2.3](https://github.com/bhagavan44/LogLens/compare/v1.2.2...v1.2.3) (2026-12-05)


### Performance

* reduce the memory a loaded log takes ([#27](https://github.com/bhagavan44/LogLens/issues/27)) ([b4d617a](https://github.com/bhagavan44/LogLens/commit/b4d617a16d1cb71cea95d284b4b19277b92297a3))

## [1.2.2](https://github.com/bhagavan44/LogLens/compare/v1.2.1...v1.2.2) (2026-12-03)


### Bug Fixes

* end an open that fails unexpectedly instead of hanging ([#26](https://github.com/bhagavan44/LogLens/issues/26)) ([35ae472](https://github.com/bhagavan44/LogLens/commit/35ae472f7f55e0ffd243a01fea2c19029a7e0b7f))
* stop slow regular expressions from stalling a log ([#25](https://github.com/bhagavan44/LogLens/issues/25)) ([8204f17](https://github.com/bhagavan44/LogLens/commit/8204f173bf0c85ce5f56c51a482c3b1f543dfc8d))


### Documentation

* describe the released state instead of early development ([#28](https://github.com/bhagavan44/LogLens/issues/28)) ([4d58860](https://github.com/bhagavan44/LogLens/commit/4d58860f40a9eda5e49446eecb76628ccc138f09))

## [1.2.1](https://github.com/bhagavan44/LogLens/compare/v1.2.0...v1.2.1) (2026-11-29)


### Bug Fixes

* outline the selected tab in the accent colour ([#24](https://github.com/bhagavan44/LogLens/issues/24)) ([f08579d](https://github.com/bhagavan44/LogLens/commit/f08579dfb222a1c07905806ae6e6213088f8eec5))
* reduce gap between menu bar and filter bar ([#23](https://github.com/bhagavan44/LogLens/issues/23)) ([8303811](https://github.com/bhagavan44/LogLens/commit/83038112c16b5c5a1c4f32b84afb9f70e0d250d2))

## [1.2.0](https://github.com/bhagavan44/LogLens/compare/v1.1.0...v1.2.0) (2026-11-25)


### Features

* filter and duplicate remote hosts ([#18](https://github.com/bhagavan44/LogLens/issues/18)) ([3a0fb28](https://github.com/bhagavan44/LogLens/commit/3a0fb288b883599102b98126a3f2e67967ba4114))
* open logs from remote hosts, --merge, pause shortcut (v1.x) ([#16](https://github.com/bhagavan44/LogLens/issues/16)) ([64d40d5](https://github.com/bhagavan44/LogLens/commit/64d40d5489001364d0f92058709901320e9e506a))
* read NLog, log4net and regular expression formats (v1.x) ([#15](https://github.com/bhagavan44/LogLens/issues/15)) ([61bf4ac](https://github.com/bhagavan44/LogLens/commit/61bf4acce7738d86b6bcc9d0b4bfbb67d0b4a8c6))

## [1.1.0](https://github.com/bhagavan44/LogLens/compare/v1.0.0...v1.1.0) (2026-11-24)


### Features

* add filters, find, query bar and go to (v0.2) ([#6](https://github.com/bhagavan44/LogLens/issues/6)) ([9e74b79](https://github.com/bhagavan44/LogLens/commit/9e74b79e26cfdf00ad1d4b5712d2653eb7ca61f7))
* add live logs: background load, tail, rolling files, single instance, recent files and session (v0.3) ([#8](https://github.com/bhagavan44/LogLens/issues/8)) ([9f51ac2](https://github.com/bhagavan44/LogLens/commit/9f51ac2e7810269927ac157af6afa6741cea6839))
* add many logs: tabs, open folder, merge view, bookmarks and find all (v0.4) ([#9](https://github.com/bhagavan44/LogLens/issues/9)) ([4d7259c](https://github.com/bhagavan44/LogLens/commit/4d7259c4f486b342315059fe49944a2e878e5b7f))
* add settings, hide rules, saved filters, Open with, diagnostics and accessibility pass (v1.0) ([#13](https://github.com/bhagavan44/LogLens/issues/13)) ([3429039](https://github.com/bhagavan44/LogLens/commit/3429039a58b7c497954226daef68825ae18d1d63))
* add the Context column, Properties tab, Format menu and template editor ([b25a70f](https://github.com/bhagavan44/LogLens/commit/b25a70fa8753f91fc436b48c782a793487746982))
* add timeline, statistics, export and view options (v0.5) ([#10](https://github.com/bhagavan44/LogLens/issues/10)) ([eb2aeb3](https://github.com/bhagavan44/LogLens/commit/eb2aeb386884c432a8db89034daa84d5ddf9a130))
* export message templates and properties in JSON lines ([febf0a8](https://github.com/bhagavan44/LogLens/commit/febf0a8bd622d5514956f271ef61bde9b7cffc9e))
* filter on properties and message templates in the query bar ([9796174](https://github.com/bhagavan44/LogLens/commit/9796174f421ce91a948ac8aed6dc5fbda8d48587))
* read Serilog CLEF, classic JSON and custom templates with format detection ([b4345f6](https://github.com/bhagavan44/LogLens/commit/b4345f64b1d41586ebf042d5ea4c0130a14b64ee))
* show event properties and choose a log's format in the view-models ([7545ad5](https://github.com/bhagavan44/LogLens/commit/7545ad58be10b78cb5352a8f1dd5eda45c749494))


### Documentation

* describe structured formats and split the formats roadmap row ([68a54af](https://github.com/bhagavan44/LogLens/commit/68a54af4eeb6db8d1415104f4c8fc3dd1805de02))

## 1.0.0 (2026-11-22)


### Features

* add the log event model and the Serilog text format parser ([d3c1185](https://github.com/bhagavan44/LogLens/commit/d3c118516651dad7a86f6b5ab7c9f131d16b9fa7))
* add the WinUI shell with a virtual grid and detail pane ([1cad732](https://github.com/bhagavan44/LogLens/commit/1cad732469c7bb93f8b80b7cf8b8e88971722fd6))
* add view-models for the open log, detail pane and errors ([09a3c7c](https://github.com/bhagavan44/LogLens/commit/09a3c7ca0b609675b23aa01a6676b366cf04a2ac))
* load log files on a worker thread without locking them ([da958d5](https://github.com/bhagavan44/LogLens/commit/da958d5eb7f90168bf2348d2b3190738f183dae1))


### Documentation

* describe opening and browsing logs in the README ([61c4e2b](https://github.com/bhagavan44/LogLens/commit/61c4e2babbf721e0b93a910a07b178cd9e28810c))

## Changelog
