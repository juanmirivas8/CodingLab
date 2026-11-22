-- One explicit guest-capability setting at one level. No row = inherit from the level above (D8).
CREATE TABLE [governance].[CapabilitySettings]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId] UNIQUEIDENTIFIER NOT NULL,
    [ScopeType]      NVARCHAR(20)     NOT NULL,
    [ScopeId]        UNIQUEIDENTIFIER NOT NULL,
    [CapabilityKey]  NVARCHAR(64)     NOT NULL,
    [Value]          NVARCHAR(3)      NOT NULL,
    [IsLocked]       BIT              NOT NULL,
    [UpdatedAt]      DATETIMEOFFSET   NOT NULL,
    [UpdatedBy]      UNIQUEIDENTIFIER NOT NULL,
    CONSTRAINT [PK_CapabilitySettings] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_CapabilitySettings_Organizations] FOREIGN KEY ([OrganizationId]) REFERENCES [tenancy].[Organizations] ([Id]),
    CONSTRAINT [CK_CapabilitySettings_ScopeType] CHECK ([ScopeType] IN (N'Organization', N'Brand', N'Location')),
    CONSTRAINT [CK_CapabilitySettings_Value] CHECK ([Value] IN (N'On', N'Off')),
    -- Only Organization and Brand levels may lock a setting.
    CONSTRAINT [CK_CapabilitySettings_LockLevel] CHECK ([IsLocked] = 0 OR [ScopeType] IN (N'Organization', N'Brand'))
);
GO
CREATE UNIQUE INDEX [UX_CapabilitySettings_Scope_Key] ON [governance].[CapabilitySettings] ([ScopeType], [ScopeId], [CapabilityKey]);
GO
CREATE INDEX [IX_CapabilitySettings_OrganizationId] ON [governance].[CapabilitySettings] ([OrganizationId]);
GO
