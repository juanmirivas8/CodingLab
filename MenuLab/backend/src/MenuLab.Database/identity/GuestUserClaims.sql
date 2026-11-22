CREATE TABLE [identity].[GuestUserClaims]
(
    [Id]         INT              NOT NULL IDENTITY,
    [UserId]     UNIQUEIDENTIFIER NOT NULL,
    [ClaimType]  NVARCHAR(MAX)    NULL,
    [ClaimValue] NVARCHAR(MAX)    NULL,
    CONSTRAINT [PK_GuestUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GuestUserClaims_GuestUsers] FOREIGN KEY ([UserId]) REFERENCES [identity].[GuestUsers] ([Id]) ON DELETE CASCADE
);
GO
CREATE INDEX [IX_GuestUserClaims_UserId] ON [identity].[GuestUserClaims] ([UserId]);
GO
