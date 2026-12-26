# Changelog

## [0.4.0](https://github.com/st0o0/FunkArr/compare/funkarr-v0.3.4...funkarr-v0.4.0) (2026-12-26)


### ⚠ BREAKING CHANGES

* **docker:** run container as non-root and replace PUID/PGID with user
* add Unknown=0 sentinel to all Persistence, Messages, and Api enums

### Features

* add Playwright UI tests with API mocking for all 12 views ([86b0b2c](https://github.com/st0o0/FunkArr/commit/86b0b2c5ade993af1ee0768c7557344ecc954686))
* add slopwatch claude code hook for real-time analysis ([d92ee7e](https://github.com/st0o0/FunkArr/commit/d92ee7e74b31c30cde50ced77ed849bc86c020e0))
* add soak test infrastructure with longtest compose override ([0360a00](https://github.com/st0o0/FunkArr/commit/0360a0054861c65fef9f6c29660a83e41e0654c7))
* add Unknown=0 sentinel to all Persistence, Messages, and Api enums ([ffa75f5](https://github.com/st0o0/FunkArr/commit/ffa75f51ab36b791a27bc91f764c9a757f3e6667))
* add validators for all remaining options types ([efbb09d](https://github.com/st0o0/FunkArr/commit/efbb09d0b06cba1ac0c9f216bce91c7510b38d79))
* add Vitest unit tests, extract view logic into pure utilities ([6472489](https://github.com/st0o0/FunkArr/commit/6472489a904ec19c7771394d7d7fbf92ee994d79))
* **arrapi:** add Newznab filter params, item attributes, error codes ([cf04011](https://github.com/st0o0/FunkArr/commit/cf040113f4e88663dc0fa2f72e60bd9d9eeed1f9))
* **docker:** run container as non-root and replace PUID/PGID with user ([33e5ce5](https://github.com/st0o0/FunkArr/commit/33e5ce5aaf1643040059907d342ec4ede29d01e6))
* **download:** honor SABnzbd priority -2 as per-item pause for queued downloads ([00e8445](https://github.com/st0o0/FunkArr/commit/00e84456bd4b091764b9374b0a6987fd59d5c11d))
* **download:** migrate FfmpegProcess to FFmpeg.Rx 0.1.1 fluent API ([7178fcd](https://github.com/st0o0/FunkArr/commit/7178fcd506e555a1b541220e27558b4dfe87349e))
* feed page redesign with stat cards, filters, and pagination ([a76b2d4](https://github.com/st0o0/FunkArr/commit/a76b2d46e1fb10e041854af3c19d2ca1bd6f5d3b))
* **feed:** replace string LastOutcome/rejection constants with CrawlOutcome and RejectionReason enums ([7f0c8f2](https://github.com/st0o0/FunkArr/commit/7f0c8f2abb695a603d6a473ab4a4b74bb8bbc13e))
* **feed:** RSS feed domain with crawl pipeline for Sonarr and Radarr ([10fb6a7](https://github.com/st0o0/FunkArr/commit/10fb6a7298dd794e27fca5c4a961ce78e24a5425))
* integrate slopwatch analysis with proper error handling ([e811ed1](https://github.com/st0o0/FunkArr/commit/e811ed1b36ce74e810ca298d9a97f445c0e19a00))
* migrate from Servus to Terp ([72ed262](https://github.com/st0o0/FunkArr/commit/72ed262e11a37664c2c32e535f7add2fd32a45a3))
* redesign Activity page as unified table with live Detail page transitions ([f7ecae5](https://github.com/st0o0/FunkArr/commit/f7ecae5398f28b386952d2f1f3632dcf76d8e38a))
* redesign dashboard with 2-column layout, pipeline controls, feed status, inline retry ([68d1b6f](https://github.com/st0o0/FunkArr/commit/68d1b6fd86d2f9948abe1b4929afbb2d98f25bca))
* replace FFMpegCore with FFmpeg.Rx for FFmpeg process execution ([9559379](https://github.com/st0o0/FunkArr/commit/9559379f00b7fc5660335db942ab009b7c75b9cc))
* **scoring:** detect broadcast variants and apply exclusion policy ([6c94812](https://github.com/st0o0/FunkArr/commit/6c94812791b365b0dc38944a268eac94ae7d2cce))
* **search:** dedicated evaluation workers for TV and movie pipelines ([94c51a2](https://github.com/st0o0/FunkArr/commit/94c51a20331f3f242da75024f1d001f97c76171e))
* **search:** handle Newznab title param, filter feed by topic, add season airdate fallback ([7427d65](https://github.com/st0o0/FunkArr/commit/7427d65c4a72f1d905bc773611df4b28dfd6ee7d))
* **search:** include pre-released Mediathek entries via future queries ([f2025e0](https://github.com/st0o0/FunkArr/commit/f2025e08b8b7e172f2dc94747c40ee33db61380c))
* **security:** add source scan on PR/push, registry scan after release ([7532c41](https://github.com/st0o0/FunkArr/commit/7532c41625bb29190ebdf31652aee30d52fe8ad2))
* unify app version via generated VersionInfo in Core, archive unify-app-version ([94301be](https://github.com/st0o0/FunkArr/commit/94301be4888f74fb359b7f0915ef9fd3c03906df))
* use enum types for Phase and Priority in download API, add phase stepper to detail page ([cbeeea6](https://github.com/st0o0/FunkArr/commit/cbeeea68f9f22e9148d7619fad012e5ffb62c939))


### Bug Fixes

* add Unknown=0 arms to enum mappings and fix feed crawl + UI regressions ([e5c9895](https://github.com/st0o0/FunkArr/commit/e5c9895afcc9480d4fed2801142ca5b54d382b14))
* align PUID/PGID across dev containers, set umask 0002 in entrypoint ([229f3b7](https://github.com/st0o0/FunkArr/commit/229f3b7e267f6b75730605b108984ca57a7e55ac))
* apply DownloadOptions changes through the DownloadManager mailbox ([8beadeb](https://github.com/st0o0/FunkArr/commit/8beadebeca07bff8bf5d48efc09683f73374dfd5))
* **arrapi:** add URL scheme validation to block SSRF via NZB payloads ([fae8879](https://github.com/st0o0/FunkArr/commit/fae8879a3898db4309e5be011c06afb75dc13a5c))
* **arrapi:** answer feed probes by requested media type so Radarr setup passes ([28db3dd](https://github.com/st0o0/FunkArr/commit/28db3ddbdf120eeb914c2ce507be18d8e7d06450))
* **arrapi:** history newest-first, category movies plural, pubDate fallback, safe retry ([69e3608](https://github.com/st0o0/FunkArr/commit/69e36087208b7d9df0aa5392efa8c530a1cac5f7))
* **arrapi:** protocol fidelity - HTTP 200 errors, get_config retention fields, invariant mb formatting ([1df698b](https://github.com/st0o0/FunkArr/commit/1df698b72aa85ca02173839146f626a80b2b28d4))
* **arrapi:** return validation entry for RSS sync without search criteria ([90aae78](https://github.com/st0o0/FunkArr/commit/90aae78dc0457f58a2d4875d2d82b03ee9d2c8ce))
* catch AskTimeoutException in EndpointExceptionFilter ([46cca48](https://github.com/st0o0/FunkArr/commit/46cca487fd2ef8c07e6ccdb91811f115684ef544))
* CI triggers only on PR + manual, fix pnpm version detection ([09f550e](https://github.com/st0o0/FunkArr/commit/09f550e36d64d4f45df5757828454ee1a4b850c5))
* daily show MMDD episode matching + history trim age safety ([bfe3d05](https://github.com/st0o0/FunkArr/commit/bfe3d05ba193ece6328eef705aee28f9af8700bc))
* **deps:** bump FFmpeg.Rx to 0.1.2 to fix subtitle metadata and disposition serialization ([647a475](https://github.com/st0o0/FunkArr/commit/647a47555328e189a337be7a27d6199df704a78d))
* **docker:** apply alpine security upgrades in runtime image ([e99dd9d](https://github.com/st0o0/FunkArr/commit/e99dd9d1ca09add1d5a141455aa3ccc4d0463240))
* **docker:** seed bundled rulesets into an empty data folder and correct the upgrade docs ([219873f](https://github.com/st0o0/FunkArr/commit/219873f63324cfd1f8ad410176e24fdc5f927c42))
* **docker:** use JSON notation for HEALTHCHECK CMD (DL3025) ([b348590](https://github.com/st0o0/FunkArr/commit/b34859001ff31f5097ee49bd605001d236690349))
* **docs:** replace VitePress Google Fonts with local Inter ([1e674de](https://github.com/st0o0/FunkArr/commit/1e674deb11505b86118a7337aa1618868cc5a7e5))
* drop request/response body from HttpLogging to prevent API key leak ([217e2e0](https://github.com/st0o0/FunkArr/commit/217e2e0e414c997c3424e920c5ea9ef7698122e9))
* Enum convention ([25fe715](https://github.com/st0o0/FunkArr/commit/25fe715446908f35d631192fe025692cdcc72124))
* feed crawl resilience - evaluate collected items despite page failures ([f4df1dd](https://github.com/st0o0/FunkArr/commit/f4df1dd559e2d162fb120a2575b2983a6bcc1109))
* localize relative dates, translate feed status, fix history table overlap ([afc878e](https://github.com/st0o0/FunkArr/commit/afc878ea92900507fb78e431950b1b4edbf83cd3))
* map Ask timeouts to 504, fan out log stream per subscriber, remove history only after accepted retry ([38d558d](https://github.com/st0o0/FunkArr/commit/38d558dcd9b06d841610a33f41401a20e2ff8f2d))
* path traversal, feed data loss, enrichment cache, download recovery, search edge cases ([2260978](https://github.com/st0o0/FunkArr/commit/2260978578657660ed49cd95f6184b1013a298f6))
* read time from the time provider, report only actionable ruleset errors and pass cancellation tokens ([b2ad44c](https://github.com/st0o0/FunkArr/commit/b2ad44cab67ed0f595f3c2d96eace6995e7f79e5))
* register ITestScoringRegion probe in integration test fixture ([536902d](https://github.com/st0o0/FunkArr/commit/536902d912867b6596961351a60854b686be7ead))
* remove stale integration tests for deleted SABnzbd endpoints ([d745982](https://github.com/st0o0/FunkArr/commit/d74598296cbd07160d39e29456168225a212bbf0))
* rename private const fields to PascalCase per editorconfig naming rules ([a9acee1](https://github.com/st0o0/FunkArr/commit/a9acee14be5fcb94cfbc5061d777fff0059484d0))
* reorder E2E test plan to eliminate recurring false failures ([76fb09a](https://github.com/st0o0/FunkArr/commit/76fb09a7108c41c546e6265672803a26fb607142))
* replace Google Fonts with local Inter, disable Scalar telemetry ([feb48b2](https://github.com/st0o0/FunkArr/commit/feb48b2dc9ae8b06bb628cecdcd5d6b96a800a38))
* restore e2e-verify skill and manual test plans ([8f594d4](https://github.com/st0o0/FunkArr/commit/8f594d4471d3048efc00529ea87a28d9ea0a6a7d))
* **search:** add prefix match for movie enrichment title comparison ([917b46c](https://github.com/st0o0/FunkArr/commit/917b46c722aa8c409bd94aa48260c831ee3dd71d))
* **search:** remove year validation from movie enrichment, fix title stutter ([6586d7e](https://github.com/st0o0/FunkArr/commit/6586d7e112c344b7b09e765da10339af489e3b82))
* **security:** add HEALTHCHECK and ignore DS002 root user false positive ([ab6710a](https://github.com/st0o0/FunkArr/commit/ab6710aeb5246f9922df09abdcb8cdc010ff0942))
* **security:** add packages:read permission for reusable workflow compatibility ([be61d91](https://github.com/st0o0/FunkArr/commit/be61d915e9f90bb65a99054f5dedcf3c540fe6e0))
* **security:** add trivy.yaml with DS-0002 skip and wire trivy-config ([8df016a](https://github.com/st0o0/FunkArr/commit/8df016a81a412a0c9e0debb38238a0d4f12a9ee5))
* **security:** use .trivyignore for DS-0002 skip instead of trivy.yaml ([799b601](https://github.com/st0o0/FunkArr/commit/799b6018430af5688f21e7c8df91055bfccf414f))
* **setup:** harden setup flow - sub-path URI, useSsl, self-URL validation, Prowlarr topology ([cb379e4](https://github.com/st0o0/FunkArr/commit/cb379e464b52f30af19300391a12a1a5c3534790))
* simplify nullable dictionary cast in FeedCrawlPageActor ([18a4339](https://github.com/st0o0/FunkArr/commit/18a4339b8643aca6aba970d7d181cae6d5c44fa3))
* singular/plural in formatRelativeDate (1 hour ago, not 1 hours ago) ([3590254](https://github.com/st0o0/FunkArr/commit/3590254ddc57124a71141b3a47631955300d8d7e))
* strip Unicode punctuation from release names (middle dot, pipe, dashes, quotes) ([e7f33f9](https://github.com/st0o0/FunkArr/commit/e7f33f9f2a86a01862b30211693ae9fb4fdea480))
* **test:** correct movie category in wire test expectations (movie -&gt; movies) ([f945405](https://github.com/st0o0/FunkArr/commit/f94540502211c83945dcde5faa9b7f7467817f0e))
* **test:** correct SABnzbd integration test expectations and message ordering ([fe2960a](https://github.com/st0o0/FunkArr/commit/fe2960a7b049b5cf86beae39e25e318c5ce112e1))
* update persistence snapshots for Unknown=0 enums and fix ScoringManagerTests DI setup ([906c5db](https://github.com/st0o0/FunkArr/commit/906c5dbe91e60ff3c1410a822365bf6c6d324a95))
* update schachnovelle tmdbId, improve E2E test plan timing ([a18fd58](https://github.com/st0o0/FunkArr/commit/a18fd5869f737af5bd5280b2ca3a0213a7e8b131))
* use CLAUDE_PROJECT_DIR in slopwatch hook for correct working directory ([5f3e353](https://github.com/st0o0/FunkArr/commit/5f3e353b4d917748dda5913efd3a8e5b2e745f91))


### Documentation

* add comprehensive QA test plan (150 test cases, 8 parts) ([5ec0245](https://github.com/st0o0/FunkArr/commit/5ec02453e4cf377b1c724ad4b72d4237a04d56d5))
* add developer section with architecture model, issue forms and PR template ([015efad](https://github.com/st0o0/FunkArr/commit/015efad010678c363369778bf89295c04cc48fab))
* add openspec change artifacts for enum-unknown, feed-enum-cleanup, actor-state-discipline ([01e0682](https://github.com/st0o0/FunkArr/commit/01e0682d0cd2b1b0ff42dc0b666f7a869788241d))
* add options registration and validation migration plan ([2e2b4df](https://github.com/st0o0/FunkArr/commit/2e2b4df34b5acdc1f00f2ff02b64f697d5b8aa06))
* add privacy/network connections section to README ([1c71026](https://github.com/st0o0/FunkArr/commit/1c7102609fcc11962f47ca63f41767151914dd75))
* add Prowlarr sync note and indexer creation step to E2E test plan ([296211f](https://github.com/st0o0/FunkArr/commit/296211f41c2a70f55ded7721258c82f09f541392))
* align parallel-scoring spec with ScoringActor/ExecuteScoring (no HistoryRef/Origin) ([e69a378](https://github.com/st0o0/FunkArr/commit/e69a3783ccd0705619b44582045a4a668d8179a0))
* archive arrapi-structure-and-types and sync specs ([4208062](https://github.com/st0o0/FunkArr/commit/420806240a4dee9e929701313f8a18c4da050a66))
* archive feed-crawl-cleanup change ([5a198d6](https://github.com/st0o0/FunkArr/commit/5a198d6b1867ab3d1cb77f6e689a25bc6f66ae8d))
* archive sabnzbd-api-simplification change ([759a9d8](https://github.com/st0o0/FunkArr/commit/759a9d8148c8060c53398f5a05d45b02e61312fc))
* bring 29 OpenSpec specs into the valid spec format ([78eab71](https://github.com/st0o0/FunkArr/commit/78eab71a33d7b8e7a8f8a56ba7699ef484d53566))
* fix 6 inaccuracies in end-user documentation (EN+DE) ([1047848](https://github.com/st0o0/FunkArr/commit/1047848c4efe323836aaec1757d1085793ef871b))
* fix broken umlauts, correct inaccurate defaults and metrics, remove phantom config options ([06ec665](https://github.com/st0o0/FunkArr/commit/06ec665e3699c8722a95049de19fe47b65d87472))
* fix stale references found by the prompt audit ([e3b6940](https://github.com/st0o0/FunkArr/commit/e3b694056d598f5294bcc26787cadea76cd1c9a4))
* **openspec:** archive non-root container change ([96f8d62](https://github.com/st0o0/FunkArr/commit/96f8d622f8256f9ea39fdd676a33fbde313650bf))
* **readme:** describe the container user and the PUID/PGID upgrade ([723c274](https://github.com/st0o0/FunkArr/commit/723c274c86e2f869ec4862379b7c1919d4218548))
* reference Anvil conventions, remove duplicated inline rules ([94cf796](https://github.com/st0o0/FunkArr/commit/94cf796fef30117804c1e2e2cf22cdccee8255fd))
* **soak:** add known issue for download permission mismatch ([11ca746](https://github.com/st0o0/FunkArr/commit/11ca74653b7eff656d0439ee4d3168dbf42642fe))
* split agent instructions into path-scoped rules ([c5491b6](https://github.com/st0o0/FunkArr/commit/c5491b6199296366a67c0a8dbe0cdfb39460f5c2))
* sync download-priority spec with per-item pause changes ([fa94218](https://github.com/st0o0/FunkArr/commit/fa94218a27c9eae0a539c5301b82e0d3505d8849))
* sync main specs and archive persistence-enum-unknown, feed-enum-cleanup, actor-state-discipline ([52039aa](https://github.com/st0o0/FunkArr/commit/52039aa9c35f16a738b452c47ac075df1d614e55))
* update E2E test plan and skill for SABnzbd simplification and enum fixes ([2fe7926](https://github.com/st0o0/FunkArr/commit/2fe7926f9b9bf5bbb600d52163a3c4a65b9d0ae6))
* update E2E test plan to match wizard UI (no indexer button on Sonarr/Radarr) ([ff64a39](https://github.com/st0o0/FunkArr/commit/ff64a3997b852445816f58e1ded3c3a8b7903f94))
* update E2E test plan, architecture tests, and openspec artifacts ([f5a72b0](https://github.com/st0o0/FunkArr/commit/f5a72b0df16473b1ec20cb83b47e4c5bbb50e0df))


### Refactoring

* API conventions cleanup - inline lambdas, enums over strings, model subfolders, route consistency, archive api-conventions-cleanup ([ad7f3f8](https://github.com/st0o0/FunkArr/commit/ad7f3f88cfd2e3363f1b92c0b5b5af6fc9c3118f))
* **arrapi:** decompose search service, add security hardening ([3091ad8](https://github.com/st0o0/FunkArr/commit/3091ad83c414579f676ed489298ee5583d63d8e1))
* clean up FeedCrawlPageActor messages and replace manual pool with SmallestMailboxPool ([fd25fce](https://github.com/st0o0/FunkArr/commit/fd25fcefa725a074887fb74ab6882d37289c5a6c))
* code quality cleanup from dotnet-skills audit ([e9f8b95](https://github.com/st0o0/FunkArr/commit/e9f8b95eb809a3db7d2ee269a3dae8ef6fa1df1b))
* convert actor states from records to mutable classes ([865511c](https://github.com/st0o0/FunkArr/commit/865511c354859aa93d671d8533f1d32634f0f589))
* enforce enum conventions — explicit ints and Unknown = 0 ([d4cefb8](https://github.com/st0o0/FunkArr/commit/d4cefb8fab37ecce71472648073a0434329c2575))
* enforce private setters and Apply-only mutation on all actor states ([01f62aa](https://github.com/st0o0/FunkArr/commit/01f62aae3ed62a3cb8e8282788bc70a1b30b7ea8))
* entity ID hierarchy with IWithEntityId, extract TestScoringWorker to local entity region ([1cdea89](https://github.com/st0o0/FunkArr/commit/1cdea8981f357f35498f8d2142044f5a9b13518d))
* explicit persistence enum values, switch-only enum mapping, fix xUnit1051/CS8604 and enable TreatWarningsAsErrors ([24948ae](https://github.com/st0o0/FunkArr/commit/24948ae193d97c2c7ebda975ffbe8d633474177a))
* extract TestScoringWorkerState with encapsulated methods ([55a0d1c](https://github.com/st0o0/FunkArr/commit/55a0d1c8b072a7347149df99418c583cfc2eebda))
* **feed:** encapsulate FeedStoreManagerState collections and fix tests ([bcdc2d2](https://github.com/st0o0/FunkArr/commit/bcdc2d2c62a3ed78a3d635ff8da7b0df83f68590))
* **feed:** replace pool+stream dispatch with Akka.Streams harvest pipeline ([f48d509](https://github.com/st0o0/FunkArr/commit/f48d509780f44127b3f6ebea9b4208728f449a89))
* **feed:** simplify crawl architecture from 6 actors / 3 levels to 3 actors / 2 levels ([4220b04](https://github.com/st0o0/FunkArr/commit/4220b0402f4b029dfaa94644937365ed31a1b352))
* flatten feed crawl state, inline FeedGate, remove messages-in-messages ([0a5acb6](https://github.com/st0o0/FunkArr/commit/0a5acb68e6bbbdad1288ddff05cd61a7a8d9e955))
* migrate options registration to AddOptionsWithValidateOnStart and ValidationFailures ([1826ffa](https://github.com/st0o0/FunkArr/commit/1826ffa9f15fdd963e84917550f33ca2415952ba))
* migrate ScoringManagerTests and EnrichmentManagerTests to Akka.Hosting.TestKit ([fe240e4](https://github.com/st0o0/FunkArr/commit/fe240e4f872457da931454b4f060c05a86dcf027))
* move API infrastructure files to subdirectory, rename SetupArrEndpoints to SetupApiEndpoints, archive api-structure-cleanup ([63707ce](https://github.com/st0o0/FunkArr/commit/63707cedd2033fb03918023e9b95f30ba2aed517))
* move ArrApi files into Requests/Models/Services folders with matching namespaces ([85d544e](https://github.com/st0o0/FunkArr/commit/85d544eba4f6e6d179ae0d1facbf7a62860bfe58))
* move options and validators to FunkArr.Core/Configuration ([127e5c9](https://github.com/st0o0/FunkArr/commit/127e5c9f58584f7d7419905db4a8114f74729e99))
* organize domain projects and tests into subfolders with matching namespaces ([68e47ca](https://github.com/st0o0/FunkArr/commit/68e47ca7247afcc104484c1fdaf01c47e551bea9))
* remove explicit Ask timeouts from API layer, rely on CancellationToken and WithRequestTimeout ([81e4578](https://github.com/st0o0/FunkArr/commit/81e45783aafc749a9e5fb307ad44a030e8d0b895))
* remove UI-only SABnzbd modes and DownloadPriority.Paused ([b8df181](https://github.com/st0o0/FunkArr/commit/b8df181ddad2e299ed18f0d82afa666af70b9cf8))
* rename all Apply* state methods to Apply overloads with wrapper records ([5592275](https://github.com/st0o0/FunkArr/commit/55922752f97b3e69d7f7aa70e78f75de5430959a))
* rename ApplyRuleSet to Apply, use record with-expressions, tighten reorder tests and minor cleanups ([32543c7](https://github.com/st0o0/FunkArr/commit/32543c7fff350e25f65d5a8896dc06ff1644ce10))
* replace feed crawl pool dispatch with Akka.Streams SelectAsync pipeline ([f841a76](https://github.com/st0o0/FunkArr/commit/f841a760c84f43226db5358b60e234e4e2d2628c))
* replace IDistributedCache with IMemoryCache, remove feed cache invalidator and dead cache stats ([f216c90](https://github.com/st0o0/FunkArr/commit/f216c906e2fb45ab528fc423c1c205ba2128d5aa))
* replace tab-separated NZB id with typed NzbPayload (JSON in Base64) ([5a60cc2](https://github.com/st0o0/FunkArr/commit/5a60cc2051f38a43123a2e16aad1db1264315a48))
* scoring result records, uniform ScoreCompleted reply, remove SearchSource.Test ([9f41ac1](https://github.com/st0o0/FunkArr/commit/9f41ac14b428771ece941563a7f7a805fd176b94))
* **security:** remove unused trivy.yaml placeholder ([9a147bd](https://github.com/st0o0/FunkArr/commit/9a147bd30c8ffc496ef58ab82fe78323195f0cf5))
* **security:** simplify to fs scan on PR/push and local image scan on schedule ([e1578ef](https://github.com/st0o0/FunkArr/commit/e1578ef63940e4299fa2468d41cb4c855849eb43))
* slim Playwright to smoke tests only, remove MSW and detailed view tests ([236c836](https://github.com/st0o0/FunkArr/commit/236c8363b090f887c09dde0e1c55a0c8d3ab473c))
* small cleanups - extensions, PersistenceId convention, type relocation, Options validators ([14e7f22](https://github.com/st0o0/FunkArr/commit/14e7f22d03871f14c251cb0495713df71a05137e))
* typed SABnzbd responses with SabnzbdResult&lt;T&gt; and slot status/priority enums ([3ecbc94](https://github.com/st0o0/FunkArr/commit/3ecbc94b35ec9b7821e5eb00704819e93e23d318))

## [0.3.4](https://github.com/st0o0/FunkArr/compare/funkarr-v0.3.3...funkarr-v0.3.4) (2026-10-29)


### Bug Fixes

* prevent SSE logs/stream error cascade from request timeout and client disconnect ([5626470](https://github.com/st0o0/FunkArr/commit/5626470bd8106ea14add21dc09dbfb6ce3be89dd))

## [0.3.3](https://github.com/st0o0/FunkArr/compare/funkarr-v0.3.2...funkarr-v0.3.3) (2026-10-28)


### Features

* **proxy:** Use gluetun for proxy functionality ([11e8252](https://github.com/st0o0/FunkArr/commit/11e82524120ff19fb7ea6e0aa185138d0f5b9e61))


### Bug Fixes

* exclude code coverage tracker from architecture tests ([c0d999e](https://github.com/st0o0/FunkArr/commit/c0d999eacbf9f6228b64f8d2a50a99c4be16cdd2))
* replace corepack with pinned npm install for Node 26 compatibility ([591e8c8](https://github.com/st0o0/FunkArr/commit/591e8c83ef56e73e3bf65b9f7da4d05f6427b9ab))
* **ui:** use isSkipped helper in LiveMatchPreview template ([78d5696](https://github.com/st0o0/FunkArr/commit/78d5696f1d06834b9162a7fbc63ba7e69e8b0809))


### Documentation

* remove em dashes and simplify wording ([1d86929](https://github.com/st0o0/FunkArr/commit/1d869293f99c84329dadbbee489ebf1e2ebc2c95))

## [0.3.2](https://github.com/st0o0/FunkArr/compare/funkarr-v0.3.1...funkarr-v0.3.2) (2026-10-09)


### Features

* **persistence:** add journal cleanup after snapshot saves ([853096c](https://github.com/st0o0/FunkArr/commit/853096c7bfe701210533fc50974f2eb386eb1b7e))


### Bug Fixes

* grant pull-requests/issues write permission to labeler and label-sync callers ([cd24d93](https://github.com/st0o0/FunkArr/commit/cd24d937a0e9553cca349df315ecc0e843c52165))
* **ui:** pin vue-tsc to 3.3.11 to avoid 3.3.12 type-check regression ([4eb3307](https://github.com/st0o0/FunkArr/commit/4eb33070e1fcb567be1c098958e26639f89f7585))


### Performance

* **docker:** Optimize .NET GC for lower memory usage ([6d05fd7](https://github.com/st0o0/FunkArr/commit/6d05fd7161abfd0d093d194cd048f0be1e13f71c))


### Documentation

* extend test assertion conventions with xUnit best practices ([7983038](https://github.com/st0o0/FunkArr/commit/79830382687da1587e8c9e0e3661b3256871d2cf))
* point documentation links to funkarr.st0o0.net ([0374f93](https://github.com/st0o0/FunkArr/commit/0374f93001d2ee6d643173bfb2f39b0d4c2f8956))
* update README and set strategy-based ruleset confidence values ([c430cd7](https://github.com/st0o0/FunkArr/commit/c430cd7dc229b8e8d019917d5949940bf96f2811))


### Refactoring

* replace hand-rolled backoff with Servus.Resilience BackoffPolicy ([87eb519](https://github.com/st0o0/FunkArr/commit/87eb519604ab85bfcfabe5e38e79333f6e81aadb))
* Simplify setup container API mapping ([8edeca2](https://github.com/st0o0/FunkArr/commit/8edeca29a940c808f8cc72d4af848a3b811a3ff6))

## [0.3.1](https://github.com/st0o0/FunkArr/compare/funkarr-v0.3.0...funkarr-v0.3.1) (2026-10-04)


### Documentation

* update metrics, health checks, config options, and ruleset behavior ([39d9c75](https://github.com/st0o0/FunkArr/commit/39d9c7519a9f83aa62cf189cca762178e80ff040))
* update web-ui, comparison, rulesets reference, and fix strategy/filter accuracy ([8abe211](https://github.com/st0o0/FunkArr/commit/8abe2110d71f3809876aa6a017e37b498c7e7a18))

## [0.3.0](https://github.com/st0o0/FunkArr/compare/funkarr-v0.2.1...funkarr-v0.3.0) (2026-09-30)


### ⚠ BREAKING CHANGES

* redesign remuxer with fluent RemuxOptions, split into SubtitleDownloader + FfmpegProcess, add HLS BSF tolerance for SRF/ORF
* extract shared record types (ExternalIds, DownloadMedia, DownloadProgress, DownloadCompletion, MatchMetadata, ScoreCandidate embedding)
* rename persistence events, expand metrics across all domains, fix Docker permissions

### Features

* add API integration tests with custom FunkArrTestServer and TestProbe-backed actors ([22478cd](https://github.com/st0o0/FunkArr/commit/22478cd5eaa57bbc5f214cad10fb77545ed29c95))
* add Download Detail, Settings page with log viewer, and clickable queue cards ([fb43ebb](https://github.com/st0o0/FunkArr/commit/fb43ebb3657c3fcdb36da84da85826479b1cc3c2))
* add network routing and proxy support for geo-restricted Mediatheken ([84dc3b6](https://github.com/st0o0/FunkArr/commit/84dc3b6bf186eac8992356397c756f161f6b4fb9))
* add OpenTelemetry tracing, metrics, and Aspire Dashboard for observability ([65611af](https://github.com/st0o0/FunkArr/commit/65611af898b122088fb44f51a3ef81e8729d13fd))
* add request timeouts and HTTP logging to API endpoints ([127d392](https://github.com/st0o0/FunkArr/commit/127d392730a25f01b4f4ad3d04a7dab36fd31816))
* add RetryAfterDefaults and reduce dev concurrent downloads to 2 ([7d429dc](https://github.com/st0o0/FunkArr/commit/7d429dc63944da29c76820ec23eb1c4e3d900aab))
* add subtitle telemetry (subtitle_total counter, subtitle_duration_seconds histogram) ([324fca4](https://github.com/st0o0/FunkArr/commit/324fca4e8c0be9d740228e59122914ae60869c08))
* add subtitle type model with ISubtitleFormat, SubtitleCue, SubtitleTrack, SubtitleResult, SrtEmitter ([3c9c7ce](https://github.com/st0o0/FunkArr/commit/3c9c7ceeeda56f4874ddef88ffca046393f8292f))
* add typed IDistributedCache extensions and registration in Core ([6199ed5](https://github.com/st0o0/FunkArr/commit/6199ed56b56df4c897a49326630324980393ee23))
* **enums:** Map search source enum values to names ([895a261](https://github.com/st0o0/FunkArr/commit/895a261f7a80c5af003dc2e028bc62152998df51))
* expand E2E test plan for new features ([a3b156b](https://github.com/st0o0/FunkArr/commit/a3b156bdd6b69c9a05579e5f79c7c60277c6ec8a))
* parameterize subtitle language in FfmpegRunner instead of hardcoded deu ([c0cc055](https://github.com/st0o0/FunkArr/commit/c0cc0553c1c052f7a47992a6bb849c8077a94d80))
* promote /healthz to real health checks (FFmpeg, MVW, directories) ([4cb4ced](https://github.com/st0o0/FunkArr/commit/4cb4cedae0153463c9ae13d2f9cecde9d0d74184))
* redesign metrics for Prometheus /metrics endpoint with operational focus ([a4a3471](https://github.com/st0o0/FunkArr/commit/a4a34713c50f34911c56e5357be51b331414b91f))
* **search:** non-blocking queue offer with retry in SearchWorkers ([03547bd](https://github.com/st0o0/FunkArr/commit/03547bd46b65139ea1ab9dae6109b54dc6a65eb6))
* Update E2E test plan and script details ([60d2c4e](https://github.com/st0o0/FunkArr/commit/60d2c4e7814dc9cf842a870bb6ae338f35734f4f))
* Update E2E test plan with details ([c23a0c0](https://github.com/st0o0/FunkArr/commit/c23a0c051804304d371ff4ec22a46ae2f57a2268))


### Bug Fixes

* remove dead DownloadPhase.SubtitleDownload enum value, renumber phases ([a7da08e](https://github.com/st0o0/FunkArr/commit/a7da08eb7d03f91c5a8e0e3bc8c8be9258ba914d))
* require Media on ruleset create/update, return 400 for export without local overlay ([d7a97cc](https://github.com/st0o0/FunkArr/commit/d7a97cc89c527425679591a15c875817d5ca50c6))
* robust subtitle detection, EBU-TT-D offset normalization, telemetry cleanup ([a07debf](https://github.com/st0o0/FunkArr/commit/a07debfa5aa54f9a10f9cb05e30e8c3de0acca62))
* use tinyproxy for CONNECT support and set user-agent for ORF streams ([88b0880](https://github.com/st0o0/FunkArr/commit/88b0880c87131fddbdb81775c35144f29ca9a40a))


### Documentation

* add observability page, update README with scheduling and health checks ([37c62df](https://github.com/st0o0/FunkArr/commit/37c62df8e7601793f74a9f629ac0e8a67ff99b9e))
* fix ScoringHistory env vars, proxy support claim, add ArrApi and DownloadSchedule config ([cd780c2](https://github.com/st0o0/FunkArr/commit/cd780c21faaec770d50498d3f764ec8a9f5ae0f8))
* replace emdashes with regular dashes in comparison pages ([4c5511c](https://github.com/st0o0/FunkArr/commit/4c5511c886ae69fe038592c6d8090f6188b49d51))
* update AGENTS.md with architecture guardrails, actor topology, and Akka conventions ([7b4f8ae](https://github.com/st0o0/FunkArr/commit/7b4f8ae40e5d852fc49d985ececf2d67a7f8c3d7))
* update E2E test plan with setup recipes and execution order ([d6afe8e](https://github.com/st0o0/FunkArr/commit/d6afe8e936538e061dced248c3064e76e2f7bddd))
* update observability docs for Prometheus /metrics endpoint ([889697a](https://github.com/st0o0/FunkArr/commit/889697a7ce911a26970af9a7a73d3d3365d5c80c))


### Refactoring

* clean test assertions, thread CancellationToken through API, update C# conventions ([ad5d099](https://github.com/st0o0/FunkArr/commit/ad5d09919e76d6879b908343891134e912fdbd75))
* clean up style and formatting in RuleSet domain ([3893768](https://github.com/st0o0/FunkArr/commit/3893768cc51331480eb02ff33904e3b79cb08dd2))
* clean up style and visibility in Download domain ([a3d9cd1](https://github.com/st0o0/FunkArr/commit/a3d9cd13a1ee7fc1de869809fb04047f9310d464))
* DeferAsync, SaveSnapshot, Akka.Streams queue, typed enum mappings, TimeProvider ([497842a](https://github.com/st0o0/FunkArr/commit/497842a022c75b1cacfc57d92759d8c9f66a5dc9))
* extract MediathekClient from MediathekViewWebManager actor ([a7657fb](https://github.com/st0o0/FunkArr/commit/a7657fb9c981756e3fd3a33dac5635135038856d))
* extract shared record types (ExternalIds, DownloadMedia, DownloadProgress, DownloadCompletion, MatchMetadata, ScoreCandidate embedding) ([2426c2d](https://github.com/st0o0/FunkArr/commit/2426c2dc2547f2247ce2df0fffcd640845617fb3))
* migrate TmdbClient and TvdbClient from IMemoryCache to IDistributedCache ([66e154e](https://github.com/st0o0/FunkArr/commit/66e154efa39cb968d35424d9bc1fcea6d27c1c1e))
* pass nttId to sharded entity constructors and enable idle passivation ([746d672](https://github.com/st0o0/FunkArr/commit/746d6729cb3d6b0fdb064c98d708f795725b247a))
* redesign remuxer with fluent RemuxOptions, split into SubtitleDownloader + FfmpegProcess, add HLS BSF tolerance for SRF/ORF ([09ebcda](https://github.com/st0o0/FunkArr/commit/09ebcda8277be2b5f046235663adb5c48595f216))
* remove distributed tracing from all domains ([78b490a](https://github.com/st0o0/FunkArr/commit/78b490a152ab64481fce4a930a48b7ec813f18dc))
* rename Meter fields to private _meter in Telemetry classes ([4cc2718](https://github.com/st0o0/FunkArr/commit/4cc2718ee93f3e732bb8a5eb5ca66fc8c6a9334e))
* rename persistence events, expand metrics across all domains, fix Docker permissions ([684d31b](https://github.com/st0o0/FunkArr/commit/684d31b983c0da5aa267275d9f59286c1ee9be5e))
* replace anonymous types with typed HTTP models, rename ArrApiClient to ArrSetupClient, fix activity history link ([badc832](https://github.com/st0o0/FunkArr/commit/badc832993d42eb964b70d05f89579ffc0e4fa13))
* replace MediathekViewWebManager PipeTo with Akka.Streams pipeline ([54e5131](https://github.com/st0o0/FunkArr/commit/54e5131d37474756906fbbf6c84cbf3cc9cb1f3a))
* replace OTLP exporter with Prometheus, add Process/Runtime instrumentation ([66c28c4](https://github.com/st0o0/FunkArr/commit/66c28c4e5dec9b2e754f80f5511d481a74312156))
* replace TtmlToSrtConverter with self-contained format classes (TtmlFormat, WebVttFormat, SrtFormat) ([198b32c](https://github.com/st0o0/FunkArr/commit/198b32c4b0a899112848f41e08d861740910623c))
* restructure SetupContainers per-domain, remove ServiceSetupContainer ([9b8a47b](https://github.com/st0o0/FunkArr/commit/9b8a47bf40b9b5d21fafe4def0679a5dc5a9f4be))
* rewrite DownloadWorker with phases, retry, route persistence and refactor DownloadHistoryManager ([d969b74](https://github.com/st0o0/FunkArr/commit/d969b74b42606711ce52fce63fc41ce470e3e5bb))
* rewrite SubtitlePreparer with format registry loop and SubtitleResult, update Remuxer ([df80c04](https://github.com/st0o0/FunkArr/commit/df80c04305accf0b73a3e5f05b4fbea305f8733e))
* simplify search dispatch and clean up style in Search domain ([4f1feb7](https://github.com/st0o0/FunkArr/commit/4f1feb7d2fc12f6e9da7068a74b2e4584887f05b))
* Simplify SearchManager logic ([8706359](https://github.com/st0o0/FunkArr/commit/87063592b7490db75b2425d938f8496216203998))
* split MediaIdentity into ShowIdentity/MovieIdentity subtypes ([a7d100a](https://github.com/st0o0/FunkArr/commit/a7d100a6bdc6a0b66d3169a5fc1110c1df2fddad))
* type validation errors with field+message in RuleSet pipeline ([cecd4f2](https://github.com/st0o0/FunkArr/commit/cecd4f297f4ce5356346ba50440a93ab854d21fc))
* typed GitHub models, Akka.Streams fan-out, IWithTimers for RuleSetManager ([2b382b7](https://github.com/st0o0/FunkArr/commit/2b382b77fea536fc10a69c498730b8fed12d3be2))

## [0.2.1](https://github.com/st0o0/FunkArr/compare/funkarr-v0.2.0...funkarr-v0.2.1) (2026-09-25)


### Features

* add Terra X community rulesets ([f9d5168](https://github.com/st0o0/FunkArr/commit/f9d51683a2412041a3c36cf674a4d990134f98a4))


### Bug Fixes

* notify RuleSetManager after community ruleset download ([011cb8c](https://github.com/st0o0/FunkArr/commit/011cb8ca4c751694fb17098f3756d1ca302e0f4d))


### Documentation

* fix umlauts, typos, and EN hero links ([833366f](https://github.com/st0o0/FunkArr/commit/833366f45168076f1edc33ac442c1b005603850a))
* update EN comparison page with expanded details and proper structure ([8cbbfed](https://github.com/st0o0/FunkArr/commit/8cbbfed7a23be80748e54dd9bde0958b7c7ffed5))


### Refactoring

* simplify LINQ and use GetValueOrDefault in download pipeline ([6a5fc70](https://github.com/st0o0/FunkArr/commit/6a5fc707f48cfd7c5e8244e0ae7e8c46b90426cb))

## [0.2.0](https://github.com/st0o0/FunkArr/compare/funkarr-v0.1.6...funkarr-v0.2.0) (2026-09-24)


### ⚠ BREAKING CHANGES

* migrate ArrApi from Minimal API to MVC Controllers with extracted services
* rebuild download queue UI with priority buckets, drag-and-drop, and context menu
* add download queue reordering with priority buckets and SABnzbd compatibility
* extract DownloadScheduler, add pause/resume/force-start to DownloadManager
* replace string fields with enums in persistence trace DTOs
* restructure type ownership across Persistence, Api, and Messages layers

### Features

* add airdate match guard with MinTitleAffinity threshold and season-less fallback ([39fabac](https://github.com/st0o0/FunkArr/commit/39fabac4479c9845cfec2f0f5d42b17e6491cfb6))
* add DataAnnotation validation with SafeUrl SSRF protection and wire dead request models ([88171e9](https://github.com/st0o0/FunkArr/commit/88171e9e55f86571785e9c0503f4e2a3fa8ca87c))
* add download queue reordering with priority buckets and SABnzbd compatibility ([76ef4f4](https://github.com/st0o0/FunkArr/commit/76ef4f4b5cb68cc802d49b918dff86059291fc34))
* add download scheduling and speed limiting ([5fd44c8](https://github.com/st0o0/FunkArr/commit/5fd44c8df98fd675c1bcece880393986a0725efe))
* add PUID/PGID support for Docker file permissions ([8ae56d3](https://github.com/st0o0/FunkArr/commit/8ae56d3d8e3aae567d44bb4edbf42d77b9b2823d))
* always run TVDB enrichment to override regex-extracted S/E and fix 5 wrong TMDB IDs ([d1c499f](https://github.com/st0o0/FunkArr/commit/d1c499f136f09f6af05b121b7ff6a64546854fb5))
* rebuild download queue UI with priority buckets, drag-and-drop, and context menu ([5bf3858](https://github.com/st0o0/FunkArr/commit/5bf3858ee8cc691b481c3828e36bb800482ffc31))
* restructure type ownership across Persistence, Api, and Messages layers ([c47f5d8](https://github.com/st0o0/FunkArr/commit/c47f5d8e1b9ffd3cb79ec9c9a4e39c227f7c4480))
* **sabnzbd:** Add pause and resume queue functionality ([f6cb31f](https://github.com/st0o0/FunkArr/commit/f6cb31f5d9afc307dfdaacc259a89001a5ec1c3a))
* show download/remux phase in activity UI with phase-aware progress percentage ([961c9a3](https://github.com/st0o0/FunkArr/commit/961c9a329b723ec71f8d757163b56a7f56276fec))


### Bug Fixes

* await both watchers in RuleSetManager tests to prevent race condition ([50f1832](https://github.com/st0o0/FunkArr/commit/50f1832c4dc823d09f1a8bbc8d28308ee7be9b07))
* compare season/episode as integers in Newznab filter to handle zero-padded values ([6908514](https://github.com/st0o0/FunkArr/commit/69085147955a234aef529be35175988f8d8270e2))
* remove explicit Passivate from DownloadWorker, use idle passivation ([6952760](https://github.com/st0o0/FunkArr/commit/69527600f1f05ad25640a98da7967009d1828964))
* remove SafeUrl validation from setup endpoint to allow Docker-internal URLs ([5925411](https://github.com/st0o0/FunkArr/commit/5925411e82c04c7b5951f319ee07c7cade70dea7))
* update Verify snapshots for enum-typed persistence trace fields ([91399c8](https://github.com/st0o0/FunkArr/commit/91399c84d1d11bb28a3f4aff6a4543b9118c73c6))
* use numeric enum values throughout UI for API compatibility ([f3fa9ef](https://github.com/st0o0/FunkArr/commit/f3fa9efd0a1b3f3cf883f102e9155bce9bb135ee))
* wrap Ask calls with timeout handling and stop leaking exception details ([4857d75](https://github.com/st0o0/FunkArr/commit/4857d7541e38263c1ddcc5dc34f7be040b8e4534))


### Documentation

* add how-it-works, web-ui, troubleshooting, comparison pages and fix en dashes ([aadaadd](https://github.com/st0o0/FunkArr/commit/aadaadd159e9c9577cdf5c368913f97f14c123f1))
* archive changes, sync ruleset-store and ruleset-disk-model specs ([9379f28](https://github.com/st0o0/FunkArr/commit/9379f282b7886465b6bd29ba9336217d335d5b4c))
* sync api-hardening delta specs to main specs ([cdeb7bd](https://github.com/st0o0/FunkArr/commit/cdeb7bd520e167913b868dd726f997c73e4e9a79))
* sync specs for download-queue-ui-reorder change ([b08d0ea](https://github.com/st0o0/FunkArr/commit/b08d0ea2df669b51d25845e5cea6fc801335f808))


### Refactoring

* decouple ArrApi services from IActionResult with domain result types ([cc5955e](https://github.com/st0o0/FunkArr/commit/cc5955e9bd26b56b44fe92517f580dedee84e4d4))
* extract DownloadScheduler, add pause/resume/force-start to DownloadManager ([19db4c5](https://github.com/st0o0/FunkArr/commit/19db4c5b615d06a4f1bc95924dcde540d7e96cf3))
* extract ReleaseDisplay from title building and simplify ReleaseTitleBuilder ([4998b7b](https://github.com/st0o0/FunkArr/commit/4998b7b053339076fe49b24cd4239a6d3730dce0))
* extract RuleSetStore, DiskModel, expand Worker with CRUD and in-memory state ([2492c6a](https://github.com/st0o0/FunkArr/commit/2492c6aad6070166ae441666ef054092a881b64f))
* migrate ArrApi from Minimal API to MVC Controllers with extracted services ([0de4122](https://github.com/st0o0/FunkArr/commit/0de41220e7d09b025c7d47803cb9fecae95dc901))
* pass API key through HttpContext.Items instead of double-reading query string ([95a01b8](https://github.com/st0o0/FunkArr/commit/95a01b8f6a0bc7a2fcc19616d163d60470b75fac))
* remove broken speed limit, inject TimeProvider into DownloadManager ([7ff6c6a](https://github.com/st0o0/FunkArr/commit/7ff6c6a1daf797295da4562cad429d69d3048933))
* replace magic strings with enums in ScoringEngine trace model ([cb107ed](https://github.com/st0o0/FunkArr/commit/cb107ed217ef91c7ed9ac15b80b5b89db892d420))
* replace string fields with enums in persistence trace DTOs ([ad7461d](https://github.com/st0o0/FunkArr/commit/ad7461d531bb0b8f70d93fb30f17ada79b2069d3))
* use IOptions&lt;T&gt; in DataPaths and validate write access on startup ([bd90ded](https://github.com/st0o0/FunkArr/commit/bd90ded3dce78f9dee1a587bfb203916074f6c01))

## [0.1.6](https://github.com/st0o0/FunkArr/compare/funkarr-v0.1.5...funkarr-v0.1.6) (2026-09-21)


### Features

* Configure docs for root path and add CNAME ([2f45c1d](https://github.com/st0o0/FunkArr/commit/2f45c1d0d5f9483d812b2cdbaa9d619212cf87cd))
* **json:** add MediaType enum converter ([1dc3acd](https://github.com/st0o0/FunkArr/commit/1dc3acdfced3ec43667b53c5b5f4b8762186124b))


### Refactoring

* Remove unused usings ([6d7edc9](https://github.com/st0o0/FunkArr/commit/6d7edc972b254a40ee4c6af7d0ff6bd457b786a1))

## [0.1.5](https://github.com/st0o0/FunkArr/compare/funkarr-v0.1.4...funkarr-v0.1.5) (2026-09-21)


### Features

* add arr service proxy endpoints for automated setup ([ff0787d](https://github.com/st0o0/FunkArr/commit/ff0787dedf097695426d0480ff56178047fe0313))
* add configurable enrichment with EnrichmentConfig, wire ConstructedTitle through enrichers ([ef6030e](https://github.com/st0o0/FunkArr/commit/ef6030e0c5294084c4613094955166890cc2b788))
* add enrichment config to ruleset API and scoring trace ([a27d203](https://github.com/st0o0/FunkArr/commit/a27d203c3a9e4955bb08b71d9481cd73f32e872d))
* add history recording to search workers and API enrichment rate ([7f00fab](https://github.com/st0o0/FunkArr/commit/7f00fab86c79f58eea0ee18dbda04861ce2b9941))
* add i18n with DE/EN/AT/CH locales to frontend and docs ([325742a](https://github.com/st0o0/FunkArr/commit/325742a4e1cc0922563b85dca4f0e7c2e1f15591))
* add live matching preview to ruleset builder ([e237d40](https://github.com/st0o0/FunkArr/commit/e237d40b9d81db19533ce2d473c712b584d23020))
* add Newznab search result cache ([ffc83e4](https://github.com/st0o0/FunkArr/commit/ffc83e43eb33dad8c859042402a6cb204a07f5c6))
* add ruleset schema validation and community export ([d266e93](https://github.com/st0o0/FunkArr/commit/d266e938f5b9827cf735e97abc61dbfe8ad466fe))
* add SearchSource and MediaType enums, replace string types in messages and persistence ([897ed0a](https://github.com/st0o0/FunkArr/commit/897ed0a9e61af37fc6416406b2d57d926bc97194))
* add structured rule display components to UI ([1114fa2](https://github.com/st0o0/FunkArr/commit/1114fa244495558ec0b5fcbb24f474cf1ed949c7))
* add VitePress docs site with dynamic ruleset catalog ([671fe2c](https://github.com/st0o0/FunkArr/commit/671fe2cd5e158b909ae0d939409e1cc4451c11e2))
* extend docker preset for base image digest pinning + automerge ([9589764](https://github.com/st0o0/FunkArr/commit/9589764a1b698c11bd7aa69b8403525ef4fe6667))
* extract history domain from scoring into FunkArr.History ([2ad9fca](https://github.com/st0o0/FunkArr/commit/2ad9fca9e573f77797af3102b3db2e61da2768a9))
* pass VERSION build-arg through Dockerfile to .NET assembly and Docker label ([f5a8997](https://github.com/st0o0/FunkArr/commit/f5a89974da91c37c9d3077284aa033392e534aac))
* **ui:** add automated arr service creation to setup wizard ([1c7b5db](https://github.com/st0o0/FunkArr/commit/1c7b5db5f0be9fba73369d259dff2ddbcde42640))
* **ui:** add enrichment config to ruleset builder, detail, and live preview ([9234702](https://github.com/st0o0/FunkArr/commit/92347023f739b6144c8f87e0f44a65c2f362062e))
* **ui:** add enrichment rate to ruleset list ([41fedf8](https://github.com/st0o0/FunkArr/commit/41fedf8a3f2f24bac9b3c86896396a5493c7d424))
* **ui:** improve activity card layout, add version display, fix clipboard and date formatting ([8a4e35e](https://github.com/st0o0/FunkArr/commit/8a4e35e943febbe82a306866ee814c59ddcad12e))


### Bug Fixes

* add id-token permission for cosign signing in dev builds ([260b0ff](https://github.com/st0o0/FunkArr/commit/260b0ffb15a8cd0d43b28414278926a13af00c2d))
* grant contents:read and drop paths filter in dev-build docker job ([073de89](https://github.com/st0o0/FunkArr/commit/073de8981cdea88375e07fcd49ded5b45527587b))
* optimize 23 community rulesets and fix JSON export encoding ([08586a9](https://github.com/st0o0/FunkArr/commit/08586a9a232f427bd1ba909dba21a93f1b34b984))
* proper timeout vs 500 handling in exception filter, null-safe test score mapping ([c02e401](https://github.com/st0o0/FunkArr/commit/c02e401ad7dd63bcdc543e84f6a5dbbcad8364b2))
* strip ruleSetId from body before schema validation ([4ea3897](https://github.com/st0o0/FunkArr/commit/4ea3897caa726e9c8052c5b158ce753081476ebb))
* use pnpm renovate preset instead of npm ([05e2840](https://github.com/st0o0/FunkArr/commit/05e284031f2a548ee2065cff0d57813e62e7294c))


### Documentation

* add ruleset field reference, strategy guide, and filter cookbook ([1775c50](https://github.com/st0o0/FunkArr/commit/1775c506db55df305294aedc8cb418f21018b030))
* align README badges, add MIT LICENSE ([8bb5163](https://github.com/st0o0/FunkArr/commit/8bb5163d5e494a50b24ab4c0bceb066f76f9f33d))
* expand configuration reference and add confidence score to catalog ([b70dcbc](https://github.com/st0o0/FunkArr/commit/b70dcbc092434907af4306d736dadb12afc54c71))
* sync openspec specs and archive string-to-enum-cleanup + enrichment-config changes ([7b35eb0](https://github.com/st0o0/FunkArr/commit/7b35eb08650518600abfc82a1e3b1718d647d0ad))
* sync openspec specs for enrichment, arr-service-proxy, and setup ([62d0ce0](https://github.com/st0o0/FunkArr/commit/62d0ce0c0e8794b0c73d4a1fdf591b5ebbc0ca89))
* sync openspec specs for history domain and state patterns ([3dbaffd](https://github.com/st0o0/FunkArr/commit/3dbaffd753af7c1c04e41bb3889381842fdd3390))
* sync openspec specs for i18n, api cleanup, and typed request models ([9c751f5](https://github.com/st0o0/FunkArr/commit/9c751f5407f7916646b629092611f138850ee566))
* update CLAUDE.md and add AGENTS.md ([c2e6eaf](https://github.com/st0o0/FunkArr/commit/c2e6eafcbcea4579ce4893e596008d94e967a76d))
* update specs for domain renames and search pipeline rework ([4377657](https://github.com/st0o0/FunkArr/commit/43776573c196e54e71ddddba9be01d8a01058c8e))


### Refactoring

* add idle passivation to search shards ([2efba1b](https://github.com/st0o0/FunkArr/commit/2efba1bd661292d9aa04b6034f2396f77ca7d14c))
* add structured logging to subtitle preparer ([a9a5e0c](https://github.com/st0o0/FunkArr/commit/a9a5e0c51e224b54e0d87f090f86bf0d7d40dfb0))
* apply Pathfinder state pattern across all domains ([a9d6860](https://github.com/st0o0/FunkArr/commit/a9d686096fba22b790cc3c9e32b1b3f1dc333af8))
* clean up Enrichment domain (exception handling, client improvements, test updates) ([76503a3](https://github.com/st0o0/FunkArr/commit/76503a384da8aa54f90ff581b8edb7c46b8391ab))
* extract SearchPipeline and add endpoint exception filter ([07e63cf](https://github.com/st0o0/FunkArr/commit/07e63cf2a7b4ac088ee1cfbd8915037e48f9b354))
* extract shared constants and add HTTP resilience ([ae20d5b](https://github.com/st0o0/FunkArr/commit/ae20d5b33d80658033fa27668524393b15777667))
* remove unused imports in download tests ([38eefe3](https://github.com/st0o0/FunkArr/commit/38eefe32dcd76df4d225ed4d88b9c3612217bb17))
* rename domains (Scoring, Enrichment) and unify message naming ([6441e8c](https://github.com/st0o0/FunkArr/commit/6441e8c401684316574cc990df2d23c806b03037))
* replace opaque request models with typed records ([9d07108](https://github.com/st0o0/FunkArr/commit/9d0710868598788e8939b8917bae0c334c87b8c5))
* replace string enums with typed API enums and ToApi/ToMessage extensions ([e868c09](https://github.com/st0o0/FunkArr/commit/e868c090774442174e7e5eef76a9745027a92413))
* rework search pipeline into worker state pattern with typed domain models ([ba94595](https://github.com/st0o0/FunkArr/commit/ba94595d617eb6cacc43e4f186ec763cb2af22d2))
* simplify download history state construction ([d55904e](https://github.com/st0o0/FunkArr/commit/d55904e82933070bed26e9a49be427b07d0fbdfb))
* unify entityId ctor, PersistenceId, and idle passivation across actors ([c769a3d](https://github.com/st0o0/FunkArr/commit/c769a3dcdf041f668b32c72e2d8fc2e9bca6d841))
* use SearchSource/MediaType enums across all domains, add enrichment config routing ([31a19eb](https://github.com/st0o0/FunkArr/commit/31a19eb28460673a9b1eb94811984cfcfa29f91f))

## [0.1.4](https://github.com/st0o0/FunkArr/compare/funkarr-v0.1.3...funkarr-v0.1.4) (2026-09-14)


### Features

* display community ruleset version in sidebar and RuleSets page ([8a60501](https://github.com/st0o0/FunkArr/commit/8a605012159c75b5f3ec5869272db28f58d0c747))


### Bug Fixes

* align version display in sidebar, show app and ruleset version with grid layout ([c9e4f3e](https://github.com/st0o0/FunkArr/commit/c9e4f3e4e59f5d50b558bfc12ad9d4e87349c062))

## [0.1.3](https://github.com/st0o0/FunkArr/compare/funkarr-v0.1.2...funkarr-v0.1.3) (2026-09-13)


### Features

* migrate to modular workflows and pnpm ([72aaa1f](https://github.com/st0o0/FunkArr/commit/72aaa1fdd3658f65b5a348a29986a4b759ef36f7))
* migrate to multi-stage Dockerfile ([dc5e04e](https://github.com/st0o0/FunkArr/commit/dc5e04e6e7a9323a2460b571e7aba01226ea33ec))


### Bug Fixes

* update compose to use unified Dockerfile ([6ba4328](https://github.com/st0o0/FunkArr/commit/6ba4328838acbb55a66f4572d110396c53bba810))
* update pnpm lockfile ([f7b6fd8](https://github.com/st0o0/FunkArr/commit/f7b6fd8fd027c1bfc39d48031b4ac3ea7f2a5287))


### Refactoring

* rename ui job to frontend ([3cbd01c](https://github.com/st0o0/FunkArr/commit/3cbd01c389bdcf25481fcc45e032573055460247))
* use renamed frontend-ci workflow ([fbc4a7b](https://github.com/st0o0/FunkArr/commit/fbc4a7b8af45b298df79a47caf451f7c86a60ece))

## [0.1.2](https://github.com/st0o0/FunkArr/compare/funkarr-v0.1.1...funkarr-v0.1.2) (2026-09-13)


### Bug Fixes

* register Newznab API endpoint mapping ([1d1821c](https://github.com/st0o0/FunkArr/commit/1d1821c3688f0dca5729f02f3f288b5782f56a64))

## [0.1.1](https://github.com/st0o0/FunkArr/compare/funkarr-v0.1.0...funkarr-v0.1.1) (2026-09-13)


### Features

* add global.json with SDK roll-forward and MTP runner ([e36e45a](https://github.com/st0o0/FunkArr/commit/e36e45ab5fa0d1c569ee85f8e7601d07c6107543))
* bundle ruleset version in Docker image to skip redundant update on startup ([83c40b4](https://github.com/st0o0/FunkArr/commit/83c40b402e6b7413ec5862bd0dda1752bb992c03))


### Bug Fixes

* make RuleSetManager debounce window configurable for tests ([66f4c7e](https://github.com/st0o0/FunkArr/commit/66f4c7e4916d88aaeddc80792df07d96005036f1))
* switch Docker base images from alpine to noble for glibc compatibility ([33572f1](https://github.com/st0o0/FunkArr/commit/33572f18f382b0664d9f6064463f5618054b55c9))

## [0.1.0](https://github.com/st0o0/FunkArr/compare/funkarr-v0.1.0...funkarr-v0.1.0) (2026-09-12)


* release community-rulesets 0.1.0 ([fd2af48](https://github.com/st0o0/FunkArr/commit/fd2af48b0cad653796bb52bf9837c5c93a353b90))


### Features

* add community ruleset data ([e22cb0a](https://github.com/st0o0/FunkArr/commit/e22cb0a1ac361edabb5c2a6783e90c0b645539c2))
* add core FunkArr application ([72d891a](https://github.com/st0o0/FunkArr/commit/72d891abdf9100a24d25f6c15451fdd0634d72c2))
* add deregistration, ID-based resolution, and query to RuleSetResolver ([076488a](https://github.com/st0o0/FunkArr/commit/076488a13563229ed4c515bf017654b84c335540))
* add download domain with FFmpeg pipeline ([78867a2](https://github.com/st0o0/FunkArr/commit/78867a28e6ecbd81167de7b9500bf099b2995ae0))
* add DownloadOptions, ReleaseTitleBuilder, and MetadataSpec ([5221a60](https://github.com/st0o0/FunkArr/commit/5221a60886b2fa031d6be1295bc69c3258359dde))
* add internal download API and update ArrApi for new download domain ([d07e8a1](https://github.com/st0o0/FunkArr/commit/d07e8a18f4cfa243bdbbf05f485de27e53f45d4a))
* add marker interfaces for typed message dispatch ([4197fbf](https://github.com/st0o0/FunkArr/commit/4197fbf42574f91398cf8d44174e834f0736e998))
* add match history persistence and scoring trace recording ([ac5f58e](https://github.com/st0o0/FunkArr/commit/ac5f58eca99a54d4d87058675e082f2c8efde14a))
* add media ID attributes to Newznab RSS and resolve options via DI ([b225e83](https://github.com/st0o0/FunkArr/commit/b225e83554946a5376c5acc38a1269ade0886448))
* add media ID extraction and merge to RuleSetMerger ([9c9f825](https://github.com/st0o0/FunkArr/commit/9c9f8253191e07c6786a961a1a4ac34431e6014a))
* add messages for ID-based search, deregistration, and query ([2996b55](https://github.com/st0o0/FunkArr/commit/2996b554c73a57ab4340459eefe5413e34092a35))
* add MetadataResolver domain with TMDB and TVDB resolution ([dea83f0](https://github.com/st0o0/FunkArr/commit/dea83f0fa3234afc0470cd5e7cca717f5960f602))
* add multi-project solution with domain isolation ([f030caa](https://github.com/st0o0/FunkArr/commit/f030caad682bf09b64520b9e838f532a8d367e37))
* add OpenAPI spec with generated contracts and update controllers ([a0bace9](https://github.com/st0o0/FunkArr/commit/a0bace9f92bbee125c0aad4af0c93aee0c356920))
* add RemoveMatchingConfig and inject options via DI in MatchMagic ([7e30a43](https://github.com/st0o0/FunkArr/commit/7e30a43c92713fd9a62e9587e66613fdb6001987))
* add RuleSet API, Setup API, and OpenAPI support ([0483068](https://github.com/st0o0/FunkArr/commit/0483068f32480361be981b014b5f759a0667b7cc))
* add RuleSet domain messages ([c44e7c6](https://github.com/st0o0/FunkArr/commit/c44e7c6dd489166fc05dec1095424ffbca13dd20))
* add RuleSet domain with resolver, merger, and sharded workers ([a4ecef8](https://github.com/st0o0/FunkArr/commit/a4ecef85c392bfaff9e340f795af7b13e778e9e8))
* add RuleSet write and test APIs with improved merger ([ab0f2c3](https://github.com/st0o0/FunkArr/commit/ab0f2c3691665b3d6317578a036478ae5c3e9085))
* add RuleSetManager filewatcher, updater, and detail query ([469ff6d](https://github.com/st0o0/FunkArr/commit/469ff6d1a0326d325a795d115bc59a3af76ff006))
* add scoring origin tracking and history messages ([df29c53](https://github.com/st0o0/FunkArr/commit/df29c531c479cb221d9630839bdf854b0982f471))
* add search pagination with limit/offset through pipeline ([d61737b](https://github.com/st0o0/FunkArr/commit/d61737bfe512de495c769050c701e03182b88e42))
* add setup validation service with arr registration checks ([d911858](https://github.com/st0o0/FunkArr/commit/d911858688f96ed1d0fa967a16493d37d743605c))
* add shared content filter for search result pre-filtering ([ace2755](https://github.com/st0o0/FunkArr/commit/ace275538c28cf8f914e01caebc292b0d23818e8))
* add sidebar layout and design tokens to UI ([9ce4691](https://github.com/st0o0/FunkArr/commit/9ce46910748706ca24eb250c2d5ea93f22bd087e))
* add solution and build configuration ([70b7322](https://github.com/st0o0/FunkArr/commit/70b7322cbddd40d491319893c3071cfb0ee94c75))
* add structured logging across Download, Search, MetadataResolver, and MatchMagic domains ([cf23f61](https://github.com/st0o0/FunkArr/commit/cf23f61375f99c6548d074a15440c814c6be4a0f))
* add subtitle pipeline with TTML-to-SRT conversion and remuxer architecture ([14849cb](https://github.com/st0o0/FunkArr/commit/14849cb605a1cb2e40d46489a76b2d66b6a1bdbb))
* add test infrastructure and tests ([27d30f2](https://github.com/st0o0/FunkArr/commit/27d30f2ff0ff110c744ea2d072ee5349d07ebd66))
* add Tieraerztin Dr. Mertens ruleset ([c31049d](https://github.com/st0o0/FunkArr/commit/c31049de88c8a87e16bf3673d848530ec876d33b))
* add video quality estimation and size-based quality selection ([6608919](https://github.com/st0o0/FunkArr/commit/66089190d4ad1b197d7e6e7643391eb0715caefb))
* add Vue.js frontend with setup, ruleset, and scoring views ([e227328](https://github.com/st0o0/FunkArr/commit/e227328547d102ce40045b9f66dd3fdc265b2b8c))
* add Vue.js web UI ([b51fe52](https://github.com/st0o0/FunkArr/commit/b51fe52748fccf5ed9e8b60b9756a02097309126))
* API improvements with TypedResults, OpenAPI, and Mediathek proxy ([9c1a7b7](https://github.com/st0o0/FunkArr/commit/9c1a7b7d3cd735a2aad9ff236378e9745ac9243d))
* browser tab titles per route, RuleSet list name-first layout ([54009d2](https://github.com/st0o0/FunkArr/commit/54009d27b20370ac8ffdcbed9e040c898e55b430))
* **community:** add 10 movie rulesets ([887cd88](https://github.com/st0o0/FunkArr/commit/887cd8833108c4cd8aad91e4226ca0626e3ae4c8))
* decompose options into separate config classes ([ce35d48](https://github.com/st0o0/FunkArr/commit/ce35d489772ddd874cfb925134cb635edcdbf806))
* decouple release-please from build workflow ([16bcb77](https://github.com/st0o0/FunkArr/commit/16bcb77d666f1f2d66342ed677e302c560fa0236))
* enrich UI with dashboard stats, download details, ruleset polish, and search view ([4cd6177](https://github.com/st0o0/FunkArr/commit/4cd61770e0b9509542d662604b58d192cdce2065))
* extract download service from download queue actor ([6ce44ab](https://github.com/st0o0/FunkArr/commit/6ce44abed7dec0075506fe8e55587e5cbce8f5a4))
* extract meaningful error messages from FFmpeg stderr ([6207a2a](https://github.com/st0o0/FunkArr/commit/6207a2afb685c23613cbc09d9b1b511346af6efb))
* extract MediathekApiModels and add ID-based search to workers ([53f408d](https://github.com/st0o0/FunkArr/commit/53f408d8448bf815b71e7877b6aaf7fbdb633742))
* extract Newznab search handler and add category support ([ba8bc6f](https://github.com/st0o0/FunkArr/commit/ba8bc6f7b07f4806123d997ddd1a4b0571db20b1))
* generate scene-style release titles in search workers ([dad1b94](https://github.com/st0o0/FunkArr/commit/dad1b94f5d1e33e760d1671e8a32fd136f0dbb40))
* history search filter and absolute timestamps ([f8c39b1](https://github.com/st0o0/FunkArr/commit/f8c39b116b312dc5c0a219f1d47377f48f69ae80))
* integrate RuleSet resolver into search pipeline ([c1bdc10](https://github.com/st0o0/FunkArr/commit/c1bdc10a2591d0218ef0cf892846113ad169deae))
* metadata resolver, search improvements, and build updates ([52973cf](https://github.com/st0o0/FunkArr/commit/52973cfd9408a934426b14011c3ec0f2d69aa618))
* preserve Unicode characters in release titles ([a68fece](https://github.com/st0o0/FunkArr/commit/a68fece4fb3afd3c39d8bfca0525f304fab4ea40))
* rebuild MatchMagic with config-driven scoring and actor pool ([e16681d](https://github.com/st0o0/FunkArr/commit/e16681d17f9e8317b6f6ca5b4dd1aaa464f49ae9))
* redesign ruleset schema with ID-based layering ([82dc912](https://github.com/st0o0/FunkArr/commit/82dc91296f7b36b3db3f0cdde07f922362c31b47))
* release title parser supports date-based and fallback formats ([936d9ae](https://github.com/st0o0/FunkArr/commit/936d9ae3ca0fc74511d60f561391bc6ebc11cd78))
* replace scoring messages with config-driven matching types ([c8dd339](https://github.com/st0o0/FunkArr/commit/c8dd339e50ff4b4fbe6fa5dabe97e2a5315e3377))
* rewrite download domain with persistent workers and history manager ([8c962e3](https://github.com/st0o0/FunkArr/commit/8c962e3ef600931b80e9fbfada565425a665d6aa))
* RuleSet builder UI with debugger and trace views ([c23ae9b](https://github.com/st0o0/FunkArr/commit/c23ae9bd089597022794988ddb2b8b93bc072cad))
* RuleSet detail header actions, builder guidance, structured scoring traces ([ad3e73a](https://github.com/st0o0/FunkArr/commit/ad3e73aec8ef4b0477d3d48b7d633aa737335f22))
* **RuleSet:** expose mediaType in list API ([7b74d5f](https://github.com/st0o0/FunkArr/commit/7b74d5f33079e33367e507308b069929ccb0f9c0))
* split search actor into specialized actors ([b83b981](https://github.com/st0o0/FunkArr/commit/b83b981dec66519429f4ef4e962e7fa1af331135))
* UI design refresh with download queue and history views ([da658a6](https://github.com/st0o0/FunkArr/commit/da658a6dc40fb6c7b76f494c46296b7a2277172c))
* UI scale polish with parsed titles, queue grouping, stats, and filters ([c1d6cc6](https://github.com/st0o0/FunkArr/commit/c1d6cc6a50a0473e31ae22834fd05a075cca89b0))
* UI/UX polish with warm amber palette, collapsible sidebar, transitions, and feedback ([9c9ea25](https://github.com/st0o0/FunkArr/commit/9c9ea2564fab69a41213126217048d17fd4a4696))
* **UI:** add source filter (Community/Local) composable with type and search ([d5fa51d](https://github.com/st0o0/FunkArr/commit/d5fa51d7a9f7bb3bd9208702d32018b989c61f54))
* **UI:** add type filter tabs and media type badge to RuleSet list ([18b642c](https://github.com/st0o0/FunkArr/commit/18b642c235adebc499a2835d43bd6da07b25e43f))
* **UI:** improve readability with better contrast, type scale, and active sidebar indicator ([1940382](https://github.com/st0o0/FunkArr/commit/194038293d25954121901c1f713e7b92dd8341a5))
* **UI:** redesign search panel with icon, button, underline tabs, and empty state ([67c8b72](https://github.com/st0o0/FunkArr/commit/67c8b72fdea265e3d1e1a21faf615172d84aae13))
* **UI:** redesign search toolbar with icon, grouped filters, and accent CTA button ([5248aa4](https://github.com/st0o0/FunkArr/commit/5248aa49cb6cd54ade8ea65cae343094015b5901))
* **UI:** stat tiles on overview, media name as primary on cards, better rule detail hierarchy ([9b0766f](https://github.com/st0o0/FunkArr/commit/9b0766fe5b074777e96f2efdac1e3ec828e10615))
* **UI:** thorough polish pass across all pages and components ([dc79238](https://github.com/st0o0/FunkArr/commit/dc79238a7b9fc001d4bfc48868f1843e7ddc81cf))
* **UI:** warm cinema color scheme and equalized type badges ([8aaf439](https://github.com/st0o0/FunkArr/commit/8aaf439d1d750653067d1dcc4ee2808141c810ee))
* unify search commands and improve search workers ([e5bea03](https://github.com/st0o0/FunkArr/commit/e5bea037f556453ed7624b2ed62e3e8d33e917d9))
* update frontend API paths to versioned /api/v1/ endpoints ([fb9e0ee](https://github.com/st0o0/FunkArr/commit/fb9e0ee6507ba28e1d565fed62d4b31db1da3c63))
* use TVDB media name instead of topic in release titles ([fb3f5a7](https://github.com/st0o0/FunkArr/commit/fb3f5a77f8d04b6bc6fe2db284d1db1c9ca9f4b3))
* wire download history manager and DownloadOptions in host config ([141c2f9](https://github.com/st0o0/FunkArr/commit/141c2f9f6765e9971c14a1e69eb1758908e8144c))
* wire SABnzbd API to download actor system ([a9d2faa](https://github.com/st0o0/FunkArr/commit/a9d2faac31f0dcc5b0c7bdd628923a56f8fdd7f6))


### Bug Fixes

* add resolution to schema, wire MetadataResolverOptions fallback in TvSearchWorker ([5b4b039](https://github.com/st0o0/FunkArr/commit/5b4b0393593daaa67507d3bdaf0454af59f0a585))
* auto-create download directories at startup ([7a25727](https://github.com/st0o0/FunkArr/commit/7a25727792dd5c44b195ea9486821ae2289df107))
* await watcher registration in filewatcher tests to prevent race condition ([c605142](https://github.com/st0o0/FunkArr/commit/c60514253cc0edf1e356ebbd929b96007388aac0))
* **community:** add missing TVDB/IMDB IDs to 8 rulesets ([9854f62](https://github.com/st0o0/FunkArr/commit/9854f62e6096adead7a0d03b7e794bd35b279e5c))
* **community:** make media and media.type required in schema ([e3bbc35](https://github.com/st0o0/FunkArr/commit/e3bbc3565eef4e06aad5da43fd3322c987e1c53e))
* **community:** merge duplicate Frühling rulesets (film.json into fruehling.json) ([d38a3ce](https://github.com/st0o0/FunkArr/commit/d38a3ce1ea94b013b1cf5b2669295045f1283dcb))
* **community:** remove generic fernsehfilme-und-serien-serien category ruleset ([e930c9b](https://github.com/st0o0/FunkArr/commit/e930c9b1f5391676f2b35b63fe635e0559c2dd0b))
* **community:** remove wrong Checker Julian/Can aliases from Checker Tobi ruleset ([6be810d](https://github.com/st0o0/FunkArr/commit/6be810d52255e0df4ab6a2f0abd14b90b75e5eb4))
* correct TVDB mappings in community rulesets ([8695a39](https://github.com/st0o0/FunkArr/commit/8695a39c60792c57d6fda513905f4fdb67885aab))
* correct URL base and pre-fill host/port in setup wizard ([0335fc8](https://github.com/st0o0/FunkArr/commit/0335fc801cec8363cbb5f8dedb6794a94774b2c7))
* exclude Tests.Shared from IsTestProject to fix dotnet test discovery ([79d346b](https://github.com/st0o0/FunkArr/commit/79d346b538b1e675e07725fcb2ae3e44aed5aa8b))
* extract DataPaths.EnsureDirectories and deterministic file-watcher tests ([eec35a9](https://github.com/st0o0/FunkArr/commit/eec35a981dee08f159d7b313ef43d8e4d7f2151d))
* guard against empty results, invalid NZB, tabs in payload, TTML dur, BOM, move failure ([88ab511](https://github.com/st0o0/FunkArr/commit/88ab51103b318569db759cf3b428f754f30e5070))
* parse release-please output using paths_released for multi-component releases ([a94e4d7](https://github.com/st0o0/FunkArr/commit/a94e4d748b0a863f89656b52ebdd26571d8a8f4b))
* queue SSE reconnection, flat single-item cards, progress bar ([705ae75](https://github.com/st0o0/FunkArr/commit/705ae755fe177c4c99214ee1138ccdf2dd28339e))
* replace all em-dashes with regular dashes ([535350a](https://github.com/st0o0/FunkArr/commit/535350ab097a39a8fe98337ea7015b12c91c7677))
* resolve CI failures in security, build, and test workflows ([c14ae99](https://github.com/st0o0/FunkArr/commit/c14ae993fe57579d8c3bd12a356c8af0d4c31b4a))
* **RuleSet:** align updater with release-please tag and asset naming ([31897d8](https://github.com/st0o0/FunkArr/commit/31897d854171b349567816c056833453814e1938))
* set subtitle disposition to hidden in MKV output ([db23b79](https://github.com/st0o0/FunkArr/commit/db23b7979a34bab21daa68d601f87a3787b8e614))
* set umask 000 in dev container for Sonarr file permissions ([264d03c](https://github.com/st0o0/FunkArr/commit/264d03cea20d342da358d57a97c3d5429ddc9e98))
* switch Docker base images from Ubuntu Noble to Alpine to resolve CVEs ([fa173aa](https://github.com/st0o0/FunkArr/commit/fa173aa293ea3885bed1a9eef2f8b399fe46a4e7))
* **UI:** contain search panel in card, sticky positioning, remove scroll artifact ([7645d3a](https://github.com/st0o0/FunkArr/commit/7645d3af22b5cfcff07b03a14d1598b5ade5c338))
* **UI:** improve contrast for muted text, badges, timestamps, and ID labels ([d1f0ff4](https://github.com/st0o0/FunkArr/commit/d1f0ff4e013190daff7c62e99b26866b621a4585))
* **UI:** remove unnecessary scrollbar from search panel ([b723e15](https://github.com/st0o0/FunkArr/commit/b723e153f4f543cbb5252242749bf3626c4ec46a))
* **UI:** widen builder layout and search panel ([7d30463](https://github.com/st0o0/FunkArr/commit/7d304631533f93ffdbb38eda340b2180d7ea4f99))


### Documentation

* add community rulesets catalog and generation script ([e92cc58](https://github.com/st0o0/FunkArr/commit/e92cc58d0c184f879aaeb166e3e5066762f09c92))
* add OpenSpec specifications and project docs ([7be9221](https://github.com/st0o0/FunkArr/commit/7be9221378d94cd338521e4e0beeaff664b5938d))
* archive completed OpenSpec changes and move config to src/openspec ([635bf68](https://github.com/st0o0/FunkArr/commit/635bf6838367215fae96cb44158406a14a317389))
* sync README and example compose with actual config options ([7386b7a](https://github.com/st0o0/FunkArr/commit/7386b7a92ce6f749fe2e4a321d9a51ab1ad8c9cf))
* sync specs for ruleset-catalog-and-type-filters ([686a2ad](https://github.com/st0o0/FunkArr/commit/686a2ad80f6d01a466c8c201156a3acebed7094c))
* update and consolidate openspec specs for UI redesign ([9d44326](https://github.com/st0o0/FunkArr/commit/9d44326029ae2bf9481a4e092c5f09ba4ab6d898))
* update OpenSpec specs and archive architecture redesign changes ([99ae585](https://github.com/st0o0/FunkArr/commit/99ae58590abe8900e19d6734e56bed9458c3ec89))
* update OpenSpec specs and archive controller-migration change ([e0098c5](https://github.com/st0o0/FunkArr/commit/e0098c55ef88ad1cb12944278213c6297fdb2318))
* update openspec specs for endpoint renames and consolidation ([776f926](https://github.com/st0o0/FunkArr/commit/776f9261507c2897414c5781ea6d49d107683afd))
* update OpenSpec specs for redesigned architecture ([0fd101b](https://github.com/st0o0/FunkArr/commit/0fd101b16e0f9ca567591caabe755a3a22bdef53))
* update project documentation and configuration for redesigned architecture ([e5b6b61](https://github.com/st0o0/FunkArr/commit/e5b6b61628c241e7cf509c28a0dc4c9accd442b6))


### Refactoring

* add exception-carrying failure messages, add ScoringFailed ([b44309f](https://github.com/st0o0/FunkArr/commit/b44309f0d196b1b17c94b6ebda5260acad403a18))
* add Source parameter to search commands instead of hardcoding ([61bae15](https://github.com/st0o0/FunkArr/commit/61bae1592904796d7838c61dd56ace5ff1cbcc11))
* architecture redesign with actor-per-step pipeline and cluster sharding ([ce2651d](https://github.com/st0o0/FunkArr/commit/ce2651dc056c3a2263e3c89d416b07063b8b35d8))
* consolidate ruleset test+write endpoints into RuleSetApiEndpoints ([1bc97f2](https://github.com/st0o0/FunkArr/commit/1bc97f2eef19bd385834d26f059d4fa851670359))
* extract actor state into dedicated files with Apply pattern ([8083bcd](https://github.com/st0o0/FunkArr/commit/8083bcd62839ec3357c0c5fd901c74cbe395cd73))
* extract DataPaths, DataFiles, and FfmpegRunner ([d274be6](https://github.com/st0o0/FunkArr/commit/d274be64df76a5bbe77d97bf52cbef742729b9ef))
* **FunkArr:** Update HttpClient configuration type ([578b08c](https://github.com/st0o0/FunkArr/commit/578b08cd4279f623e7ceb86b12e51f9ddffcd71c))
* migrate endpoints to MVC controllers with API versioning and Scalar ([c61abe8](https://github.com/st0o0/FunkArr/commit/c61abe8b0ab7c795c12a0a48db34125e7491cb4a))
* migrate to shared reusable workflows ([2a35bab](https://github.com/st0o0/FunkArr/commit/2a35bab0e4ca83cbceb24e4dc1d8b7efcf83cae1))
* move caching into TMDB/TVDB clients and remove CacheEntry ([125ffad](https://github.com/st0o0/FunkArr/commit/125ffad994fbef1701be7aeead0178e284622e84))
* move options classes from Host to Core for domain access ([82598ca](https://github.com/st0o0/FunkArr/commit/82598caedecd48afcb0ea30a090e10fa90297da2))
* overhaul UI with revised design tokens, consolidated views, and simplified navigation ([0e18d72](https://github.com/st0o0/FunkArr/commit/0e18d72732d195b3fb60559a8d5ce45b0004a533))
* redesign download messages and persistence events ([a84736f](https://github.com/st0o0/FunkArr/commit/a84736f555131967b7be517b7eed6c9b1433649e))
* remove MetadataResolverOptions and per-RuleSet resolution config ([76fb0e4](https://github.com/st0o0/FunkArr/commit/76fb0e45cf9f1b422597bc851558d01ba308a766))
* rename actor keys to match registration type convention ([f3accc9](https://github.com/st0o0/FunkArr/commit/f3accc9a70663b0028157e6bbb3bf6a7e20fcf44))
* rename ArrApi endpoint classes to match domain (Newznab, Sabnzbd) ([f52524a](https://github.com/st0o0/FunkArr/commit/f52524aed967e356d6b931ef1a719d1aad7acb90))
* rename CI jobs for cleaner GitHub check names ([21dad4e](https://github.com/st0o0/FunkArr/commit/21dad4ec214710eeb1b553e976119735047daa6a))
* rename internal API endpoints (Downloads, System) and add OpenAPI tags ([384039d](https://github.com/st0o0/FunkArr/commit/384039d5bfb24439d0a1a083dd66a36bf38067e9))
* replace Status.Failure with domain failure messages, remove _originalSender ([dbe67c1](https://github.com/st0o0/FunkArr/commit/dbe67c1e24d8aae3af79bf95c0e874e07bb89023))
* resolve ArrApi endpoint dependencies via DI ([9c491de](https://github.com/st0o0/FunkArr/commit/9c491de5637833eaa5f9d39f33ec08610bafdca7))
* resolve MatchMagic history via ActorRegistry ([fb7910c](https://github.com/st0o0/FunkArr/commit/fb7910c0ee11f2ef9c2e7ef778dd40834973cc03))
* restructure source into domain subfolders with actor naming ([05e5787](https://github.com/st0o0/FunkArr/commit/05e57872e8b861d6999febdbf0fafd5dd11a6688))
* RuleSet state to immutable collections with self-starting scan ([67313d6](https://github.com/st0o0/FunkArr/commit/67313d640ad2d4a6feeca25a5e2ae46bddcae46d))
* split ServiceSetupContainer into domain-specific DI containers ([6ea01eb](https://github.com/st0o0/FunkArr/commit/6ea01eb759cb30db3274a069f96022f1b662628d))
* unify HttpClient handling with typed clients and per-request creation ([acd4e42](https://github.com/st0o0/FunkArr/commit/acd4e420699868e81e682b7a8e8148687009cd7e))
* update ruleset pipeline and github release client ([d2b5efc](https://github.com/st0o0/FunkArr/commit/d2b5efca199747f7013f8e62cecce0ea00104a9f))
* use primary constructors in TMDB and TVDB clients ([7e0788c](https://github.com/st0o0/FunkArr/commit/7e0788c2a499168b530742351e5c39fff9ba1baf))
* use TestDataFiles/TestFileSystemWatcher for deterministic watcher tests ([2150626](https://github.com/st0o0/FunkArr/commit/21506269f970426c5e5249e6ef5e5fbb67cf842c))


### Dependencies

* bump actions/checkout from 4 to 7 ([e78d95a](https://github.com/st0o0/FunkArr/commit/e78d95a7c138070cd5bf487097233911b3f972dd))
* Bump Akka.Hosting.TestKit from 1.5.70 to 1.5.71 ([9f3fea6](https://github.com/st0o0/FunkArr/commit/9f3fea6986f1899a8044fa0a5c54f67f8a42d8d4))
* bump docker/login-action from 3 to 4 ([7f26b9f](https://github.com/st0o0/FunkArr/commit/7f26b9ffdf7bd87b48e24e2251ba23ad76541ad1))
* Bump Microsoft.Testing.Extensions.CodeCoverage from 18.10.0 to 18.11.0 ([bdb24d1](https://github.com/st0o0/FunkArr/commit/bdb24d1343d544aa454a7849828207df8dda24bd))
* bump softprops/action-gh-release from 2 to 3 ([f964b10](https://github.com/st0o0/FunkArr/commit/f964b105b1717478b6a1a7a7a5f23d5ae984ca88))
