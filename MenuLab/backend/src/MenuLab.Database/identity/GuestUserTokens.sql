-- Authenticator keys, recovery codes and other Identity tokens.
CREATE TABLE [identity].[GuestUserTokens]
(
    [UserId]        UNIQUEIDENTIFIER NOT NULL,
    [LoginProvider] NVARCHAR(128)    NOT NULL,
    [Name]          NVARCHAR(128)    NOT NULL,
    [Value]         NVARCHAR(MAX)    NULL,
    CONSTRAINT [PK_GuestUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_GuestUserTokens_GuestUsers] FOREIGN KEY ([UserId]) REFERENCES [identity].[GuestUsers] ([Id]) ON DELETE CASCADE
);
GO
