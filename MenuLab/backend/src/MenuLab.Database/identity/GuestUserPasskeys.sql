-- WebAuthn passkeys (Identity schema version 3). [Data] holds the credential as JSON.
CREATE TABLE [identity].[GuestUserPasskeys]
(
    [CredentialId] VARBINARY(1024)  NOT NULL,
    [UserId]       UNIQUEIDENTIFIER NOT NULL,
    [Data]         NVARCHAR(MAX)    NOT NULL,
    CONSTRAINT [PK_GuestUserPasskeys] PRIMARY KEY ([CredentialId]),
    CONSTRAINT [FK_GuestUserPasskeys_GuestUsers] FOREIGN KEY ([UserId]) REFERENCES [identity].[GuestUsers] ([Id]) ON DELETE CASCADE
);
GO
CREATE INDEX [IX_GuestUserPasskeys_UserId] ON [identity].[GuestUserPasskeys] ([UserId]);
GO
