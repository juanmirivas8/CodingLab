-- External logins (Google, Microsoft, Facebook, Apple) linked to staff accounts.
CREATE TABLE [identity].[StaffUserLogins]
(
    [LoginProvider]       NVARCHAR(128)    NOT NULL,
    [ProviderKey]         NVARCHAR(128)    NOT NULL,
    [ProviderDisplayName] NVARCHAR(MAX)    NULL,
    [UserId]              UNIQUEIDENTIFIER NOT NULL,
    CONSTRAINT [PK_StaffUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_StaffUserLogins_StaffUsers] FOREIGN KEY ([UserId]) REFERENCES [identity].[StaffUsers] ([Id]) ON DELETE CASCADE
);
GO
CREATE INDEX [IX_StaffUserLogins_UserId] ON [identity].[StaffUserLogins] ([UserId]);
GO
