-- Anonymous (or upgraded) guest visits bound to one Location and optionally a table (D5).
CREATE TABLE [identity].[GuestSessions]
(
    [Id]             UNIQUEIDENTIFIER NOT NULL,
    [OrganizationId] UNIQUEIDENTIFIER NOT NULL,
    [LocationId]     UNIQUEIDENTIFIER NOT NULL,
    [TableId]        UNIQUEIDENTIFIER NULL,
    [GuestUserId]    UNIQUEIDENTIFIER NULL,
    [CreatedAt]      DATETIMEOFFSET   NOT NULL,
    [LastSeenAt]     DATETIMEOFFSET   NOT NULL,
    CONSTRAINT [PK_GuestSessions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GuestSessions_Locations] FOREIGN KEY ([LocationId], [OrganizationId]) REFERENCES [tenancy].[Locations] ([Id], [OrganizationId]),
    CONSTRAINT [FK_GuestSessions_GuestUsers] FOREIGN KEY ([GuestUserId]) REFERENCES [identity].[GuestUsers] ([Id]) ON DELETE SET NULL
);
GO
CREATE INDEX [IX_GuestSessions_GuestUserId] ON [identity].[GuestSessions] ([GuestUserId]);
GO
