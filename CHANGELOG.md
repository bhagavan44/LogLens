# Changelog

## [1.8.0](https://github.com/bhagavan44/LogLens/compare/v1.7.0...v1.8.0) (2027-01-02)


### Features

* choose the encoding of a log and detect UTF-16 without a BOM ([#98](https://github.com/bhagavan44/LogLens/issues/98)) ([0d7ba4b](https://github.com/bhagavan44/LogLens/commit/0d7ba4b5a7ad22edc23ef2c85eecd791ae9a4084))
* read log4net XML logs ([#106](https://github.com/bhagavan44/LogLens/issues/106)) ([6f40d21](https://github.com/bhagavan44/LogLens/commit/6f40d21a5e5a0729d48d02d457cc62ce855f1f4b))
* read Microsoft.Extensions.Logging console logs ([#105](https://github.com/bhagavan44/LogLens/issues/105)) ([90d8abe](https://github.com/bhagavan44/LogLens/commit/90d8abe7db9f583c409a062f77936b49643521fc)), refs [#84](https://github.com/bhagavan44/LogLens/issues/84)

## [1.7.0](https://github.com/bhagavan44/LogLens/compare/v1.6.1...v1.7.0) (2026-12-31)


### Features

* search for plain text in the query bar ([#99](https://github.com/bhagavan44/LogLens/issues/99)) ([5b40704](https://github.com/bhagavan44/LogLens/commit/5b407040f05ad473590aef57cc11c401ecc99ed3))


### Bug Fixes

* follow every file of a rolling log, and only those ([#96](https://github.com/bhagavan44/LogLens/issues/96)) ([6b52628](https://github.com/bhagavan44/LogLens/commit/6b52628735cae8e20d52952e8b3c5f4b8b345d3a))
* keep the events of a log that is rotated by renaming ([#97](https://github.com/bhagavan44/LogLens/issues/97)) ([a308526](https://github.com/bhagavan44/LogLens/commit/a308526c83d7c82110185689e37268017732af19))

## [1.6.1](https://github.com/bhagavan44/LogLens/compare/v1.6.0...v1.6.1) (2026-12-30)


### Bug Fixes

* keep following a log that Windows refuses while it is being deleted ([#78](https://github.com/bhagavan44/LogLens/issues/78)) ([b8c60e5](https://github.com/bhagavan44/LogLens/commit/b8c60e5c38269332349d1396c96052e1fe99fae0))


### Documentation

* split the user guide and add platform installation instructions ([#75](https://github.com/bhagavan44/LogLens/issues/75)) ([ea5f582](https://github.com/bhagavan44/LogLens/commit/ea5f58237d2e0c5d22297e3b89e10c80d8f63bd6))

## [1.6.0](https://github.com/bhagavan44/LogLens/compare/v1.5.1...v1.6.0) (2026-12-29)


### Features

* add a Debian package and a macOS disk image ([#73](https://github.com/bhagavan44/LogLens/issues/73)) ([b685dfb](https://github.com/bhagavan44/LogLens/commit/b685dfba36996977849e7edc8c742ba419bd6421))

## [1.5.1](https://github.com/bhagavan44/LogLens/compare/v1.5.0...v1.5.1) (2026-12-28)


### Documentation

* remove the code signing policy ([#67](https://github.com/bhagavan44/LogLens/issues/67)) ([faa859a](https://github.com/bhagavan44/LogLens/commit/faa859a86f44b1da2348cc47a5692f6fa6443445))

## [1.5.0](https://github.com/bhagavan44/LogLens/compare/v1.4.1...v1.5.0) (2026-12-28)


### Features

* add high-contrast themes to the Avalonia app ([adac027](https://github.com/bhagavan44/LogLens/commit/adac027772d6e6e514ffa8fdb198d594a015d683)), refs [#63](https://github.com/bhagavan44/LogLens/issues/63)
* add the event grid for Linux and macOS ([b6ba636](https://github.com/bhagavan44/LogLens/commit/b6ba63607c10f4f8261f460dc9508cf021880c16)), refs [#57](https://github.com/bhagavan44/LogLens/issues/57)
* add the layout, keyboard cursor and texts of the timeline ([82c4481](https://github.com/bhagavan44/LogLens/commit/82c4481a605e81022cd44e029027bbec7c92e2ea)), refs [#60](https://github.com/bhagavan44/LogLens/issues/60)
* add the logic of tab dragging and the open-folder dialog ([e8aa49f](https://github.com/bhagavan44/LogLens/commit/e8aa49f2880baed470243c95604887a1bc90f417)), refs [#59](https://github.com/bhagavan44/LogLens/issues/59)
* add the view-model of the remote host dialog ([e54e94b](https://github.com/bhagavan44/LogLens/commit/e54e94b520be824a47fb3ee531561f9dd7ce10f2)), refs [#62](https://github.com/bhagavan44/LogLens/issues/62)
* add the view-model of the settings dialog ([af6fe54](https://github.com/bhagavan44/LogLens/commit/af6fe5422013f1b87e5671d678aef7aaaf512028)), refs [#61](https://github.com/bhagavan44/LogLens/issues/61)
* compare local paths by case on Linux ([e0d535e](https://github.com/bhagavan44/LogLens/commit/e0d535e73b27dc4d2176de42628f82bee075b1d4)), refs [#55](https://github.com/bhagavan44/LogLens/issues/55)
* describe the Open with registration and open folders on every platform ([a2f6156](https://github.com/bhagavan44/LogLens/commit/a2f615650b4a8796e3ba290892c07c12115ef5a1)), refs [#61](https://github.com/bhagavan44/LogLens/issues/61)
* elect one instance per user and display on Unix ([ddb630f](https://github.com/bhagavan44/LogLens/commit/ddb630ff5a6c2843e38deac750fa412d86c8fca9)), refs [#55](https://github.com/bhagavan44/LogLens/issues/55)
* filter, find and event details on Linux and macOS ([566a697](https://github.com/bhagavan44/LogLens/commit/566a697026aaf16129b51e2110b869cbc80d76b5)), refs [#58](https://github.com/bhagavan44/LogLens/issues/58)
* make a folder scan cancellable and follow links to logs ([baeb8bf](https://github.com/bhagavan44/LogLens/commit/baeb8bf80aeb1f5af0d1d6c2b0d137b4c4940e4f)), refs [#59](https://github.com/bhagavan44/LogLens/issues/59)
* menu bar, shortcuts and opened files as macOS and Linux expect them ([f259714](https://github.com/bhagavan44/LogLens/commit/f2597149328d3b35094988cb8d1e9d0ca6e172c1)), refs [#63](https://github.com/bhagavan44/LogLens/issues/63)
* open logs from remote hosts on Linux and macOS ([9ee11db](https://github.com/bhagavan44/LogLens/commit/9ee11dbee6fa9116609602c9b115f75a2403f920)), refs [#62](https://github.com/bhagavan44/LogLens/issues/62)
* register LogLens for Open with on Linux ([efa4a55](https://github.com/bhagavan44/LogLens/commit/efa4a55a7a2825d07c38f2bcbc65d25dc3956f7d)), refs [#63](https://github.com/bhagavan44/LogLens/issues/63)
* replace the WinUI app with the Avalonia app on Windows ([6aa57d1](https://github.com/bhagavan44/LogLens/commit/6aa57d14a859a91f1c25b88b5a2ef3fec61aab45))
* report the progress of an export and list the open files ([f4a4171](https://github.com/bhagavan44/LogLens/commit/f4a4171c176e82efafa88aa27ef9b64c30631719)), refs [#60](https://github.com/bhagavan44/LogLens/issues/60)
* say which host is being connected and ask once per login ([9110306](https://github.com/bhagavan44/LogLens/commit/9110306e1d50942448631d73c0bc0a4bf1eefcd6)), refs [#62](https://github.com/bhagavan44/LogLens/issues/62)
* settings, first-run hints and help on Linux and macOS ([ba2fd44](https://github.com/bhagavan44/LogLens/commit/ba2fd44fca6d40bd3928f0470a2e41f19b8e072f)), refs [#61](https://github.com/bhagavan44/LogLens/issues/61)
* share one sign-in per SSH login and let it be cancelled ([d66c1f4](https://github.com/bhagavan44/LogLens/commit/d66c1f425b409baf785a36a972ddb7f4a56fe735)), refs [#62](https://github.com/bhagavan44/LogLens/issues/62)
* show an open log in the event grid on Linux and macOS ([da55c3c](https://github.com/bhagavan44/LogLens/commit/da55c3c2e7b843843691efd7ad9c8d45d064ebd0)), refs [#57](https://github.com/bhagavan44/LogLens/issues/57)
* start LogLens on Linux and macOS ([425e5c1](https://github.com/bhagavan44/LogLens/commit/425e5c1e0763ad6fbbcd03291894d295483cdd91)), refs [#56](https://github.com/bhagavan44/LogLens/issues/56)
* tabs, menus, dialogs and folders on Linux and macOS ([b3e6342](https://github.com/bhagavan44/LogLens/commit/b3e63427a024f6117c702c131c89bf1c9665d950)), refs [#59](https://github.com/bhagavan44/LogLens/issues/59)
* timeline, statistics, bookmarks and export on Linux and macOS ([7b1e934](https://github.com/bhagavan44/LogLens/commit/7b1e9342c0c027fd85e5dde37c82e55149b4a693)), refs [#60](https://github.com/bhagavan44/LogLens/issues/60)
* use the XDG and macOS profile folders and keep them private ([f70b998](https://github.com/bhagavan44/LogLens/commit/f70b9988c99dcc1bda9b542f68c541b7b798e3ed)), refs [#55](https://github.com/bhagavan44/LogLens/issues/55)
* warn when bookmarks can't be saved on Linux and macOS ([42327c3](https://github.com/bhagavan44/LogLens/commit/42327c32d637c77c7a917aa1f54e5fa74a1cfc3d)), refs [#60](https://github.com/bhagavan44/LogLens/issues/60)
* write exported files without risk to what is there ([837bf0f](https://github.com/bhagavan44/LogLens/commit/837bf0f8159a1baf82123d0831858c6a629400e9)), refs [#60](https://github.com/bhagavan44/LogLens/issues/60)


### Bug Fixes

* bring the window to the front on X11 when a second launch opens a file ([acc7c33](https://github.com/bhagavan44/LogLens/commit/acc7c338d100349695810e49050a51d657883127)), refs [#63](https://github.com/bhagavan44/LogLens/issues/63)
* draw buttons as lightly as the Windows app does ([93f9494](https://github.com/bhagavan44/LogLens/commit/93f9494b08ef08b219aeba408e036041301fd73e)), refs [#65](https://github.com/bhagavan44/LogLens/issues/65)
* expand ~ in a key file path with the separators of the system ([60078a0](https://github.com/bhagavan44/LogLens/commit/60078a0379d97317414293a0155e768bfda8a984))
* follow rolled and rotated logs on Linux ([eb691c0](https://github.com/bhagavan44/LogLens/commit/eb691c0ad4f886fa0bcfc55ea716bfabc0b81484)), refs [#55](https://github.com/bhagavan44/LogLens/issues/55)
* keep restored tabs of an unreachable host in the session ([084e63d](https://github.com/bhagavan44/LogLens/commit/084e63dd9ff5448aba05bc3fd5bc3f414c427cbe)), refs [#65](https://github.com/bhagavan44/LogLens/issues/65)
* keep the column labels in place when the list is resized ([2db1393](https://github.com/bhagavan44/LogLens/commit/2db1393c54495f2cb5755f6a31199e3ff91b9833)), refs [#58](https://github.com/bhagavan44/LogLens/issues/58)
* keep the line of a bookmark while its event is read again ([80725e2](https://github.com/bhagavan44/LogLens/commit/80725e2c57d3cc7c6723388f06360ba0bc945027)), refs [#60](https://github.com/bhagavan44/LogLens/issues/60)
* keep the message column in a narrow list on Linux and macOS ([5ca4218](https://github.com/bhagavan44/LogLens/commit/5ca4218596edb14decf9140558618a47cfa3515b)), refs [#65](https://github.com/bhagavan44/LogLens/issues/65)
* name the text boxes inside number and editable list controls ([f66e47f](https://github.com/bhagavan44/LogLens/commit/f66e47f4613951bd5a26a03ff82e3ffc746d4553)), refs [#65](https://github.com/bhagavan44/LogLens/issues/65)
* offer Windows shares only on Windows ([2a550d7](https://github.com/bhagavan44/LogLens/commit/2a550d7dd73373ea82dd2c2c2042b06d294d63f4)), refs [#55](https://github.com/bhagavan44/LogLens/issues/55)
* open a dropped folder with its files and untick a large folder quickly ([c02d7b4](https://github.com/bhagavan44/LogLens/commit/c02d7b48b4c001f8c4b7e2ea9566965eaefe2a56)), refs [#65](https://github.com/bhagavan44/LogLens/issues/65)
* open logs without locking them on Linux and macOS ([dccee1d](https://github.com/bhagavan44/LogLens/commit/dccee1dc1d7cc40112498dc8e29978bfee7c5f6c)), refs [#55](https://github.com/bhagavan44/LogLens/issues/55)
* size the time column to the log font on Linux and macOS ([67d0acf](https://github.com/bhagavan44/LogLens/commit/67d0acf9dc2891680b9212da6c89bab4af3950d0)), refs [#61](https://github.com/bhagavan44/LogLens/issues/61)
* start without ICU and name a missing library on Linux ([e303e98](https://github.com/bhagavan44/LogLens/commit/e303e9895433cbc660183b976ec2436016e241a0)), refs [#64](https://github.com/bhagavan44/LogLens/issues/64)


### Performance

* release the memory left from reading a large log on Linux and macOS ([7a7b311](https://github.com/bhagavan44/LogLens/commit/7a7b31107bc000f8a09abbf2753870691bb43870)), refs [#65](https://github.com/bhagavan44/LogLens/issues/65)


### Refactoring

* keep the desktop entry and the MIME type in files ([a0eed7d](https://github.com/bhagavan44/LogLens/commit/a0eed7dea133e0c75a03de20c6c8b2d5ab8a4ab2)), refs [#64](https://github.com/bhagavan44/LogLens/issues/64)
* move saved-filter edits and long-text cuts to the shared layers ([6af2bf9](https://github.com/bhagavan44/LogLens/commit/6af2bf94085c7639809168196bc95e76e8f0e6bb)), refs [#58](https://github.com/bhagavan44/LogLens/issues/58)
* move the text of grid rows and headers to Core ([7cdbad2](https://github.com/bhagavan44/LogLens/commit/7cdbad2a19080aa208f07acc6e4f30ff1ae4e1fb)), refs [#57](https://github.com/bhagavan44/LogLens/issues/57)
* put Open with registration behind an interface ([a93f25e](https://github.com/bhagavan44/LogLens/commit/a93f25e0eba3bf8406f2767b63b88702e0640565)), refs [#55](https://github.com/bhagavan44/LogLens/issues/55)


### Documentation

* describe Linux and macOS parity, measurements and open items ([e080aae](https://github.com/bhagavan44/LogLens/commit/e080aaedc1b640205dbf9f4ec654aece7c90a3e5)), refs [#65](https://github.com/bhagavan44/LogLens/issues/65)
* describe remote hosts on Linux and macOS ([512e1ad](https://github.com/bhagavan44/LogLens/commit/512e1ad32040f1b53ad1443dad13a53aaa11c9d2)), refs [#62](https://github.com/bhagavan44/LogLens/issues/62)
* describe tabs and dialogs on Linux and macOS ([0d3a1dc](https://github.com/bhagavan44/LogLens/commit/0d3a1dcfa75800431a9e43baacc4b696b241c0f9)), refs [#59](https://github.com/bhagavan44/LogLens/issues/59)
* describe the front end for Linux and macOS ([b4f5240](https://github.com/bhagavan44/LogLens/commit/b4f5240c8af486744db9ebcccc79377622bc7fe9)), refs [#56](https://github.com/bhagavan44/LogLens/issues/56)
* describe the integration with the Linux and macOS desktops ([9c06a3b](https://github.com/bhagavan44/LogLens/commit/9c06a3bb831e57f8fd794343edbaf99d91b79e65)), refs [#63](https://github.com/bhagavan44/LogLens/issues/63)
* describe the Linux and macOS packages ([ea98ebf](https://github.com/bhagavan44/LogLens/commit/ea98ebff1b5ecbf7243baca27a6d4b4c9fd315ef)), refs [#64](https://github.com/bhagavan44/LogLens/issues/64)
* describe the settings on Linux and macOS ([bc3fb1e](https://github.com/bhagavan44/LogLens/commit/bc3fb1e751e82cdaf1ab19c46812dd24a9a694fb)), refs [#61](https://github.com/bhagavan44/LogLens/issues/61)
* list what the log view on Linux and macOS can do ([6fa51e3](https://github.com/bhagavan44/LogLens/commit/6fa51e38d6f550c3758968935a3ed5e7092fc336)), refs [#58](https://github.com/bhagavan44/LogLens/issues/58)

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
