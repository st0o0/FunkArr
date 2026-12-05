# season-airdate-fallback Specification

## Purpose
TBD - created by archiving change fix-newznab-title-search. Update Purpose after archive.
## Requirements
### Requirement: Remap season to air year after enrichment

When TVDB enrichment resolves an episode but the resolved season does not match
the requested season, AND the source item's `AiredAt.Year` equals the requested
season, the system SHALL remap `Identity.Season` to `AiredAt.Year.ToString()`. This handles TVDB
layouts where Tatort is season 1 but Sonarr sends season 2026.

#### Scenario: Season remapped to air year
- **WHEN** TVDB enrichment resolves an episode with a season that does not match the requested season and the source item's `AiredAt.Year` equals the requested season
- **THEN** `Identity.Season` is set to `AiredAt.Year.ToString()`

### Requirement: Airdate season fallback in Newznab attributes

When `Metadata.Season` is null and `item.AiredAt` is available, the system SHALL emit
`newznab:attr name="season"` with `AiredAt.Year` as value. No fallback episode
attribute SHALL be emitted (no reliable way to derive episode number from date alone).

#### Scenario: Season attribute from air date
- **WHEN** `Metadata.Season` is null and `item.AiredAt` is available
- **THEN** a `newznab:attr name="season"` is emitted with `AiredAt.Year` as value
- **AND** no fallback episode attribute is emitted

