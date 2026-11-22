-- Scoped staff role assignments (D6). Platform Admin: Platform scope, no ScopeId, no OrganizationId.
CREATE TABLE [identity].[RoleAssignments]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [StaffUserId]    UNIQUEIDENTIFIER NOT NULL,
    [Role]           NVARCHAR(30)     NOT NULL,
    [ScopeType]      NVARCHAR(20)     NOT NULL,
    [ScopeId]        UNIQUEIDENTIFIER NULL,
    [OrganizationId] UNIQUEIDENTIFIER NULL,
    [CreatedAt]      DATETIMEOFFSET   NOT NULL,
    [CreatedBy]      UNIQUEIDENTIFIER NULL,
    CONSTRAINT [PK_RoleAssignments] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RoleAssignments_StaffUsers] FOREIGN KEY ([StaffUserId]) REFERENCES [identity].[StaffUsers] ([Id]) ON DELETE CASCADE,
    -- Each role only at its own level.
    CONSTRAINT [CK_RoleAssignments_RoleLevel] CHECK (
        ([Role] = N'PlatformAdmin' AND [ScopeType] = N'Platform' AND [ScopeId] IS NULL AND [OrganizationId] IS NULL)
     OR ([Role] IN (N'OrgOwner', N'OrgAdmin') AND [ScopeType] = N'Organization' AND [ScopeId] = [OrganizationId])
     OR ([Role] = N'BrandManager' AND [ScopeType] = N'Brand' AND [ScopeId] IS NOT NULL AND [OrganizationId] IS NOT NULL)
     OR ([Role] IN (N'LocationManager', N'Staff') AND [ScopeType] = N'Location' AND [ScopeId] IS NOT NULL AND [OrganizationId] IS NOT NULL))
);
GO
CREATE INDEX [IX_RoleAssignments_StaffUserId] ON [identity].[RoleAssignments] ([StaffUserId]);
GO
CREATE INDEX [IX_RoleAssignments_OrganizationId_Role] ON [identity].[RoleAssignments] ([OrganizationId], [Role]);
GO
CREATE UNIQUE INDEX [UX_RoleAssignments_User_Role_Scope] ON [identity].[RoleAssignments] ([StaffUserId], [Role], [ScopeType], [ScopeId]);
GO
