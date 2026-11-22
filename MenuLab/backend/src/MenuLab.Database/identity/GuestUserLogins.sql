-- External logins (Google, Microsoft, Facebook, Apple) linked to guest accounts.
CREATE TABLE [identity].[GuestUserLogins]
(
    [LoginProvider]       NVARCHAR(128)    NOT NULL,
    [ProviderKey]         NVARCHAR(128)    NOT NULL,
    [ProviderDisplayName] NVARCHAR(MAX)    NULL,
    [UserId]              UNIQUEIDENTIFIER NOT NULL,
    CONSTRAINT [PK_GuestUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_GuestUserLogins_GuestUsers] FOREIGN KEY ([UserId]) REFERENCES [identity].[GuestUsers] ([Id]) ON DELETE CASCADE
);
GO
CREATE INDEX [IX_GuestUserLogins_UserId] ON [identity].[GuestUserLogins] ([UserId]);
GO
