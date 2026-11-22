-- WebAuthn passkeys (Identity schema version 3). [Data] holds the credential as JSON.
CREATE TABLE [identity].[StaffUserPasskeys]
(
    [CredentialId] VARBINARY(1024)  NOT NULL,
    [UserId]       UNIQUEIDENTIFIER NOT NULL,
    [Data]         NVARCHAR(MAX)    NOT NULL,
    CONSTRAINT [PK_StaffUserPasskeys] PRIMARY KEY ([CredentialId]),
    CONSTRAINT [FK_StaffUserPasskeys_StaffUsers] FOREIGN KEY ([UserId]) REFERENCES [identity].[StaffUsers] ([Id]) ON DELETE CASCADE
);
GO
CREATE INDEX [IX_StaffUserPasskeys_UserId] ON [identity].[StaffUserPasskeys] ([UserId]);
GO
