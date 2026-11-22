CREATE TABLE [identity].[StaffUserClaims]
(
    [Id]         INT              NOT NULL IDENTITY,
    [UserId]     UNIQUEIDENTIFIER NOT NULL,
    [ClaimType]  NVARCHAR(MAX)    NULL,
    [ClaimValue] NVARCHAR(MAX)    NULL,
    CONSTRAINT [PK_StaffUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StaffUserClaims_StaffUsers] FOREIGN KEY ([UserId]) REFERENCES [identity].[StaffUsers] ([Id]) ON DELETE CASCADE
);
GO
CREATE INDEX [IX_StaffUserClaims_UserId] ON [identity].[StaffUserClaims] ([UserId]);
GO
