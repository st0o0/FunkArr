---
layout: home

hero:
  name: FunkArr
  text: Mediathek meets *arr
  tagline: Searches ARD, ZDF, ORF, SRF and other German-language public broadcaster Mediatheken - downloads, remuxes, and serves content via standard Newznab and SABnzbd APIs.
  actions:
    - theme: brand
      text: Get Started
      link: /en/getting-started
    - theme: alt
      text: Browse Rulesets
      link: /en/rulesets/catalog

features:
  - title: Newznab Indexer
    details: Add FunkArr in Prowlarr or directly in Sonarr/Radarr as a standard Newznab indexer.
  - title: SABnzbd Download Client
    details: Add it as a SABnzbd download client - Sonarr and Radarr manage downloads natively.
  - title: Community Rulesets
    details: Map messy Mediathek titles to structured season/episode format. Auto-synced from GitHub.
  - title: Proxy and Geo-Routing
    details: Route channel-specific traffic through VPN or proxy - ideal for geo-restricted content from ORF, SRF, and others.
  - title: Observability
    details: Prometheus `/metrics` endpoint with download, search, scoring, enrichment, ruleset, and external API meters. Health checks for FFmpeg, directories, and MediathekViewWeb.
  - title: Single Container
    details: Runs on any Docker host with SQLite by default. Optional PostgreSQL for larger setups. Runs as non-root with a configurable user.
  - title: MediathekViewWeb
    details: Search is powered by [MediathekViewWeb](https://mediathekviewweb.de/#everywhere=true) - a free community project that makes the media libraries of ARD, ZDF, ORF, SRF and more searchable.
---
