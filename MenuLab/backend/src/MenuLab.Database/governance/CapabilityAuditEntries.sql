-- Every change to a capability setting or lock: level, capability, old and new state, who and when.
CREATE TABLE [governance].[CapabilityAuditEntries]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId] UNIQUEIDENTIFIER NOT NULL,
    [ScopeType]      NVARCHAR(20)     NOT NULL,
    [ScopeId]        UNIQUEIDENTIFIER NOT NULL,
    [CapabilityKey]  NVARCHAR(64)     NOT NULL,
    [OldValue]       NVARCHAR(3)      NULL, -- NULL = inherit
    [OldIsLocked]    BIT              NOT NULL,
    [NewValue]       NVARCHAR(3)      NULL,
    [NewIsLocked]    BIT              NOT NULL,
    [ChangedBy]      UNIQUEIDENTIFIER NOT NULL,
    [ChangedAt]      DATETIMEOFFSET   NOT NULL,
    CONSTRAINT [PK_CapabilityAuditEntries] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CapabilityAuditEntries_Organizations] FOREIGN KEY ([OrganizationId]) REFERENCES [tenancy].[Organizations] ([Id])
);
GO
CREATE INDEX [IX_CapabilityAuditEntries_Scope] ON [governance].[CapabilityAuditEntries] ([OrganizationId], [ScopeType], [ScopeId], [ChangedAt]);
GO
