-- Authenticator keys, recovery codes and other Identity tokens.
CREATE TABLE [identity].[StaffUserTokens]
(
    [UserId]        UNIQUEIDENTIFIER NOT NULL,
    [LoginProvider] NVARCHAR(128)    NOT NULL,
    [Name]          NVARCHAR(128)    NOT NULL,
    [Value]         NVARCHAR(MAX)    NULL,
    CONSTRAINT [PK_StaffUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_StaffUserTokens_StaffUsers] FOREIGN KEY ([UserId]) REFERENCES [identity].[StaffUsers] ([Id]) ON DELETE CASCADE
);
GO
