-- Invitation to a role at a scope: 7 days, single use. Only a SHA-256 hash of the emailed token is stored.
CREATE TABLE [identity].[StaffInvitations]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId] UNIQUEIDENTIFIER NOT NULL,
    [Email]          NVARCHAR(256)    NOT NULL,
    [Role]           NVARCHAR(30)     NOT NULL,
    [ScopeType]      NVARCHAR(20)     NOT NULL,
    [ScopeId]        UNIQUEIDENTIFIER NOT NULL,
    [TokenHash]      NVARCHAR(64)     NOT NULL,
    [CreatedAt]      DATETIMEOFFSET   NOT NULL,
    [CreatedBy]      UNIQUEIDENTIFIER NOT NULL,
    [ExpiresAt]      DATETIMEOFFSET   NOT NULL,
    [AcceptedAt]     DATETIMEOFFSET   NULL,
    [AcceptedBy]     UNIQUEIDENTIFIER NULL,
    CONSTRAINT [PK_StaffInvitations] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StaffInvitations_Organizations] FOREIGN KEY ([OrganizationId]) REFERENCES [tenancy].[Organizations] ([Id])
);
GO
CREATE UNIQUE INDEX [UX_StaffInvitations_TokenHash] ON [identity].[StaffInvitations] ([TokenHash]);
GO
