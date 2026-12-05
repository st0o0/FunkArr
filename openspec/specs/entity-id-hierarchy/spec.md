## Purpose

Entity ID interface hierarchy: IWith*Id interfaces inheriting Terp entity ID interfaces, one per entity region. TBD: refine.

## Requirements

### Requirement: Entity ID interfaces derive EntityId from a typed ID

Each entity region SHALL have an `IWith<Entity>Id` interface in `FunkArr.Messages` that inherits `Terp.Akka.IWithEntityId` and exposes its typed ID property. The interface SHALL provide a default implementation of `IWithEntityId.EntityId` that returns the typed ID as a string.

#### Scenario: RuleSet and history IDs are strings
- **WHEN** a message implements `IWithRuleSetId` or `IWithHistoryId`
- **THEN** `EntityId` returns the `RuleSetId` or `HistoryId` string unchanged

#### Scenario: Guid-based IDs are converted to strings
- **WHEN** a message implements `IWithDownloadId`, `IWithSearchId` or `IWithTestScoringId`
- **THEN** `EntityId` returns the `DownloadId`, `SearchId` or `TestScoringId` Guid converted with `ToString()`

### Requirement: Guid-based entity ID interfaces also expose Terp IWithId

The entity ID interfaces whose typed ID is a `Guid` (`IWithDownloadId`, `IWithSearchId`, `IWithTestScoringId`) SHALL also inherit `Terp.IWithId` and SHALL map `IWithId.Id` to the typed ID.

#### Scenario: Id maps to the typed Guid
- **WHEN** a message implements `IWithTestScoringId`
- **THEN** `IWithId.Id` returns the same value as `TestScoringId`
